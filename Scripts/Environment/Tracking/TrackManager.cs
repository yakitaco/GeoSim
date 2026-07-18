using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Maintains deterministic local estimate Tracks for one Facility.</summary>
    public sealed class TrackManager : ISimulationTickSystem, IDisposable
    {
        private readonly EntityId _facilityId;
        private readonly TrackingConfig _config;
        private readonly TrackIdGenerator _trackIdGenerator;
        private readonly TrackCapacityBudget _capacityBudget;
        private readonly SimulationEventBus _eventBus;
        private readonly SimulationEventIdGenerator _eventIdGenerator;
        private readonly SimulationLogger _logger;
        private readonly TrackEstimator _estimator;
        private readonly ObservationInbox _inbox;
        private readonly SortedDictionary<TrackId, TrackRecord> _tracks = new SortedDictionary<TrackId, TrackRecord>();
        private readonly Dictionary<ObservationId, long> _deduplicated = new Dictionary<ObservationId, long>();
        private readonly Queue<DeduplicationEntry> _deduplicationOrder = new Queue<DeduplicationEntry>();
        private double _observationWatermarkSeconds;
        private long _lastTickIndex = -1L;
        private bool _hasObservationWatermark;
        private bool _disposed;

        /// <summary>Initializes one Facility-local Track manager.</summary>
        public TrackManager(
            EntityId facilityId,
            TrackingConfig config,
            TrackIdGenerator trackIdGenerator,
            TrackCapacityBudget capacityBudget,
            SimulationEventBus eventBus,
            SimulationEventIdGenerator eventIdGenerator,
            SimulationLogger logger,
            GeodesicCalculator geodesicCalculator,
            int executionOrder)
        {
            if (!facilityId.IsValid)
            {
                throw new ArgumentException("A valid Facility identifier is required.", nameof(facilityId));
            }

            _facilityId = facilityId;
            _config = CopyConfig(config);
            _trackIdGenerator = trackIdGenerator ?? throw new ArgumentNullException(nameof(trackIdGenerator));
            _capacityBudget = capacityBudget ?? throw new ArgumentNullException(nameof(capacityBudget));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _eventIdGenerator = eventIdGenerator ?? throw new ArgumentNullException(nameof(eventIdGenerator));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _estimator = new TrackEstimator(geodesicCalculator);
            _inbox = new ObservationInbox(_config);
            if (executionOrder < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(executionOrder));
            }

            ExecutionOrder = executionOrder;
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.TrackUpdate; } }

        /// <inheritdoc />
        public int ExecutionOrder { get; }

        /// <summary>Gets the Facility that owns these local estimate Tracks.</summary>
        public EntityId FacilityId { get { EnsureActive(); return _facilityId; } }

        /// <summary>Gets the current local Track count, including retained archives.</summary>
        public int TrackCount { get { EnsureActive(); return _tracks.Count; } }

        /// <summary>Gets the number of envelopes waiting for the next TrackUpdate stage.</summary>
        public int PendingObservationCount { get { EnsureActive(); return _inbox.Count; } }

        /// <summary>Queues one sanitized Observation for deterministic processing at the next tick.</summary>
        public TrackOperationResult Enqueue(ObservationEnvelope envelope)
        {
            EnsureActive();
            if (envelope == null)
            {
                throw new ArgumentNullException(nameof(envelope));
            }

            TrackOperationStatus status = _inbox.Enqueue(envelope);
            if (status == TrackOperationStatus.CapacityExceeded)
            {
                LogCapacityExceeded(envelope.Observation.Id);
            }

            return new TrackOperationResult(status, default(TrackId));
        }

        /// <summary>Gets immutable local Track snapshots ordered by Track identifier.</summary>
        public IReadOnlyList<TrackSnapshot> GetSnapshot()
        {
            EnsureActive();
            var snapshots = new List<TrackSnapshot>(_tracks.Count);
            foreach (TrackRecord track in _tracks.Values)
            {
                snapshots.Add(track.CreateSnapshot());
            }

            return snapshots.AsReadOnly();
        }

        /// <summary>Attempts to retrieve an immutable estimate by identifier.</summary>
        public bool TryGet(TrackId trackId, out TrackSnapshot snapshot)
        {
            EnsureActive();
            TrackRecord track;
            if (!trackId.IsValid)
            {
                snapshot = null;
                return false;
            }

            if (_tracks.TryGetValue(trackId, out track))
            {
                snapshot = track.CreateSnapshot();
                return true;
            }

            snapshot = null;
            return false;
        }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            EnsureActive();
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.TickIndex < _lastTickIndex)
            {
                throw new InvalidOperationException("TrackManager ticks must be monotonic.");
            }

            _lastTickIndex = context.TickIndex;
            ExpireDeduplicationEntries(context.TickIndex);

            IReadOnlyList<ObservationEnvelope> queued = _inbox.Drain();
            var envelopes = new List<ObservationEnvelope>(queued);
            envelopes.Sort(CompareEnvelopes);
            var assignedThisTick = new HashSet<TrackId>();
            foreach (ObservationEnvelope envelope in envelopes)
            {
                ProcessObservation(envelope, context, assignedThisTick);
            }

            AdvanceTracks(context);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            foreach (TrackRecord track in _tracks.Values)
            {
                _capacityBudget.ReleaseObservationReferences(track.ObservationReferences.Count);
                _capacityBudget.ReleaseTrack();
            }

            _tracks.Clear();
            _deduplicated.Clear();
            _deduplicationOrder.Clear();
            _inbox.Dispose();
            _disposed = true;
        }

        private void ProcessObservation(
            ObservationEnvelope envelope,
            SimulationTickContext context,
            HashSet<TrackId> assignedThisTick)
        {
            ISensorObservation observation = envelope.Observation;
            ObservationId observationId = observation.Id;
            if (_deduplicated.ContainsKey(observationId))
            {
                _logger.Log(
                    SimulationLogLevel.Debug,
                    SimulationLogCategory.CoreError,
                    nameof(TrackManager),
                    "tracking.observation.duplicate",
                    "A duplicate Observation was ignored.",
                    _facilityId);
                return;
            }

            RememberObservation(observationId, context.TickIndex);
            if (!IsValidObservation(envelope)
                || context.TickIndex < observation.ObservationTickIndex
                || context.TickIndex - observation.ObservationTickIndex > _config.AssociationMaximumAgeTicks
                || (_hasObservationWatermark && observation.ObservedAtSeconds < _observationWatermarkSeconds))
            {
                LogStaleObservation(observationId);
                return;
            }

            TrackRecord match;
            bool ambiguous;
            if (!TryFindMatch(envelope, context.TickIndex, assignedThisTick, out match, out ambiguous))
            {
                if (CreateTrack(envelope, context, assignedThisTick))
                {
                    _observationWatermarkSeconds = observation.ObservedAtSeconds;
                    _hasObservationWatermark = true;
                }

                return;
            }

            GeoCoordinate nextEstimate;
            double separation;
            if (!_estimator.TryBlend(
                    match.EstimatedCoordinate,
                    observation.EstimatedPosition,
                    _config.SmoothingAlpha,
                    out nextEstimate)
                || !_estimator.TryCalculateSeparation(
                    match.LastObservationEstimate,
                    observation.EstimatedPosition,
                    out separation))
            {
                LogRejectedObservation(observationId, "tracking.estimate.rejected", "The geodesic estimate update was rejected.");
                return;
            }

            if (!TryAppendReference(match, envelope, context.TickIndex))
            {
                LogCapacityExceeded(observationId);
                return;
            }

            TrackStatus previousStatus = match.Status;
            match.EstimatedCoordinate = nextEstimate;
            match.PositionUncertaintyMeters = Math.Max(
                _config.MeasurementUncertaintyFloorMeters,
                match.PositionUncertaintyMeters * (1.0 - _config.SmoothingAlpha)
                    + envelope.PositionUncertaintyMeters * _config.SmoothingAlpha);
            int freshnessLimit = previousStatus == TrackStatus.Lost
                ? _config.ReacquireWindowTicks
                : _config.AssociationMaximumAgeTicks;
            long observationAge = context.TickIndex - observation.ObservationTickIndex;
            double freshnessFactor = Math.Max(0.0, 1.0 - ((double)observationAge / freshnessLimit));
            match.Confidence = Math.Min(
                1.0,
                match.Confidence + _config.ConfidenceGain * observation.Confidence * freshnessFactor);
            match.MotionStateEstimate = separation > _config.MotionChangeThresholdMeters
                ? MotionStateEstimate.PositionChanged
                : MotionStateEstimate.NoChangeObserved;
            match.LastObservationEstimate = observation.EstimatedPosition;
            match.LastObservationId = observation.Id;
            match.LastObservedAtSeconds = observation.ObservedAtSeconds;
            match.LastObservedTickIndex = observation.ObservationTickIndex;
            match.LastReceivedAtSeconds = context.SimulationTimeSeconds;
            match.LastReceivedTickIndex = context.TickIndex;
            match.LastUpdatedAtSeconds = context.SimulationTimeSeconds;
            match.LastUpdatedTickIndex = context.TickIndex;
            match.AssociationAmbiguous = ambiguous;
            match.SourceFacilityIds.Add(envelope.ReportingFacilityId);
            match.SourceSensorIds.Add(observation.SensorId);
            if (previousStatus == TrackStatus.Tentative)
            {
                PruneActivationObservations(match, context.TickIndex);
                AddActivationObservation(match, observation.Id, observation.ObservationTickIndex);
                if (match.ActivationObservations.Count >= _config.ActivationObservationCount)
                {
                    match.Status = TrackStatus.Active;
                }
            }
            else if (previousStatus == TrackStatus.Coasting || previousStatus == TrackStatus.Lost)
            {
                match.Status = TrackStatus.Active;
            }

            match.Version++;
            assignedThisTick.Add(match.Id);
            _observationWatermarkSeconds = observation.ObservedAtSeconds;
            _hasObservationWatermark = true;
            PublishUpdate(match, context, previousStatus);
        }

        private bool CreateTrack(
            ObservationEnvelope envelope,
            SimulationTickContext context,
            HashSet<TrackId> assignedThisTick)
        {
            if (!_capacityBudget.TryReserveTrack())
            {
                LogCapacityExceeded(envelope.Observation.Id);
                return false;
            }

            TrackId id;
            try
            {
                id = _trackIdGenerator.NextId();
            }
            catch (Exception exception) when (exception is OverflowException || exception is ObjectDisposedException)
            {
                _capacityBudget.ReleaseTrack();
                throw;
            }

            var track = new TrackRecord(
                id,
                _facilityId,
                context.TickIndex,
                context.SimulationTimeSeconds,
                envelope,
                _config.MeasurementUncertaintyFloorMeters);
            if (!TryAppendReference(track, envelope, context.TickIndex))
            {
                _capacityBudget.ReleaseTrack();
                LogCapacityExceeded(envelope.Observation.Id);
                return false;
            }

            track.ActivationObservations.Add(new ActivationObservation(
                envelope.Observation.Id,
                envelope.Observation.ObservationTickIndex));
            _tracks.Add(id, track);
            assignedThisTick.Add(id);
            PublishCreated(track, context);
            return true;
        }

        private bool TryFindMatch(
            ObservationEnvelope envelope,
            long currentTick,
            HashSet<TrackId> assignedThisTick,
            out TrackRecord match,
            out bool ambiguous)
        {
            match = null;
            ambiguous = false;
            double bestDistance = double.PositiveInfinity;
            foreach (TrackRecord track in _tracks.Values)
            {
                if (track.Status == TrackStatus.Closed
                    || assignedThisTick.Contains(track.Id)
                    || track.DetectionClass != envelope.DetectedClass)
                {
                    continue;
                }

                long age = currentTick - track.LastObservedTickIndex;
                int maximumAge = track.Status == TrackStatus.Lost
                    ? _config.ReacquireWindowTicks
                    : _config.AssociationMaximumAgeTicks;
                if (age < 0 || age > maximumAge)
                {
                    continue;
                }

                double distance;
                if (!_estimator.TryCalculateSeparation(
                        track.EstimatedCoordinate,
                        envelope.Observation.EstimatedPosition,
                        out distance))
                {
                    continue;
                }

                double threshold = _config.AssociationDistanceMeters
                    + track.PositionUncertaintyMeters
                    + envelope.RangeUncertaintyMeters;
                if (distance > threshold)
                {
                    continue;
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    match = track;
                    ambiguous = false;
                }
                else if (distance == bestDistance)
                {
                    ambiguous = true;
                    if (match == null || track.Id.CompareTo(match.Id) < 0)
                    {
                        match = track;
                    }
                }
            }

            return match != null;
        }

        private void AdvanceTracks(SimulationTickContext context)
        {
            var toRemove = new List<TrackId>();
            foreach (TrackRecord track in _tracks.Values)
            {
                bool visibleChange = PruneHistory(track, context.TickIndex);
                TrackStatus previousStatus = track.Status;
                long observationAge = context.TickIndex - track.LastObservedTickIndex;
                switch (track.Status)
                {
                    case TrackStatus.Tentative:
                        if (context.TickIndex - track.CreatedAtTickIndex >= _config.ActivationWindowTicks)
                        {
                            track.Status = TrackStatus.Closed;
                            track.ClosedAtTickIndex = context.TickIndex;
                        }
                        break;
                    case TrackStatus.Active:
                        if (observationAge >= _config.CoastAfterTicks)
                        {
                            track.Status = TrackStatus.Coasting;
                        }
                        break;
                    case TrackStatus.Coasting:
                        if (observationAge >= _config.LostAfterTicks)
                        {
                            track.Status = TrackStatus.Lost;
                        }
                        break;
                    case TrackStatus.Lost:
                        if (observationAge >= _config.ArchiveAfterTicks)
                        {
                            track.Status = TrackStatus.Closed;
                            track.ClosedAtTickIndex = context.TickIndex;
                        }
                        break;
                }

                if (track.Status == TrackStatus.Coasting || track.Status == TrackStatus.Lost)
                {
                    double uncertainty = Math.Min(
                        _config.UncertaintyMaximumMeters,
                        track.PositionUncertaintyMeters + _config.UncertaintyGrowthMetersPerTick);
                    double confidenceMaximum = track.Status == TrackStatus.Lost
                        ? _config.LostConfidenceMaximum
                        : 1.0;
                    double confidence = Math.Min(
                        confidenceMaximum,
                        Math.Max(0.0, track.Confidence - _config.ConfidenceDecayPerTick));
                    if (uncertainty != track.PositionUncertaintyMeters || confidence != track.Confidence)
                    {
                        track.PositionUncertaintyMeters = uncertainty;
                        track.Confidence = confidence;
                        visibleChange = true;
                    }
                }

                if (track.Status != previousStatus)
                {
                    visibleChange = true;
                }

                if (visibleChange)
                {
                    track.LastUpdatedAtSeconds = context.SimulationTimeSeconds;
                    track.LastUpdatedTickIndex = context.TickIndex;
                    track.Version++;
                    PublishUpdate(track, context, previousStatus);
                }

                if (track.Status == TrackStatus.Closed
                    && context.TickIndex - track.ClosedAtTickIndex >= _config.ClosedRetentionTicks)
                {
                    toRemove.Add(track.Id);
                }
            }

            foreach (TrackId id in toRemove)
            {
                TrackRecord track = _tracks[id];
                _capacityBudget.ReleaseObservationReferences(track.ObservationReferences.Count);
                _capacityBudget.ReleaseTrack();
                _tracks.Remove(id);
            }
        }

        private bool PruneHistory(TrackRecord track, long currentTick)
        {
            bool changed = false;
            int removed = 0;
            for (int index = track.ObservationReferences.Count - 1; index >= 0; index--)
            {
                ObservationReference reference = track.ObservationReferences[index];
                if (currentTick - reference.ObservationId.ObservationTickIndex > _config.ObservationRetentionTicks)
                {
                    track.ObservationReferences.RemoveAt(index);
                    removed++;
                    changed = true;
                }
            }

            if (removed > 0)
            {
                _capacityBudget.ReleaseObservationReferences(removed);
            }

            for (int index = track.ActivationObservations.Count - 1; index >= 0; index--)
            {
                if (currentTick - track.ActivationObservations[index].TickIndex > _config.ActivationWindowTicks)
                {
                    track.ActivationObservations.RemoveAt(index);
                }
            }

            return changed;
        }

        private bool TryAppendReference(TrackRecord track, ObservationEnvelope envelope, long currentTick)
        {
            PruneHistory(track, currentTick);
            ObservationReference replaced = null;
            if (track.ObservationReferences.Count >= _config.ObservationBufferCapacity)
            {
                replaced = track.ObservationReferences[0];
                track.ObservationReferences.RemoveAt(0);
                _capacityBudget.ReleaseObservationReferences(1);
            }

            if (!_capacityBudget.TryReserveObservationReference())
            {
                if (replaced != null)
                {
                    track.ObservationReferences.Insert(0, replaced);
                    if (!_capacityBudget.TryReserveObservationReference())
                    {
                        throw new InvalidOperationException("A released Observation reference capacity could not be restored.");
                    }
                }

                return false;
            }

            var reference = new ObservationReference(
                envelope.Observation.Id,
                envelope.Observation.ObservedAtSeconds);
            int insertionIndex = track.ObservationReferences.Count;
            while (insertionIndex > 0)
            {
                ObservationReference previous = track.ObservationReferences[insertionIndex - 1];
                int timeComparison = previous.ObservedAtSeconds.CompareTo(reference.ObservedAtSeconds);
                if (timeComparison < 0
                    || (timeComparison == 0 && previous.ObservationId.CompareTo(reference.ObservationId) <= 0))
                {
                    break;
                }

                insertionIndex--;
            }

            track.ObservationReferences.Insert(insertionIndex, reference);
            return true;
        }

        private static void AddActivationObservation(
            TrackRecord track,
            ObservationId observationId,
            long observationTick)
        {
            track.ActivationObservations.Add(new ActivationObservation(observationId, observationTick));
        }

        private void PruneActivationObservations(TrackRecord track, long currentTick)
        {
            for (int index = track.ActivationObservations.Count - 1; index >= 0; index--)
            {
                if (currentTick - track.ActivationObservations[index].TickIndex > _config.ActivationWindowTicks)
                {
                    track.ActivationObservations.RemoveAt(index);
                }
            }
        }

        private void RememberObservation(ObservationId observationId, long tickIndex)
        {
            _deduplicated.Add(observationId, tickIndex);
            _deduplicationOrder.Enqueue(new DeduplicationEntry(observationId, tickIndex));
            while (_deduplicationOrder.Count > _config.ObservationDedupCapacity)
            {
                RemoveOldestDeduplicationEntry();
            }
        }

        private void ExpireDeduplicationEntries(long currentTick)
        {
            while (_deduplicationOrder.Count > 0)
            {
                DeduplicationEntry entry = _deduplicationOrder.Peek();
                if (currentTick - entry.TickIndex <= _config.ObservationDedupWindowTicks)
                {
                    break;
                }

                RemoveOldestDeduplicationEntry();
            }
        }

        private void RemoveOldestDeduplicationEntry()
        {
            DeduplicationEntry entry = _deduplicationOrder.Dequeue();
            long tickIndex;
            if (_deduplicated.TryGetValue(entry.ObservationId, out tickIndex) && tickIndex == entry.TickIndex)
            {
                _deduplicated.Remove(entry.ObservationId);
            }
        }

        private bool IsValidObservation(ObservationEnvelope envelope)
        {
            ISensorObservation observation = envelope.Observation;
            return observation.SensorId.IsValid
                && observation.Id.SensorId == observation.SensorId
                && observation.EstimatedPosition != null
                && IsFiniteNonNegative(observation.ObservedAtSeconds)
                && IsFiniteNonNegative(observation.ProcessedAtSeconds)
                && observation.ProcessedAtSeconds >= observation.ObservedAtSeconds
                && IsFinitePositive(observation.MeasuredRangeMeters)
                && IsFinite(observation.MeasuredBearingDegrees)
                && observation.MeasuredBearingDegrees >= 0.0
                && observation.MeasuredBearingDegrees < 360.0
                && IsFinite(observation.MeasuredElevationDegrees)
                && observation.MeasuredElevationDegrees >= -90.0
                && observation.MeasuredElevationDegrees <= 90.0
                && IsFinite(observation.Confidence)
                && observation.Confidence >= 0.0
                && observation.Confidence <= 1.0
                && Enum.IsDefined(typeof(ObservationQuality), observation.Quality)
                && Enum.IsDefined(typeof(ObservationContactCategory), observation.ContactCategory)
                && Enum.IsDefined(typeof(DetectionClass), envelope.DetectedClass);
        }

        private void PublishCreated(TrackRecord track, SimulationTickContext context)
        {
            _eventBus.Publish(new TrackCreatedEvent(
                _eventIdGenerator.NextId(),
                context.TickIndex,
                context.SimulationTimeSeconds,
                _facilityId,
                track.CreateSnapshot()));
        }

        private void PublishUpdate(TrackRecord track, SimulationTickContext context, TrackStatus previousStatus)
        {
            TrackSnapshot snapshot = track.CreateSnapshot();
            _eventBus.Publish(new TrackUpdatedEvent(
                _eventIdGenerator.NextId(),
                context.TickIndex,
                context.SimulationTimeSeconds,
                _facilityId,
                snapshot));
            if (previousStatus != track.Status)
            {
                _eventBus.Publish(new TrackStateChangedEvent(
                    _eventIdGenerator.NextId(),
                    context.TickIndex,
                    context.SimulationTimeSeconds,
                    _facilityId,
                    previousStatus,
                    snapshot));
            }
        }

        private void LogCapacityExceeded(ObservationId observationId)
        {
            _logger.Log(
                SimulationLogLevel.Warning,
                SimulationLogCategory.CoreError,
                nameof(TrackManager),
                "tracking.capacity.exceeded",
                "The newest Observation was rejected because a configured Track capacity was exhausted.",
                _facilityId);
        }

        private void LogStaleObservation(ObservationId observationId)
        {
            _logger.Log(
                SimulationLogLevel.Debug,
                SimulationLogCategory.CoreError,
                nameof(TrackManager),
                "tracking.observation.stale",
                "An invalid, out-of-order, or expired Observation was rejected.",
                _facilityId);
        }

        private void LogRejectedObservation(ObservationId observationId, string code, string message)
        {
            _logger.Log(
                SimulationLogLevel.Warning,
                SimulationLogCategory.CoreError,
                nameof(TrackManager),
                code,
                message,
                _facilityId);
        }

        private static int CompareEnvelopes(ObservationEnvelope left, ObservationEnvelope right)
        {
            int timeComparison = left.Observation.ObservedAtSeconds.CompareTo(right.Observation.ObservedAtSeconds);
            if (timeComparison != 0)
            {
                return timeComparison;
            }

            int sensorComparison = left.Observation.SensorId.CompareTo(right.Observation.SensorId);
            return sensorComparison != 0
                ? sensorComparison
                : left.Observation.Id.CompareTo(right.Observation.Id);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool IsFiniteNonNegative(double value)
        {
            return IsFinite(value) && value >= 0.0;
        }

        private static bool IsFinitePositive(double value)
        {
            return IsFinite(value) && value > 0.0;
        }

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TrackManager));
            }
        }

        private static TrackingConfig CopyConfig(TrackingConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            return new TrackingConfig
            {
                AssociationDistanceMeters = config.AssociationDistanceMeters,
                AssociationMaximumAgeTicks = config.AssociationMaximumAgeTicks,
                ActivationObservationCount = config.ActivationObservationCount,
                ActivationWindowTicks = config.ActivationWindowTicks,
                CoastAfterTicks = config.CoastAfterTicks,
                LostAfterTicks = config.LostAfterTicks,
                ReacquireWindowTicks = config.ReacquireWindowTicks,
                ArchiveAfterTicks = config.ArchiveAfterTicks,
                ClosedRetentionTicks = config.ClosedRetentionTicks,
                SmoothingAlpha = config.SmoothingAlpha,
                MotionChangeThresholdMeters = config.MotionChangeThresholdMeters,
                ConfidenceGain = config.ConfidenceGain,
                ConfidenceDecayPerTick = config.ConfidenceDecayPerTick,
                LostConfidenceMaximum = config.LostConfidenceMaximum,
                MeasurementUncertaintyFloorMeters = config.MeasurementUncertaintyFloorMeters,
                UncertaintyGrowthMetersPerTick = config.UncertaintyGrowthMetersPerTick,
                UncertaintyMaximumMeters = config.UncertaintyMaximumMeters,
                ObservationBufferCapacity = config.ObservationBufferCapacity,
                TotalObservationBufferCapacity = config.TotalObservationBufferCapacity,
                ObservationInboxCapacity = config.ObservationInboxCapacity,
                ObservationDedupCapacity = config.ObservationDedupCapacity,
                ObservationDedupWindowTicks = config.ObservationDedupWindowTicks,
                ObservationRetentionTicks = config.ObservationRetentionTicks,
                GlobalTrackCapacity = config.GlobalTrackCapacity
            };
        }

        private readonly struct DeduplicationEntry
        {
            public DeduplicationEntry(ObservationId observationId, long tickIndex)
            {
                ObservationId = observationId;
                TickIndex = tickIndex;
            }

            public ObservationId ObservationId { get; }
            public long TickIndex { get; }
        }
    }
}

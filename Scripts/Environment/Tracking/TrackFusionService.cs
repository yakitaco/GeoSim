using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Environment.Communication;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Fuses sanitized Facility Track reports into a central estimate-only feed.</summary>
    public sealed class TrackFusionService : ISimulationTickSystem, ITrackFeed, IDisposable
    {
        private readonly EntityId _facilityId;
        private readonly TrackingConfig _trackingConfig;
        private readonly CommunicationConfig _communicationConfig;
        private readonly CommunicationNetwork _network;
        private readonly TrackIdGenerator _trackIdGenerator;
        private readonly TrackCapacityBudget _capacityBudget;
        private readonly SimulationEventBus _eventBus;
        private readonly SimulationEventIdGenerator _eventIdGenerator;
        private readonly SimulationLogger _logger;
        private readonly TrackEstimator _estimator;
        private readonly SortedDictionary<TrackId, TrackRecord> _tracks = new SortedDictionary<TrackId, TrackRecord>();
        private readonly Dictionary<SourceTrackReference, TrackId> _centralTrackBySource = new Dictionary<SourceTrackReference, TrackId>();
        private readonly Dictionary<SourceTrackReference, long> _sourceVersions = new Dictionary<SourceTrackReference, long>();
        private readonly Dictionary<CommunicationMessageId, long> _seenMessages = new Dictionary<CommunicationMessageId, long>();
        private readonly Queue<MessageDeduplicationEntry> _messageOrder = new Queue<MessageDeduplicationEntry>();
        private long _lastTickIndex = -1L;
        private bool _disposed;

        /// <summary>Initializes central estimate fusion and the read-only Track feed.</summary>
        public TrackFusionService(
            EntityId facilityId,
            TrackingConfig trackingConfig,
            CommunicationConfig communicationConfig,
            CommunicationNetwork network,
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
                throw new ArgumentException("A valid central Facility identifier is required.", nameof(facilityId));
            }

            _facilityId = facilityId;
            _trackingConfig = CopyTrackingConfig(trackingConfig);
            _communicationConfig = CopyCommunicationConfig(communicationConfig);
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _trackIdGenerator = trackIdGenerator ?? throw new ArgumentNullException(nameof(trackIdGenerator));
            _capacityBudget = capacityBudget ?? throw new ArgumentNullException(nameof(capacityBudget));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _eventIdGenerator = eventIdGenerator ?? throw new ArgumentNullException(nameof(eventIdGenerator));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _estimator = new TrackEstimator(geodesicCalculator);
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

        /// <inheritdoc />
        public event Action<TrackUpdatedEvent> TrackUpdated;

        /// <summary>Gets the current number of central estimates and retained archives.</summary>
        public int TrackCount { get { EnsureActive(); return _tracks.Count; } }

        /// <inheritdoc />
        public IReadOnlyList<CommandTrackView> GetSnapshot()
        {
            EnsureActive();
            var views = new List<CommandTrackView>(_tracks.Count);
            foreach (TrackRecord track in _tracks.Values)
            {
                views.Add(new CommandTrackView(track.CreateSnapshot(), Math.Max(0L, _lastTickIndex), _communicationConfig.StaleAfterTicks));
            }

            return views.AsReadOnly();
        }

        /// <inheritdoc />
        public TrackLookupResult TryGet(TrackId trackId)
        {
            EnsureActive();
            TrackRecord track;
            if (!trackId.IsValid || !_tracks.TryGetValue(trackId, out track))
            {
                return new TrackLookupResult(TrackLookupStatus.NotFound, null);
            }

            var view = new CommandTrackView(track.CreateSnapshot(), Math.Max(0L, _lastTickIndex), _communicationConfig.StaleAfterTicks);
            TrackLookupStatus status = track.Status == TrackStatus.Closed
                ? TrackLookupStatus.Closed
                : view.IsStale
                    ? TrackLookupStatus.Stale
                    : TrackLookupStatus.Available;
            return new TrackLookupResult(status, view);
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
                throw new InvalidOperationException("TrackFusionService ticks must be monotonic.");
            }

            _lastTickIndex = context.TickIndex;
            ExpireMessageDeduplication(context.TickIndex);
            IReadOnlyList<CommunicationDelivery> received = _network.DrainDeliveries(_facilityId);
            var deliveries = new List<CommunicationDelivery>(received);
            deliveries.Sort(CompareDeliveries);
            foreach (CommunicationDelivery delivery in deliveries)
            {
                ProcessDelivery(delivery, context);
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
            _centralTrackBySource.Clear();
            _sourceVersions.Clear();
            _seenMessages.Clear();
            _messageOrder.Clear();
            TrackUpdated = null;
            _disposed = true;
        }

        private void ProcessDelivery(CommunicationDelivery delivery, SimulationTickContext context)
        {
            CommunicationMessage message = delivery.Message;
            if (_seenMessages.ContainsKey(message.MessageId))
            {
                return;
            }

            RememberMessage(message.MessageId, context.TickIndex);
            TrackSnapshot report = message.Payload;
            var sourceReference = new SourceTrackReference(message.SourceFacilityId, report.TrackId);
            long previousVersion;
            if (_sourceVersions.TryGetValue(sourceReference, out previousVersion) && report.Version <= previousVersion)
            {
                return;
            }

            if (message.MessageType != CommunicationMessageType.TrackReport
                || message.SchemaVersion != CommunicationMessage.CurrentSchemaVersion
                || message.DestinationFacilityId != _facilityId
                || delivery.ReceivedAtTickIndex >= message.ExpiryTickIndex
                || report.LastObservedTickIndex > message.SentAtTickIndex
                || report.LastUpdatedTickIndex > message.SentAtTickIndex
                || report.LastObservedAtSeconds > message.SentAtSeconds
                || report.LastUpdatedAtSeconds > message.SentAtSeconds
                || context.TickIndex - report.LastObservedTickIndex
                    > (report.Status == TrackStatus.Lost
                        ? _trackingConfig.ReacquireWindowTicks
                        : _trackingConfig.AssociationMaximumAgeTicks))
            {
                LogRejectedReport(message.MessageId, "tracking.report.invalid", "An expired, stale, or invalid estimate report was rejected.");
                return;
            }

            TrackRecord centralTrack;
            TrackId centralTrackId;
            if (_centralTrackBySource.TryGetValue(sourceReference, out centralTrackId)
                && _tracks.TryGetValue(centralTrackId, out centralTrack))
            {
                if (centralTrack.Status == TrackStatus.Closed)
                {
                    _centralTrackBySource.Remove(sourceReference);
                }
                else if (!UpdateCentralTrack(centralTrack, report, delivery, context))
                {
                    return;
                }
                else
                {
                    _sourceVersions[sourceReference] = report.Version;
                    return;
                }
            }

            bool ambiguous;
            bool categoryConflict;
            TrackRecord match = FindCentralMatch(report, context.TickIndex, out ambiguous, out categoryConflict);
            if (ambiguous || categoryConflict)
            {
                MarkFusionConflicts(report, context);
                if (!CreateCentralTrack(report, message.SourceFacilityId, delivery, context, true))
                {
                    return;
                }
            }
            else if (match != null)
            {
                if (!UpdateCentralTrack(match, report, delivery, context))
                {
                    return;
                }

                _centralTrackBySource[sourceReference] = match.Id;
            }
            else if (!CreateCentralTrack(report, message.SourceFacilityId, delivery, context, false))
            {
                return;
            }

            _sourceVersions[sourceReference] = report.Version;
        }

        private TrackRecord FindCentralMatch(
            TrackSnapshot report,
            long currentTick,
            out bool ambiguous,
            out bool categoryConflict)
        {
            TrackRecord best = null;
            double bestDistance = double.PositiveInfinity;
            ambiguous = false;
            categoryConflict = false;
            bool hasCategoryConflict = false;
            foreach (TrackRecord track in _tracks.Values)
            {
                if (track.Status == TrackStatus.Closed)
                {
                    continue;
                }

                long age = currentTick - track.LastObservedTickIndex;
                int maximumAge = track.Status == TrackStatus.Lost
                    ? _trackingConfig.ReacquireWindowTicks
                    : _trackingConfig.AssociationMaximumAgeTicks;
                if (age < 0 || age > maximumAge)
                {
                    continue;
                }

                double distance;
                if (!_estimator.TryCalculateSeparation(track.EstimatedCoordinate, report.EstimatedCoordinate, out distance))
                {
                    continue;
                }

                double threshold = _trackingConfig.AssociationDistanceMeters
                    + track.PositionUncertaintyMeters
                    + report.PositionUncertaintyMeters;
                if (distance > threshold)
                {
                    continue;
                }

                if (track.DetectionClass != report.DetectionClass)
                {
                    hasCategoryConflict = true;
                    continue;
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = track;
                    ambiguous = false;
                }
                else if (distance == bestDistance)
                {
                    ambiguous = true;
                    if (best == null || track.Id.CompareTo(best.Id) < 0)
                    {
                        best = track;
                    }
                }
            }

            categoryConflict = hasCategoryConflict;
            return best;
        }

        private bool CreateCentralTrack(
            TrackSnapshot report,
            EntityId sourceFacilityId,
            CommunicationDelivery delivery,
            SimulationTickContext context,
            bool fusionConflict)
        {
            if (!_capacityBudget.TryReserveTrack())
            {
                LogCapacityExceeded();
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

            var track = new TrackRecord(id, _facilityId, report, delivery)
            {
                FusionConflict = fusionConflict || report.FusionConflict
            };
            if (!ReplaceHistory(track, report.ObservationReferences, context.TickIndex))
            {
                _capacityBudget.ReleaseTrack();
                LogCapacityExceeded();
                return false;
            }

            track.SourceFacilityIds.Add(sourceFacilityId);
            track.LastUpdatedAtSeconds = context.SimulationTimeSeconds;
            track.LastUpdatedTickIndex = context.TickIndex;
            track.Version++;
            _tracks.Add(id, track);
            _centralTrackBySource[new SourceTrackReference(sourceFacilityId, report.TrackId)] = id;
            PublishUpdate(track, context, track.Status, true);
            return true;
        }

        private bool UpdateCentralTrack(
            TrackRecord track,
            TrackSnapshot report,
            CommunicationDelivery delivery,
            SimulationTickContext context)
        {
            if (track.Status == TrackStatus.Closed
                || report.LastObservedTickIndex < track.LastObservedTickIndex)
            {
                return false;
            }

            GeoCoordinate estimate;
            double separation;
            if (!_estimator.TryBlend(
                    track.EstimatedCoordinate,
                    report.EstimatedCoordinate,
                    _trackingConfig.SmoothingAlpha,
                    out estimate)
                || !_estimator.TryCalculateSeparation(
                    track.EstimatedCoordinate,
                    report.EstimatedCoordinate,
                    out separation))
            {
                LogRejectedReport(default(CommunicationMessageId), "tracking.report.estimate.rejected", "The geodesic fusion update was rejected.");
                return false;
            }

            if (!ReplaceHistory(track, report.ObservationReferences, context.TickIndex))
            {
                LogCapacityExceeded();
                return false;
            }

            TrackStatus previousStatus = track.Status;
            track.EstimatedCoordinate = estimate;
            track.PositionUncertaintyMeters = Math.Max(
                _trackingConfig.MeasurementUncertaintyFloorMeters,
                track.PositionUncertaintyMeters * (1.0 - _trackingConfig.SmoothingAlpha)
                    + report.PositionUncertaintyMeters * _trackingConfig.SmoothingAlpha);
            long observationAge = context.TickIndex - report.LastObservedTickIndex;
            double freshness = Math.Max(0.0, 1.0 - ((double)observationAge / _trackingConfig.AssociationMaximumAgeTicks));
            track.Confidence = Math.Min(
                1.0,
                track.Confidence + _trackingConfig.ConfidenceGain * report.Confidence * freshness);
            track.MotionStateEstimate = separation > _trackingConfig.MotionChangeThresholdMeters
                ? MotionStateEstimate.PositionChanged
                : MotionStateEstimate.NoChangeObserved;
            if (report.LastObservedTickIndex >= track.LastObservedTickIndex)
            {
                track.LastObservedAtSeconds = report.LastObservedAtSeconds;
                track.LastObservedTickIndex = report.LastObservedTickIndex;
            }

            track.LastReceivedAtSeconds = delivery.ReceivedAtSeconds;
            track.LastReceivedTickIndex = delivery.ReceivedAtTickIndex;
            track.LastUpdatedAtSeconds = context.SimulationTimeSeconds;
            track.LastUpdatedTickIndex = context.TickIndex;
            track.AssociationAmbiguous = false;
            track.SourceFacilityIds.Add(delivery.Message.SourceFacilityId);
            foreach (EntityId source in report.SourceFacilityIds)
            {
                track.SourceFacilityIds.Add(source);
            }

            foreach (SensorId sensor in report.SourceSensorIds)
            {
                track.SourceSensorIds.Add(sensor);
            }

            track.FusionConflict |= report.FusionConflict;
            if (report.Status == TrackStatus.Closed)
            {
                track.Status = TrackStatus.Closed;
                track.ClosedAtTickIndex = context.TickIndex;
            }
            else if (report.Status == TrackStatus.Active)
            {
                track.Status = TrackStatus.Active;
                track.ClosedAtTickIndex = -1L;
            }
            else if (report.Status == TrackStatus.Coasting)
            {
                track.Status = TrackStatus.Coasting;
            }
            else if (report.Status == TrackStatus.Lost)
            {
                track.Status = TrackStatus.Lost;
            }
            else if (track.Status == TrackStatus.Tentative
                && context.TickIndex - track.CreatedAtTickIndex >= _trackingConfig.ActivationWindowTicks)
            {
                track.Status = TrackStatus.Closed;
                track.ClosedAtTickIndex = context.TickIndex;
            }
            else if (track.Status == TrackStatus.Coasting || track.Status == TrackStatus.Lost)
            {
                track.Status = TrackStatus.Active;
            }

            track.Version++;
            PublishUpdate(track, context, previousStatus, false);
            return true;
        }

        private bool ReplaceHistory(
            TrackRecord track,
            IReadOnlyList<ObservationReference> incoming,
            long currentTick)
        {
            var combinedById = new Dictionary<ObservationId, ObservationReference>();
            foreach (ObservationReference reference in track.ObservationReferences)
            {
                if (currentTick - reference.ObservationId.ObservationTickIndex <= _trackingConfig.ObservationRetentionTicks)
                {
                    combinedById[reference.ObservationId] = reference;
                }
            }

            foreach (ObservationReference reference in incoming)
            {
                if (currentTick - reference.ObservationId.ObservationTickIndex <= _trackingConfig.ObservationRetentionTicks)
                {
                    combinedById[reference.ObservationId] = reference;
                }
            }

            var final = new List<ObservationReference>(combinedById.Values);
            final.Sort(CompareObservationReferences);
            if (final.Count > _trackingConfig.ObservationBufferCapacity)
            {
                final.RemoveRange(0, final.Count - _trackingConfig.ObservationBufferCapacity);
            }

            int previousCount = track.ObservationReferences.Count;
            int reservationCount = final.Count - previousCount;
            if (reservationCount > 0 && !_capacityBudget.TryReserveObservationReferences(reservationCount))
            {
                return false;
            }

            track.ObservationReferences.Clear();
            track.ObservationReferences.AddRange(final);
            if (reservationCount < 0)
            {
                _capacityBudget.ReleaseObservationReferences(-reservationCount);
            }

            return true;
        }

        private void MarkFusionConflicts(TrackSnapshot report, SimulationTickContext context)
        {
            foreach (TrackRecord track in _tracks.Values)
            {
                if (track.Status == TrackStatus.Closed)
                {
                    continue;
                }

                double distance;
                if (!_estimator.TryCalculateSeparation(track.EstimatedCoordinate, report.EstimatedCoordinate, out distance))
                {
                    continue;
                }

                double threshold = _trackingConfig.AssociationDistanceMeters
                    + track.PositionUncertaintyMeters
                    + report.PositionUncertaintyMeters;
                if (distance > threshold)
                {
                    continue;
                }

                if (!track.FusionConflict)
                {
                    TrackStatus previousStatus = track.Status;
                    track.FusionConflict = true;
                    track.LastUpdatedAtSeconds = context.SimulationTimeSeconds;
                    track.LastUpdatedTickIndex = context.TickIndex;
                    track.Version++;
                    PublishUpdate(track, context, previousStatus, false);
                }
            }
        }

        private void AdvanceTracks(SimulationTickContext context)
        {
            var removed = new List<TrackId>();
            foreach (TrackRecord track in _tracks.Values)
            {
                TrackStatus previousStatus = track.Status;
                long age = context.TickIndex - track.LastObservedTickIndex;
                bool changed = false;
                switch (track.Status)
                {
                    case TrackStatus.Tentative:
                        if (context.TickIndex - track.CreatedAtTickIndex >= _trackingConfig.ActivationWindowTicks)
                        {
                            track.Status = TrackStatus.Closed;
                            track.ClosedAtTickIndex = context.TickIndex;
                            changed = true;
                        }
                        break;
                    case TrackStatus.Active:
                        if (age >= _trackingConfig.CoastAfterTicks)
                        {
                            track.Status = TrackStatus.Coasting;
                            changed = true;
                        }
                        break;
                    case TrackStatus.Coasting:
                        if (age >= _trackingConfig.LostAfterTicks)
                        {
                            track.Status = TrackStatus.Lost;
                            changed = true;
                        }
                        break;
                    case TrackStatus.Lost:
                        if (age >= _trackingConfig.ArchiveAfterTicks)
                        {
                            track.Status = TrackStatus.Closed;
                            track.ClosedAtTickIndex = context.TickIndex;
                            changed = true;
                        }
                        break;
                }

                if (track.Status == TrackStatus.Coasting || track.Status == TrackStatus.Lost)
                {
                    double uncertainty = Math.Min(
                        _trackingConfig.UncertaintyMaximumMeters,
                        track.PositionUncertaintyMeters + _trackingConfig.UncertaintyGrowthMetersPerTick);
                    double confidenceMaximum = track.Status == TrackStatus.Lost
                        ? _trackingConfig.LostConfidenceMaximum
                        : 1.0;
                    double confidence = Math.Min(
                        confidenceMaximum,
                        Math.Max(0.0, track.Confidence - _trackingConfig.ConfidenceDecayPerTick));
                    if (uncertainty != track.PositionUncertaintyMeters || confidence != track.Confidence)
                    {
                        track.PositionUncertaintyMeters = uncertainty;
                        track.Confidence = confidence;
                        changed = true;
                    }
                }

                if (changed)
                {
                    track.LastUpdatedAtSeconds = context.SimulationTimeSeconds;
                    track.LastUpdatedTickIndex = context.TickIndex;
                    track.Version++;
                    PublishUpdate(track, context, previousStatus, false);
                }

                if (track.Status == TrackStatus.Closed
                    && context.TickIndex - track.ClosedAtTickIndex >= _trackingConfig.ClosedRetentionTicks)
                {
                    removed.Add(track.Id);
                }
            }

            foreach (TrackId id in removed)
            {
                TrackRecord track = _tracks[id];
                _capacityBudget.ReleaseObservationReferences(track.ObservationReferences.Count);
                _capacityBudget.ReleaseTrack();
                _tracks.Remove(id);
                RemoveSourceMappings(id);
            }
        }

        private void RemoveSourceMappings(TrackId centralTrackId)
        {
            var removed = new List<SourceTrackReference>();
            foreach (KeyValuePair<SourceTrackReference, TrackId> pair in _centralTrackBySource)
            {
                if (pair.Value == centralTrackId)
                {
                    removed.Add(pair.Key);
                }
            }

            foreach (SourceTrackReference key in removed)
            {
                _centralTrackBySource.Remove(key);
            }
        }

        private void RememberMessage(CommunicationMessageId messageId, long tickIndex)
        {
            _seenMessages.Add(messageId, tickIndex);
            _messageOrder.Enqueue(new MessageDeduplicationEntry(messageId, tickIndex));
            while (_messageOrder.Count > _communicationConfig.DeduplicationCapacity)
            {
                RemoveOldestMessage();
            }
        }

        private void ExpireMessageDeduplication(long currentTick)
        {
            while (_messageOrder.Count > 0)
            {
                MessageDeduplicationEntry entry = _messageOrder.Peek();
                if (currentTick - entry.TickIndex <= _communicationConfig.DeduplicationWindowTicks)
                {
                    break;
                }

                RemoveOldestMessage();
            }
        }

        private void RemoveOldestMessage()
        {
            MessageDeduplicationEntry entry = _messageOrder.Dequeue();
            long tick;
            if (_seenMessages.TryGetValue(entry.MessageId, out tick) && tick == entry.TickIndex)
            {
                _seenMessages.Remove(entry.MessageId);
            }
        }

        private void PublishUpdate(TrackRecord track, SimulationTickContext context, TrackStatus previousStatus, bool created)
        {
            TrackSnapshot snapshot = track.CreateSnapshot();
            var updateEvent = new TrackUpdatedEvent(
                _eventIdGenerator.NextId(),
                context.TickIndex,
                context.SimulationTimeSeconds,
                _facilityId,
                snapshot);
            _eventBus.Publish(updateEvent);
            Action<TrackUpdatedEvent> handler = TrackUpdated;
            if (handler != null)
            {
                handler(updateEvent);
            }

            if (created)
            {
                _eventBus.Publish(new TrackCreatedEvent(
                    _eventIdGenerator.NextId(),
                    context.TickIndex,
                    context.SimulationTimeSeconds,
                    _facilityId,
                    snapshot));
            }
            else if (previousStatus != track.Status)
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

        private void LogCapacityExceeded()
        {
            _logger.Log(
                SimulationLogLevel.Warning,
                SimulationLogCategory.CoreError,
                nameof(TrackFusionService),
                "tracking.capacity.exceeded",
                "A Track report was rejected because the World capacity was exhausted.",
                _facilityId);
        }

        private void LogRejectedReport(CommunicationMessageId messageId, string code, string message)
        {
            _logger.Log(
                SimulationLogLevel.Warning,
                SimulationLogCategory.CoreError,
                nameof(TrackFusionService),
                code,
                message + " Message " + messageId + ".",
                _facilityId);
        }

        private static int CompareDeliveries(CommunicationDelivery left, CommunicationDelivery right)
        {
            int tickComparison = left.ReceivedAtTickIndex.CompareTo(right.ReceivedAtTickIndex);
            if (tickComparison != 0)
            {
                return tickComparison;
            }

            int sourceComparison = left.Message.SourceFacilityId.CompareTo(right.Message.SourceFacilityId);
            return sourceComparison != 0
                ? sourceComparison
                : left.Message.MessageId.CompareTo(right.Message.MessageId);
        }

        private static int CompareObservationReferences(ObservationReference left, ObservationReference right)
        {
            int timeComparison = left.ObservedAtSeconds.CompareTo(right.ObservedAtSeconds);
            return timeComparison != 0
                ? timeComparison
                : left.ObservationId.CompareTo(right.ObservationId);
        }

        private static TrackingConfig CopyTrackingConfig(TrackingConfig config)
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

        private static CommunicationConfig CopyCommunicationConfig(CommunicationConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            return new CommunicationConfig
            {
                DelayMode = config.DelayMode,
                DefaultDelayTicks = config.DefaultDelayTicks,
                MinimumDelayTicks = config.MinimumDelayTicks,
                MaximumDelayTicks = config.MaximumDelayTicks,
                LossProbability = config.LossProbability,
                DuplicateProbability = config.DuplicateProbability,
                MessageTtlTicks = config.MessageTtlTicks,
                MaxQueuedTicks = config.MaxQueuedTicks,
                QueueCapacity = config.QueueCapacity,
                DeduplicationCapacity = config.DeduplicationCapacity,
                DeduplicationWindowTicks = config.DeduplicationWindowTicks,
                MaxMessageBytes = config.MaxMessageBytes,
                TrackReportPeriodTicks = config.TrackReportPeriodTicks,
                Links = config.Links == null ? null : new List<CommunicationLinkConfig>(config.Links),
                StaleAfterTicks = config.StaleAfterTicks
            };
        }

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TrackFusionService));
            }
        }

        private readonly struct SourceTrackReference : IEquatable<SourceTrackReference>
        {
            public SourceTrackReference(EntityId facilityId, TrackId trackId)
            {
                FacilityId = facilityId;
                TrackId = trackId;
            }

            public EntityId FacilityId { get; }
            public TrackId TrackId { get; }

            public bool Equals(SourceTrackReference other)
            {
                return FacilityId == other.FacilityId && TrackId == other.TrackId;
            }

            public override bool Equals(object obj)
            {
                return obj is SourceTrackReference && Equals((SourceTrackReference)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (FacilityId.GetHashCode() * 397) ^ TrackId.GetHashCode();
                }
            }
        }

        private readonly struct MessageDeduplicationEntry
        {
            public MessageDeduplicationEntry(CommunicationMessageId messageId, long tickIndex)
            {
                MessageId = messageId;
                TickIndex = tickIndex;
            }

            public CommunicationMessageId MessageId { get; }
            public long TickIndex { get; }
        }
    }
}

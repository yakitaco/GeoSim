using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using GeoSim.Core;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Implements sensor lifecycle, bounded delayed output, and publication ownership.</summary>
    public abstract class SensorBase : ISensorModel
    {
        private readonly SimulationContext _context;
        private readonly int _maximumPendingObservations;
        private readonly Queue<PendingObservation> _pendingObservations = new Queue<PendingObservation>();
        private IReadOnlyList<ISensorObservation> _latestObservations =
            new ReadOnlyCollection<ISensorObservation>(new ISensorObservation[0]);
        private long _lastOverflowLogTick = -1;

        /// <summary>Initializes a sensor owned by one simulation context.</summary>
        protected SensorBase(
            SensorId id,
            int maximumPendingObservations,
            IRandomStream randomStream,
            SimulationContext context)
        {
            if (!id.IsValid)
            {
                throw new ArgumentException("A valid sensor identifier is required.", nameof(id));
            }

            if (maximumPendingObservations < 1 || maximumPendingObservations > 65536)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumPendingObservations));
            }

            _context = context ?? throw new ArgumentNullException(nameof(context));
            RandomStream = randomStream ?? throw new ArgumentNullException(nameof(randomStream));
            Id = id;
            _maximumPendingObservations = maximumPendingObservations;
            Status = SensorStatus.Created;
            Transition(SensorStatus.Ready);
        }

        /// <inheritdoc />
        public SensorId Id { get; }
        /// <inheritdoc />
        public SensorStatus Status { get; private set; }
        /// <inheritdoc />
        public IReadOnlyList<ISensorObservation> LatestObservations { get { return _latestObservations; } }

        /// <inheritdoc />
        public abstract void CollectQueryResults(SimulationTickContext context);

        /// <inheritdoc />
        public void SetEnabled(bool enabled)
        {
            EnsureNotDisposed();
            if (Status == SensorStatus.Faulted)
            {
                return;
            }

            if (enabled)
            {
                if (Status == SensorStatus.Disabled)
                {
                    Transition(SensorStatus.Active);
                }
                else if (Status == SensorStatus.Ready)
                {
                    Transition(SensorStatus.Active);
                }

                return;
            }

            if (Status == SensorStatus.Active)
            {
                _pendingObservations.Clear();
                SetLatestObservations(new ISensorObservation[0]);
                OnDisabled();
                Transition(SensorStatus.Disabled);
            }
            else if (Status == SensorStatus.Ready)
            {
                Transition(SensorStatus.Disabled);
            }
        }

        /// <inheritdoc />
        public virtual void Dispose()
        {
            if (Status == SensorStatus.Disposed)
            {
                return;
            }

            OnDispose();
            _pendingObservations.Clear();
            SetLatestObservations(new ISensorObservation[0]);
            Transition(SensorStatus.Disposed);
        }

        internal void BeginPublication()
        {
            SetLatestObservations(new ISensorObservation[0]);
        }

        internal bool Enqueue(PendingObservation observation, long currentTickIndex)
        {
            if (Status != SensorStatus.Active)
            {
                return false;
            }

            if (_pendingObservations.Count >= _maximumPendingObservations)
            {
                if (_lastOverflowLogTick != currentTickIndex)
                {
                    _context.Logger.Log(
                        SimulationLogLevel.Warning,
                        SimulationLogCategory.SensorError,
                        nameof(SensorBase),
                        "sensor.observation.queue.overflow",
                        "The newest observation was rejected because the sensor queue is full.");
                    _lastOverflowLogTick = currentTickIndex;
                }

                return false;
            }

            _pendingObservations.Enqueue(observation);
            return true;
        }

        internal IReadOnlyList<ISensorObservation> PublishDue(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var published = new List<ISensorObservation>();
            if (Status == SensorStatus.Active)
            {
                while (_pendingObservations.Count > 0
                    && _pendingObservations.Peek().DueTickIndex <= context.TickIndex)
                {
                    PendingObservation pending = _pendingObservations.Dequeue();
                    var observation = new RadarObservation(
                        pending.Id,
                        pending.ObservedAtSeconds,
                        context.SimulationTimeSeconds,
                        pending.EstimatedPosition,
                        pending.MeasuredRangeMeters,
                        pending.MeasuredBearingDegrees,
                        pending.MeasuredElevationDegrees,
                        pending.Quality,
                        pending.Confidence,
                        pending.ContactCategory);
                    published.Add(observation);
                    _context.EventBus.Publish(new ObservationProducedEvent(
                        _context.EventIdGenerator.NextId(),
                        context.TickIndex,
                        context.SimulationTimeSeconds,
                        observation));
                }
            }

            SetLatestObservations(published.ToArray());
            return _latestObservations;
        }

        internal void Fault(string errorCode)
        {
            EnsureNotDisposed();
            if (Status == SensorStatus.Faulted)
            {
                return;
            }

            _pendingObservations.Clear();
            SetLatestObservations(new ISensorObservation[0]);
            OnFaulted();
            Transition(SensorStatus.Faulted);
            _context.Logger.Log(
                SimulationLogLevel.Error,
                SimulationLogCategory.SensorError,
                nameof(SensorBase),
                "sensor.faulted",
                "Sensor " + Id + " entered a faulted state with code " + errorCode + ".");
        }

        internal SimulationContext Context { get { return _context; } }
        internal IRandomStream RandomStream { get; }

        protected virtual void OnDisabled()
        {
        }

        protected virtual void OnFaulted()
        {
        }

        protected virtual void OnDispose()
        {
        }

        protected void EnsureNotDisposed()
        {
            if (Status == SensorStatus.Disposed)
            {
                throw new ObjectDisposedException(GetType().Name);
            }
        }

        protected void ActivateInitially(bool enabled)
        {
            SetEnabled(enabled);
        }

        private void Transition(SensorStatus next)
        {
            SensorStatus previous = Status;
            if (!IsAllowedTransition(previous, next))
            {
                throw new InvalidOperationException("The requested sensor lifecycle transition is invalid.");
            }

            Status = next;
            _context.EventBus.Publish(new SensorStatusChangedEvent(
                _context.EventIdGenerator.NextId(),
                _context.Clock.TickIndex,
                _context.Clock.SimulationTimeSeconds,
                Id,
                previous,
                next));
        }

        private static bool IsAllowedTransition(SensorStatus current, SensorStatus next)
        {
            return current == SensorStatus.Created && next == SensorStatus.Ready
                || current == SensorStatus.Created && next == SensorStatus.Disposed
                || current == SensorStatus.Ready && (next == SensorStatus.Active || next == SensorStatus.Disabled || next == SensorStatus.Disposed)
                || current == SensorStatus.Active && (next == SensorStatus.Disabled || next == SensorStatus.Faulted || next == SensorStatus.Disposed)
                || current == SensorStatus.Disabled && (next == SensorStatus.Active || next == SensorStatus.Disposed)
                || current == SensorStatus.Faulted && next == SensorStatus.Disposed;
        }

        private void SetLatestObservations(ISensorObservation[] observations)
        {
            _latestObservations = new ReadOnlyCollection<ISensorObservation>(observations);
        }

        internal sealed class PendingObservation
        {
            public ObservationId Id;
            public long DueTickIndex;
            public double ObservedAtSeconds;
            public GeoSim.Geography.GeoCoordinate EstimatedPosition;
            public double MeasuredRangeMeters;
            public double MeasuredBearingDegrees;
            public double MeasuredElevationDegrees;
            public ObservationQuality Quality;
            public double Confidence;
            public ObservationContactCategory ContactCategory;
        }
    }
}

using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Sensors;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Describes validated SensorId, reporting Facility, and configured error bounds.</summary>
    public sealed class SensorTrackingBinding
    {
        public SensorTrackingBinding(
            SensorId sensorId,
            EntityId facilityId,
            double rangeErrorMaximumMeters,
            double azimuthErrorMaximumDegrees,
            double elevationErrorMaximumDegrees)
        {
            if (!sensorId.IsValid)
            {
                throw new ArgumentException("A valid Sensor identifier is required.", nameof(sensorId));
            }

            if (!facilityId.IsValid)
            {
                throw new ArgumentException("A valid reporting Facility identifier is required.", nameof(facilityId));
            }

            EnsureFiniteNonNegative(rangeErrorMaximumMeters, nameof(rangeErrorMaximumMeters));
            EnsureFiniteNonNegative(azimuthErrorMaximumDegrees, nameof(azimuthErrorMaximumDegrees));
            EnsureFiniteNonNegative(elevationErrorMaximumDegrees, nameof(elevationErrorMaximumDegrees));
            SensorId = sensorId;
            FacilityId = facilityId;
            RangeErrorMaximumMeters = rangeErrorMaximumMeters;
            AzimuthErrorMaximumDegrees = azimuthErrorMaximumDegrees;
            ElevationErrorMaximumDegrees = elevationErrorMaximumDegrees;
        }

        /// <summary>Gets the configured virtual Sensor identifier.</summary>
        public SensorId SensorId { get; }
        /// <summary>Gets the reporting Facility identifier bound to this Sensor.</summary>
        public EntityId FacilityId { get; }
        /// <summary>Gets the configured absolute range error bound in meters.</summary>
        public double RangeErrorMaximumMeters { get; }
        /// <summary>Gets the configured absolute azimuth error bound in degrees.</summary>
        public double AzimuthErrorMaximumDegrees { get; }
        /// <summary>Gets the configured absolute elevation error bound in degrees.</summary>
        public double ElevationErrorMaximumDegrees { get; }

        private static void EnsureFiniteNonNegative(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }

    /// <summary>Routes immutable sensor events into bounded local tracking inboxes.</summary>
    public sealed class ObservationRouter : IDisposable
    {
        private readonly SimulationClock _clock;
        private readonly TrackingConfig _trackingConfig;
        private readonly Dictionary<SensorId, Route> _routes = new Dictionary<SensorId, Route>();
        private readonly SubscriptionToken _subscription;
        private bool _disposed;

        /// <summary>Subscribes to immutable sensor events and routes using configured bindings.</summary>
        public ObservationRouter(
            SimulationEventBus eventBus,
            SimulationClock clock,
            TrackingConfig trackingConfig,
            IEnumerable<SensorTrackingBinding> bindings,
            IReadOnlyDictionary<EntityId, TrackManager> managers)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }

            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _trackingConfig = CopyConfig(trackingConfig);
            if (bindings == null)
            {
                throw new ArgumentNullException(nameof(bindings));
            }

            if (managers == null)
            {
                throw new ArgumentNullException(nameof(managers));
            }

            foreach (SensorTrackingBinding binding in bindings)
            {
                if (binding == null)
                {
                    throw new ArgumentException("Sensor tracking bindings cannot contain null entries.", nameof(bindings));
                }

                TrackManager manager;
                if (!managers.TryGetValue(binding.FacilityId, out manager))
                {
                    throw new ArgumentException("Every Sensor binding must resolve to a local TrackManager.", nameof(bindings));
                }

                if (_routes.ContainsKey(binding.SensorId))
                {
                    throw new ArgumentException("Sensor tracking bindings must have unique Sensor identifiers.", nameof(bindings));
                }

                _routes.Add(binding.SensorId, new Route(binding, manager));
            }

            _subscription = eventBus.Subscribe<ObservationProducedEvent>(OnObservationProduced);
        }

        /// <summary>Gets the count of configured Sensor routing bindings.</summary>
        public int BindingCount { get { EnsureActive(); return _routes.Count; } }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _subscription.Dispose();
            _routes.Clear();
            _disposed = true;
        }

        private void OnObservationProduced(ObservationProducedEvent eventData)
        {
            EnsureActive();
            Route route;
            if (eventData == null || !_routes.TryGetValue(eventData.Observation.SensorId, out route))
            {
                return;
            }

            var envelope = new ObservationEnvelope(
                eventData.Observation,
                route.Binding.FacilityId,
                route.Binding.RangeErrorMaximumMeters,
                route.Binding.AzimuthErrorMaximumDegrees,
                route.Binding.ElevationErrorMaximumDegrees,
                eventData.TickIndex,
                _clock.TickIndex,
                _clock.SimulationTimeSeconds);
            route.Manager.Enqueue(envelope);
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

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ObservationRouter));
            }
        }

        private sealed class Route
        {
            public Route(SensorTrackingBinding binding, TrackManager manager)
            {
                Binding = binding;
                Manager = manager;
            }

            public SensorTrackingBinding Binding { get; }
            public TrackManager Manager { get; }
        }
    }
}

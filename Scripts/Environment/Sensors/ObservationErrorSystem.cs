using System;
using GeoSim.Core;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Applies configured per-sensor errors and publishes observations at due ticks.</summary>
    public sealed class ObservationErrorSystem : ISimulationTickSystem
    {
        private readonly RadarScanQuerySystem _querySystem;
        private readonly ObservationErrorModel _errorModel;

        /// <summary>Initializes the ordered observation processing system.</summary>
        public ObservationErrorSystem(
            RadarScanQuerySystem querySystem,
            ObservationErrorModel errorModel)
        {
            _querySystem = querySystem ?? throw new ArgumentNullException(nameof(querySystem));
            _errorModel = errorModel ?? throw new ArgumentNullException(nameof(errorModel));
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.ObservationError; } }
        /// <inheritdoc />
        public int ExecutionOrder { get { return 0; } }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            foreach (RadarSensor sensor in _querySystem.Sensors)
            {
                if (sensor.Status == SensorStatus.Disposed)
                {
                    continue;
                }

                sensor.BeginPublication();
                if (sensor.Status == SensorStatus.Active)
                {
                    foreach (RadarQueryCandidate candidate in sensor.DrainCandidates())
                    {
                        ProcessCandidate(sensor, candidate, context);
                        if (sensor.Status != SensorStatus.Active)
                        {
                            break;
                        }
                    }
                }

                sensor.PublishDue(context);
            }
        }

        private void ProcessCandidate(
            RadarSensor sensor,
            RadarQueryCandidate candidate,
            SimulationTickContext context)
        {
            ObservationErrorResult result = _errorModel.Apply(
                candidate.RawReturn,
                candidate.SensorPose,
                candidate.BearingDegrees,
                candidate.ElevationDegrees,
                sensor.Settings,
                sensor.RandomStream);
            if (result.Status == ObservationErrorStatus.DetectionFailed)
            {
                return;
            }

            if (result.Status != ObservationErrorStatus.Created)
            {
                sensor.Context.Logger.Log(
                    SimulationLogLevel.Warning,
                    SimulationLogCategory.SensorError,
                    nameof(ObservationErrorSystem),
                    "sensor.observation.suppressed",
                    "Sensor " + sensor.Id + " suppressed a measurement with code " + result.Status + ".");
                return;
            }

            long dueTickIndex;
            try
            {
                dueTickIndex = checked(candidate.RawReturn.TickIndex + sensor.Settings.ProcessingDelayTicks);
            }
            catch (OverflowException)
            {
                sensor.Fault("sensor.tick.overflow");
                return;
            }

            sensor.Enqueue(new SensorBase.PendingObservation
            {
                Id = new ObservationId(
                    candidate.RawReturn.SensorId,
                    candidate.RawReturn.TickIndex,
                    candidate.RawReturn.RayIndex),
                DueTickIndex = dueTickIndex,
                ObservedAtSeconds = candidate.ObservedAtSeconds,
                EstimatedPosition = result.EstimatedPosition,
                MeasuredRangeMeters = result.MeasuredRangeMeters,
                MeasuredBearingDegrees = result.MeasuredBearingDegrees,
                MeasuredElevationDegrees = result.MeasuredElevationDegrees,
                Quality = result.Quality,
                Confidence = result.Confidence,
                ContactCategory = candidate.RawReturn.ContactCategory
            }, context.TickIndex);
        }
    }
}

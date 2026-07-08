using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Combines deterministic scan scheduling with the scalar Physics query boundary.</summary>
    public sealed class RadarSensor : SensorBase
    {
        private readonly RadarSensorSettings _settings;
        private readonly RadarScanController _scanController;
        private readonly SensorPoseProvider _poseProvider;
        private readonly IPhysicsQueryPort _physicsQuery;
        private readonly List<RadarQueryCandidate> _candidates = new List<RadarQueryCandidate>();
        private long _lastCollectedTick = -1;

        /// <summary>Initializes one configured virtual radar sensor.</summary>
        public RadarSensor(
            RadarSensorInstanceConfig instance,
            RadarSensorSettings settings,
            SensorPoseProvider poseProvider,
            IPhysicsQueryPort physicsQuery,
            IRandomStream randomStream,
            SimulationContext context)
            : base(
                ValidateAndGetId(instance),
                ValidateAndGetQueueLimit(settings, poseProvider, physicsQuery),
                randomStream,
                context)
        {
            _settings = CopySettings(settings);
            _scanController = new RadarScanController(_settings);
            _poseProvider = poseProvider;
            _physicsQuery = physicsQuery;
            ActivateInitially(instance.Enabled);
        }

        /// <inheritdoc />
        public override void CollectQueryResults(SimulationTickContext context)
        {
            EnsureNotDisposed();
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (Status != SensorStatus.Active)
            {
                return;
            }

            if (_lastCollectedTick == context.TickIndex)
            {
                throw new InvalidOperationException("A sensor may collect queries only once per tick.");
            }

            _lastCollectedTick = context.TickIndex;
            _candidates.Clear();
            if (context.TickIndex % _settings.ScanPeriodTicks != 0)
            {
                return;
            }

            SensorPose pose;
            try
            {
                pose = _poseProvider.Capture();
            }
            catch (ArgumentException)
            {
                Fault("sensor.pose.invalid");
                return;
            }

            int contactCount = 0;
            int noContactCount = 0;
            int occludedCount = 0;
            int unclassifiedCount = 0;
            IReadOnlyList<SensorRayQuery> queries = _scanController.CreateQueries(Id, pose, context.TickIndex);
            foreach (SensorRayQuery query in queries)
            {
                SensorQueryResult result = _physicsQuery.Query(query);
                if (result == null)
                {
                    throw new InvalidOperationException("The Physics query port returned no result.");
                }

                switch (result.Status)
                {
                    case SensorQueryStatus.Contact:
                        ValidateRawReturn(result.RawReturn, context.TickIndex, query.RayIndex);
                        _candidates.Add(new RadarQueryCandidate(
                            result.RawReturn,
                            pose,
                            query.BearingDegrees,
                            query.ElevationDegrees,
                            context.SimulationTimeSeconds));
                        contactCount++;
                        break;
                    case SensorQueryStatus.NoContact:
                        noContactCount++;
                        break;
                    case SensorQueryStatus.OccludedByTerrain:
                        occludedCount++;
                        break;
                    case SensorQueryStatus.UnclassifiedContact:
                        unclassifiedCount++;
                        break;
                    case SensorQueryStatus.InvalidPose:
                        Fault("sensor.pose.invalid");
                        return;
                    case SensorQueryStatus.Faulted:
                        Fault(string.IsNullOrWhiteSpace(result.ErrorCode) ? "physics.query.failed" : result.ErrorCode);
                        return;
                    default:
                        throw new InvalidOperationException("The Physics query port returned an unsupported status.");
                }
            }

            Context.Logger.Log(
                SimulationLogLevel.Debug,
                SimulationLogCategory.SensorError,
                nameof(RadarSensor),
                "sensor.scan.completed",
                "Sensor " + Id
                    + " completed a scan; contacts=" + contactCount
                    + ", noContact=" + noContactCount
                    + ", occluded=" + occludedCount
                    + ", unclassified=" + unclassifiedCount + ".");
        }

        internal RadarSensorSettings Settings { get { return _settings; } }

        internal IReadOnlyList<RadarQueryCandidate> DrainCandidates()
        {
            var candidates = _candidates.ToArray();
            _candidates.Clear();
            return candidates;
        }

        protected override void OnFaulted()
        {
            _candidates.Clear();
        }

        protected override void OnDisabled()
        {
            _candidates.Clear();
        }

        protected override void OnDispose()
        {
            _candidates.Clear();
            IDisposable disposable = _physicsQuery as IDisposable;
            if (disposable != null)
            {
                disposable.Dispose();
            }
        }

        private void ValidateRawReturn(RawSensorReturn rawReturn, long tickIndex, int rayIndex)
        {
            if (rawReturn == null
                || rawReturn.SensorId != Id
                || rawReturn.TickIndex != tickIndex
                || rawReturn.RayIndex != rayIndex
                || rawReturn.MeasuredRangeMeters > _settings.MaxRangeMeters)
            {
                throw new InvalidOperationException("The Physics query port violated the scalar return contract.");
            }
        }

        private static int ValidateAndGetQueueLimit(
            RadarSensorSettings settings,
            SensorPoseProvider poseProvider,
            IPhysicsQueryPort physicsQuery)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (poseProvider == null)
            {
                throw new ArgumentNullException(nameof(poseProvider));
            }

            if (physicsQuery == null)
            {
                throw new ArgumentNullException(nameof(physicsQuery));
            }

            bool valid = settings.ScanPeriodTicks >= 1
                && settings.ScanPeriodTicks <= 36000
                && settings.RaysPerScan >= 1
                && settings.RaysPerScan <= 256
                && IsInRange(settings.MaxRangeMeters, 1.0, 2000000.0)
                && IsInRange(settings.AzimuthHalfSpanDegrees, 0.0, 180.0)
                && IsInRange(settings.ElevationMinDegrees, -90.0, 90.0)
                && IsInRange(settings.ElevationMaxDegrees, -90.0, 90.0)
                && settings.ElevationMinDegrees <= settings.ElevationMaxDegrees
                && settings.QueryTriggerInteraction == SensorQueryTriggerInteraction.Ignore
                && IsInRange(settings.RangeErrorMaxMeters, 0.0, 50000.0)
                && IsInRange(settings.BearingErrorMaxDegrees, 0.0, 30.0)
                && IsInRange(settings.ElevationErrorMaxDegrees, 0.0, 30.0)
                && IsInRange(settings.DetectionFailureProbability, 0.0, 1.0)
                && settings.ProcessingDelayTicks >= 0
                && settings.ProcessingDelayTicks <= 36000
                && IsInRange(settings.ConfidenceBase, 0.0, 1.0)
                && IsFinite(settings.RangeQualityScaleMeters)
                && settings.RangeQualityScaleMeters > 0.0
                && settings.MaxPendingObservations >= 1
                && settings.MaxPendingObservations <= 65536;
            if (!valid)
            {
                throw new ArgumentException("The radar settings are invalid.", nameof(settings));
            }

            return settings.MaxPendingObservations;
        }

        private static RadarSensorSettings CopySettings(RadarSensorSettings settings)
        {
            return new RadarSensorSettings
            {
                ScanPeriodTicks = settings.ScanPeriodTicks,
                RaysPerScan = settings.RaysPerScan,
                MaxRangeMeters = settings.MaxRangeMeters,
                AzimuthHalfSpanDegrees = settings.AzimuthHalfSpanDegrees,
                ElevationMinDegrees = settings.ElevationMinDegrees,
                ElevationMaxDegrees = settings.ElevationMaxDegrees,
                QueryTriggerInteraction = settings.QueryTriggerInteraction,
                RangeErrorMaxMeters = settings.RangeErrorMaxMeters,
                BearingErrorMaxDegrees = settings.BearingErrorMaxDegrees,
                ElevationErrorMaxDegrees = settings.ElevationErrorMaxDegrees,
                DetectionFailureProbability = settings.DetectionFailureProbability,
                ProcessingDelayTicks = settings.ProcessingDelayTicks,
                ConfidenceBase = settings.ConfidenceBase,
                RangeQualityScaleMeters = settings.RangeQualityScaleMeters,
                MaxPendingObservations = settings.MaxPendingObservations
            };
        }

        private static SensorId ValidateAndGetId(RadarSensorInstanceConfig instance)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            if (!SensorId.IsValidValue(instance.SensorId))
            {
                throw new ArgumentException("The configured sensor identifier is invalid.", nameof(instance));
            }

            if (!SensorId.IsValidValue(instance.FacilityInstanceKey))
            {
                throw new ArgumentException("The Facility instance key is invalid.", nameof(instance));
            }

            return new SensorId(instance.SensorId);
        }

        private static bool IsInRange(double value, double minimum, double maximum)
        {
            return IsFinite(value) && value >= minimum && value <= maximum;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}

using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Generates the deterministic diagonal ray sequence for fixed-tick scan pulses.</summary>
    public sealed class RadarScanController
    {
        private readonly int _raysPerScan;
        private readonly double _azimuthHalfSpanDegrees;
        private readonly double _elevationMinDegrees;
        private readonly double _elevationMaxDegrees;
        private readonly double _maxRangeMeters;

        /// <summary>Initializes the scan controller from validated shared radar settings.</summary>
        public RadarScanController(RadarSensorSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (settings.RaysPerScan < 1
                || settings.RaysPerScan > 256
                || !IsInRange(settings.AzimuthHalfSpanDegrees, 0.0, 180.0)
                || !IsInRange(settings.ElevationMinDegrees, -90.0, 90.0)
                || !IsInRange(settings.ElevationMaxDegrees, -90.0, 90.0)
                || settings.ElevationMinDegrees > settings.ElevationMaxDegrees
                || !IsInRange(settings.MaxRangeMeters, 1.0, 2000000.0))
            {
                throw new ArgumentException("The radar scan settings are invalid.", nameof(settings));
            }

            _raysPerScan = settings.RaysPerScan;
            _azimuthHalfSpanDegrees = settings.AzimuthHalfSpanDegrees;
            _elevationMinDegrees = settings.ElevationMinDegrees;
            _elevationMaxDegrees = settings.ElevationMaxDegrees;
            _maxRangeMeters = settings.MaxRangeMeters;
        }

        /// <summary>Creates one ordered ray batch from an immutable sensor pose.</summary>
        /// <param name="sensorId">Source sensor identifier.</param>
        /// <param name="pose">Own sensor pose snapshot.</param>
        /// <param name="tickIndex">Current simulation tick.</param>
        /// <returns>Ray requests in ascending ray index order.</returns>
        public IReadOnlyList<SensorRayQuery> CreateQueries(SensorId sensorId, SensorPose pose, long tickIndex)
        {
            if (!sensorId.IsValid)
            {
                throw new ArgumentException("A valid sensor identifier is required.", nameof(sensorId));
            }

            if (pose == null)
            {
                throw new ArgumentNullException(nameof(pose));
            }

            if (tickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickIndex));
            }

            var queries = new List<SensorRayQuery>(_raysPerScan);
            for (int rayIndex = 0; rayIndex < _raysPerScan; rayIndex++)
            {
                double fraction = _raysPerScan == 1
                    ? 0.5
                    : (double)rayIndex / (_raysPerScan - 1);
                double bearing = GeoMath.NormalizeBearingDegrees(
                    pose.HeadingDegrees
                    - _azimuthHalfSpanDegrees
                    + (2.0 * _azimuthHalfSpanDegrees * fraction));
                double elevation = _elevationMinDegrees
                    + ((_elevationMaxDegrees - _elevationMinDegrees) * fraction);
                queries.Add(new SensorRayQuery(
                    sensorId,
                    tickIndex,
                    rayIndex,
                    pose.Position,
                    SensorRayDirectionBuilder.Create(bearing, elevation),
                    bearing,
                    elevation,
                    _maxRangeMeters));
            }

            return queries.AsReadOnly();
        }

        private static bool IsInRange(double value, double minimum, double maximum)
        {
            return !double.IsNaN(value)
                && !double.IsInfinity(value)
                && value >= minimum
                && value <= maximum;
        }
    }
}

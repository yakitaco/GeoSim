using System;
using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Describes one scalar virtual ray request without Unity object references.</summary>
    public sealed class SensorRayQuery
    {
        /// <summary>Initializes one ray request.</summary>
        public SensorRayQuery(
            SensorId sensorId,
            long tickIndex,
            int rayIndex,
            GeoCoordinate origin,
            SensorVector3 directionEnu,
            double bearingDegrees,
            double elevationDegrees,
            double maxRangeMeters)
        {
            if (!sensorId.IsValid)
            {
                throw new ArgumentException("A valid sensor identifier is required.", nameof(sensorId));
            }

            if (tickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickIndex));
            }

            if (rayIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rayIndex));
            }

            EnsureFinite(bearingDegrees, nameof(bearingDegrees));
            EnsureFinite(elevationDegrees, nameof(elevationDegrees));
            EnsureFinite(maxRangeMeters, nameof(maxRangeMeters));
            double magnitude = Math.Sqrt(
                (directionEnu.X * directionEnu.X)
                + (directionEnu.Y * directionEnu.Y)
                + (directionEnu.Z * directionEnu.Z));
            if (Math.Abs(magnitude - 1.0) > 1e-9)
            {
                throw new ArgumentException("The ray direction must be normalized.", nameof(directionEnu));
            }

            if (bearingDegrees < 0.0
                || bearingDegrees >= 360.0
                || elevationDegrees < -90.0
                || elevationDegrees > 90.0
                || maxRangeMeters <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRangeMeters));
            }

            SensorId = sensorId;
            TickIndex = tickIndex;
            RayIndex = rayIndex;
            Origin = origin ?? throw new ArgumentNullException(nameof(origin));
            DirectionEnu = directionEnu;
            BearingDegrees = bearingDegrees;
            ElevationDegrees = elevationDegrees;
            MaxRangeMeters = maxRangeMeters;
        }

        /// <summary>Gets the source sensor.</summary>
        public SensorId SensorId { get; }
        /// <summary>Gets the simulation tick of the request.</summary>
        public long TickIndex { get; }
        /// <summary>Gets the deterministic ray index.</summary>
        public int RayIndex { get; }
        /// <summary>Gets the sensor's geographic origin.</summary>
        public GeoCoordinate Origin { get; }
        /// <summary>Gets the normalized X-East, Y-Up, Z-North direction.</summary>
        public SensorVector3 DirectionEnu { get; }
        /// <summary>Gets the geodetic bearing in degrees.</summary>
        public double BearingDegrees { get; }
        /// <summary>Gets the elevation in degrees.</summary>
        public double ElevationDegrees { get; }
        /// <summary>Gets the maximum query range in meters.</summary>
        public double MaxRangeMeters { get; }

        private static void EnsureFinite(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName, "The value must be finite.");
            }
        }
    }
}

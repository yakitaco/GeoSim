using System;
using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Builds normalized ENU ray directions from geodetic bearings and elevations.</summary>
    public static class SensorRayDirectionBuilder
    {
        /// <summary>Creates a normalized X-East, Y-Up, Z-North direction.</summary>
        /// <param name="bearingDegrees">Bearing clockwise from geodetic north.</param>
        /// <param name="elevationDegrees">Elevation above the local horizontal.</param>
        /// <returns>A normalized ENU direction vector.</returns>
        public static SensorVector3 Create(double bearingDegrees, double elevationDegrees)
        {
            if (double.IsNaN(bearingDegrees) || double.IsInfinity(bearingDegrees))
            {
                throw new ArgumentOutOfRangeException(nameof(bearingDegrees));
            }

            if (double.IsNaN(elevationDegrees)
                || double.IsInfinity(elevationDegrees)
                || elevationDegrees < -90.0
                || elevationDegrees > 90.0)
            {
                throw new ArgumentOutOfRangeException(nameof(elevationDegrees));
            }

            double bearingRadians = GeoMath.DegreesToRadians(GeoMath.NormalizeBearingDegrees(bearingDegrees));
            double elevationRadians = GeoMath.DegreesToRadians(elevationDegrees);
            double horizontalScale = Math.Cos(elevationRadians);
            double east = horizontalScale * Math.Sin(bearingRadians);
            double up = Math.Sin(elevationRadians);
            double north = horizontalScale * Math.Cos(bearingRadians);
            double magnitude = Math.Sqrt((east * east) + (up * up) + (north * north));

            return new SensorVector3(east / magnitude, up / magnitude, north / magnitude);
        }
    }
}

using System;

namespace GeoSim.Geography
{
    /// <summary>
    /// Converts distances between meters and Unity world units.
    /// </summary>
    public static class GeoUnitConverter
    {
        /// <summary>
        /// Converts meters to Unity units using the configured scale.
        /// </summary>
        /// <param name="meters">Distance in meters.</param>
        /// <param name="metersPerUnityUnit">Meters represented by one Unity unit.</param>
        /// <returns>Distance in Unity units.</returns>
        public static double MetersToUnityUnits(double meters, double metersPerUnityUnit)
        {
            Validate(meters, metersPerUnityUnit);
            double value = meters / metersPerUnityUnit;
            GeoMath.EnsureFinite(value, nameof(meters));
            return value;
        }

        /// <summary>
        /// Converts Unity units to meters using the configured scale.
        /// </summary>
        /// <param name="unityUnits">Distance in Unity units.</param>
        /// <param name="metersPerUnityUnit">Meters represented by one Unity unit.</param>
        /// <returns>Distance in meters.</returns>
        public static double UnityUnitsToMeters(double unityUnits, double metersPerUnityUnit)
        {
            Validate(unityUnits, metersPerUnityUnit);
            double value = unityUnits * metersPerUnityUnit;
            GeoMath.EnsureFinite(value, nameof(unityUnits));
            return value;
        }

        private static void Validate(double value, double metersPerUnityUnit)
        {
            GeoMath.EnsureFinite(value, nameof(value));
            GeoMath.EnsureFinite(metersPerUnityUnit, nameof(metersPerUnityUnit));
            if (metersPerUnityUnit <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(metersPerUnityUnit), "Scale must be positive.");
            }
        }
    }
}

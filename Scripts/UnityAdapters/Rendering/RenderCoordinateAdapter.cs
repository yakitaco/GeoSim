using System;
using GeoSim.Geography;
using UnityEngine;

namespace GeoSim.UnityAdapters.Rendering
{
    /// <summary>
    /// Projects geographic positions to Unity display coordinates without reverse writeback.
    /// </summary>
    public sealed class RenderCoordinateAdapter
    {
        private readonly GeoReference _geoReference;
        private readonly double _metersPerUnityUnit;

        /// <summary>Initializes a one-way geographic-to-Unity coordinate adapter.</summary>
        /// <param name="geoReference">Fixed geographic reference.</param>
        /// <param name="metersPerUnityUnit">Meters represented by one Unity unit.</param>
        /// <exception cref="ArgumentNullException">The reference is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The scale is non-finite or not positive.</exception>
        public RenderCoordinateAdapter(GeoReference geoReference, double metersPerUnityUnit)
        {
            _geoReference = geoReference ?? throw new ArgumentNullException(nameof(geoReference));
            if (double.IsNaN(metersPerUnityUnit) || double.IsInfinity(metersPerUnityUnit) || metersPerUnityUnit <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(metersPerUnityUnit), "Scale must be finite and positive.");
            }

            _metersPerUnityUnit = metersPerUnityUnit;
        }

        /// <summary>Attempts to project a geographic coordinate into Unity X-East, Y-Up, Z-North axes.</summary>
        /// <param name="coordinate">WGS84 coordinate to project.</param>
        /// <param name="unityPosition">Projected Unity position, or default when conversion fails.</param>
        /// <returns>True when the projected components are finite and representable as floats.</returns>
        public bool TryToUnityPosition(GeoCoordinate coordinate, out Vector3 unityPosition)
        {
            if (coordinate == null)
            {
                throw new ArgumentNullException(nameof(coordinate));
            }

            EnuCoordinate enu = _geoReference.ToEnu(coordinate);
            double east = enu.EastMeters / _metersPerUnityUnit;
            double up = enu.UpMeters / _metersPerUnityUnit;
            double north = enu.NorthMeters / _metersPerUnityUnit;

            if (!IsRepresentable(east) || !IsRepresentable(up) || !IsRepresentable(north))
            {
                unityPosition = default(Vector3);
                return false;
            }

            unityPosition = new Vector3((float)east, (float)up, (float)north);
            return IsFinite(unityPosition.x) && IsFinite(unityPosition.y) && IsFinite(unityPosition.z);
        }

        private static bool IsRepresentable(double value)
        {
            return !double.IsNaN(value)
                && !double.IsInfinity(value)
                && value <= float.MaxValue
                && value >= -float.MaxValue;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}

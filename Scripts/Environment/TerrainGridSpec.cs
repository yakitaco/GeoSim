using System;
using GeoSim.Geography;

namespace GeoSim.Environment
{
    /// <summary>Defines an immutable regular terrain grid in local east/north meters.</summary>
    public sealed class TerrainGridSpec
    {
        private readonly GeodesicCalculator _geodesicCalculator;

        /// <summary>Creates a grid from validated dimensions and a geographic center.</summary>
        /// <param name="center">WGS84 center coordinate.</param>
        /// <param name="widthMeters">East-west extent in meters.</param>
        /// <param name="depthMeters">North-south extent in meters.</param>
        /// <param name="samplesEast">Number of east-west samples.</param>
        /// <param name="samplesNorth">Number of north-south samples.</param>
        /// <param name="geodesicCalculator">Approved WGS84 geodesic calculator.</param>
        public TerrainGridSpec(
            GeoCoordinate center,
            double widthMeters,
            double depthMeters,
            int samplesEast,
            int samplesNorth,
            GeodesicCalculator geodesicCalculator)
        {
            Center = center ?? throw new ArgumentNullException(nameof(center));
            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
            EnsureFinitePositive(widthMeters, nameof(widthMeters));
            EnsureFinitePositive(depthMeters, nameof(depthMeters));
            if (widthMeters < 1000.0 || widthMeters > 64000.0)
            {
                throw new ArgumentOutOfRangeException(nameof(widthMeters));
            }

            if (depthMeters < 1000.0 || depthMeters > 64000.0)
            {
                throw new ArgumentOutOfRangeException(nameof(depthMeters));
            }

            ValidateSampleCount(samplesEast, nameof(samplesEast));
            ValidateSampleCount(samplesNorth, nameof(samplesNorth));
            WidthMeters = widthMeters;
            DepthMeters = depthMeters;
            SamplesEast = samplesEast;
            SamplesNorth = samplesNorth;
            EastSpacingMeters = widthMeters / (samplesEast - 1);
            NorthSpacingMeters = depthMeters / (samplesNorth - 1);
        }

        /// <summary>Gets the WGS84 center coordinate.</summary>
        public GeoCoordinate Center { get; }
        /// <summary>Gets the east-west extent in meters.</summary>
        public double WidthMeters { get; }
        /// <summary>Gets the north-south extent in meters.</summary>
        public double DepthMeters { get; }
        /// <summary>Gets the number of east-west samples.</summary>
        public int SamplesEast { get; }
        /// <summary>Gets the number of north-south samples.</summary>
        public int SamplesNorth { get; }
        /// <summary>Gets east-west sample spacing in meters.</summary>
        public double EastSpacingMeters { get; }
        /// <summary>Gets north-south sample spacing in meters.</summary>
        public double NorthSpacingMeters { get; }

        /// <summary>Gets a grid sample coordinate with the supplied ellipsoidal height.</summary>
        /// <param name="eastIndex">East sample index.</param>
        /// <param name="northIndex">North sample index.</param>
        /// <param name="ellipsoidalHeightMeters">WGS84 ellipsoidal height in meters.</param>
        /// <returns>The geographic coordinate at the sample.</returns>
        public GeoCoordinate GetCoordinate(int eastIndex, int northIndex, double ellipsoidalHeightMeters)
        {
            if (eastIndex < 0 || eastIndex >= SamplesEast)
            {
                throw new ArgumentOutOfRangeException(nameof(eastIndex));
            }

            if (northIndex < 0 || northIndex >= SamplesNorth)
            {
                throw new ArgumentOutOfRangeException(nameof(northIndex));
            }

            EnsureFinite(ellipsoidalHeightMeters, nameof(ellipsoidalHeightMeters));
            double east = -WidthMeters * 0.5 + eastIndex * EastSpacingMeters;
            double north = -DepthMeters * 0.5 + northIndex * NorthSpacingMeters;
            return GetCoordinateAtOffset(east, north, ellipsoidalHeightMeters);
        }

        /// <summary>Converts a local east/north offset into a WGS84 coordinate.</summary>
        /// <param name="eastMeters">East offset from the grid center in meters.</param>
        /// <param name="northMeters">North offset from the grid center in meters.</param>
        /// <param name="ellipsoidalHeightMeters">WGS84 ellipsoidal height in meters.</param>
        /// <returns>The geographic coordinate at the supplied offset.</returns>
        public GeoCoordinate GetCoordinateAtOffset(double eastMeters, double northMeters, double ellipsoidalHeightMeters)
        {
            EnsureFinite(eastMeters, nameof(eastMeters));
            EnsureFinite(northMeters, nameof(northMeters));
            EnsureFinite(ellipsoidalHeightMeters, nameof(ellipsoidalHeightMeters));
            double distance = Math.Sqrt(eastMeters * eastMeters + northMeters * northMeters);
            if (distance == 0.0)
            {
                return new GeoCoordinate(Center.LatitudeDegrees, Center.LongitudeDegrees, ellipsoidalHeightMeters);
            }

            double azimuth = GeoMath.RadiansToDegrees(Math.Atan2(eastMeters, northMeters));
            double terminalAzimuth;
            return _geodesicCalculator.CalculateDestination(
                Center,
                azimuth,
                distance,
                ellipsoidalHeightMeters,
                out terminalAzimuth);
        }

        internal bool TryGetGridPosition(GeoCoordinate coordinate, out double eastMeters, out double northMeters)
        {
            GeodesicInverseResult inverse = _geodesicCalculator.CalculateInverse(Center, coordinate);
            if (inverse.Status == GeodesicCalculationStatus.CoincidentPoints)
            {
                eastMeters = 0.0;
                northMeters = 0.0;
                return true;
            }

            if (!inverse.HasDefinedAzimuth || inverse.Status != GeodesicCalculationStatus.Success)
            {
                eastMeters = 0.0;
                northMeters = 0.0;
                return false;
            }

            double azimuth = GeoMath.DegreesToRadians(inverse.InitialAzimuthDegrees);
            eastMeters = inverse.DistanceMeters * Math.Sin(azimuth);
            northMeters = inverse.DistanceMeters * Math.Cos(azimuth);
            return IsFinite(eastMeters) && IsFinite(northMeters);
        }

        private static void ValidateSampleCount(int value, string parameterName)
        {
            if (value < 17 || value > 257)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }

            int intervals = value - 1;
            if ((intervals & (intervals - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void EnsureFinitePositive(double value, string parameterName)
        {
            EnsureFinite(value, parameterName);
            if (value <= 0.0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void EnsureFinite(double value, string parameterName)
        {
            if (!IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static bool IsFinite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
    }
}

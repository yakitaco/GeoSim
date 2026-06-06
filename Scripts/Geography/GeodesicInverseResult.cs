namespace GeoSim.Geography
{
    /// <summary>
    /// Contains the horizontal distance and endpoint azimuths of an inverse geodesic.
    /// </summary>
    public sealed class GeodesicInverseResult
    {
        internal GeodesicInverseResult(
            double distanceMeters,
            double initialAzimuthDegrees,
            double terminalAzimuthDegrees,
            bool hasDefinedAzimuth,
            GeodesicCalculationStatus status)
        {
            DistanceMeters = distanceMeters;
            InitialAzimuthDegrees = initialAzimuthDegrees;
            TerminalAzimuthDegrees = terminalAzimuthDegrees;
            HasDefinedAzimuth = hasDefinedAzimuth;
            Status = status;
        }

        /// <summary>Gets the horizontal geodesic distance in meters.</summary>
        public double DistanceMeters { get; }

        /// <summary>Gets the initial forward azimuth in degrees, or NaN when undefined.</summary>
        public double InitialAzimuthDegrees { get; }

        /// <summary>Gets the terminal forward azimuth in degrees, or NaN when undefined.</summary>
        public double TerminalAzimuthDegrees { get; }

        /// <summary>Gets whether both endpoint azimuths are uniquely defined.</summary>
        public bool HasDefinedAzimuth { get; }

        /// <summary>Gets the outcome of the inverse calculation.</summary>
        public GeodesicCalculationStatus Status { get; }
    }
}

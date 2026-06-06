namespace GeoSim.Geography
{
    /// <summary>
    /// Describes the outcome of an inverse WGS84 geodesic calculation.
    /// </summary>
    public enum GeodesicCalculationStatus
    {
        /// <summary>The inverse geodesic was calculated with defined azimuths.</summary>
        Success,

        /// <summary>The coordinates describe the same point on the ellipsoid.</summary>
        CoincidentPoints,

        /// <summary>The distance is defined, but one or both azimuths are not unique.</summary>
        UndefinedAzimuth,

        /// <summary>The solver did not produce finite inverse results.</summary>
        NoConvergence
    }
}

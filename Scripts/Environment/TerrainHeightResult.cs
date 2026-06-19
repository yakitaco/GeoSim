namespace GeoSim.Environment
{
    /// <summary>Describes the outcome of a terrain height query.</summary>
    public enum TerrainHeightStatus
    {
        Success,
        OutsideTerrain,
        NotReady
    }

    /// <summary>Contains a terrain query status, ellipsoidal height, and snapshot revision.</summary>
    public readonly struct TerrainHeightResult
    {
        internal TerrainHeightResult(TerrainHeightStatus status, double height, TerrainRevision revision)
        {
            Status = status;
            EllipsoidalHeightMeters = height;
            Revision = revision;
        }

        /// <summary>Gets the query outcome.</summary>
        public TerrainHeightStatus Status { get; }
        /// <summary>Gets the ellipsoidal height in meters; valid only for Success.</summary>
        public double EllipsoidalHeightMeters { get; }
        /// <summary>Gets the revision queried, or the default value when no field is ready.</summary>
        public TerrainRevision Revision { get; }
    }
}

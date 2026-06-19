namespace GeoSim.Environment
{
    /// <summary>Describes the outcome of building the world's initial terrain.</summary>
    public enum TerrainBuildStatus
    {
        Built,
        AlreadyBuilt,
        InvalidConfiguration,
        GenerationFailed,
        WorldNotReady
    }

    /// <summary>Contains the result of an initial terrain build.</summary>
    public sealed class TerrainBuildResult
    {
        internal TerrainBuildResult(TerrainBuildStatus status, TerrainHeightField field)
        {
            Status = status;
            Field = field;
        }

        /// <summary>Gets the build outcome.</summary>
        public TerrainBuildStatus Status { get; }
        /// <summary>Gets the generated field, or null when the build did not succeed.</summary>
        public TerrainHeightField Field { get; }
        /// <summary>Gets whether the field was built by this result.</summary>
        public bool Succeeded { get { return Status == TerrainBuildStatus.Built; } }
    }
}

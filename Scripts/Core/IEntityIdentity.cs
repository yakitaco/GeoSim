namespace GeoSim.Core
{
    /// <summary>
    /// Exposes only the world-local identity required by the entity registry.
    /// </summary>
    public interface IEntityIdentity
    {
        /// <summary>Gets the immutable entity identifier.</summary>
        EntityId Id { get; }
    }
}

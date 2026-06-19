namespace GeoSim.Domain.Entities
{
    /// <summary>Describes the outcome of an entity creation attempt.</summary>
    public enum EntityCreationStatus
    {
        Success,
        InvalidDefinition,
        InvalidPosition,
        IdExhausted,
        RegistryRejected,
        WorldNotReady,
        CapacityReached
    }

    /// <summary>Contains an entity creation status and the created entity on success.</summary>
    public sealed class EntityCreationResult
    {
        internal EntityCreationResult(EntityCreationStatus status, SimEntity entity)
        {
            Status = status;
            Entity = entity;
        }

        /// <summary>Gets the creation outcome.</summary>
        public EntityCreationStatus Status { get; }
        /// <summary>Gets the created entity, or null on failure.</summary>
        public SimEntity Entity { get; }
        /// <summary>Gets whether creation succeeded.</summary>
        public bool Succeeded { get { return Status == EntityCreationStatus.Success; } }
    }
}

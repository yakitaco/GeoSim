namespace GeoSim.Domain.Entities
{
    /// <summary>Defines the legal lifecycle states of one domain entity.</summary>
    public enum EntityLifecycleState
    {
        Created,
        Registered,
        Active,
        Disabled,
        Removed
    }
}

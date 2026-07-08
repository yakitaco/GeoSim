namespace GeoSim.Domain.Sensors
{
    /// <summary>Describes the outcome of one virtual sensor query.</summary>
    public enum SensorQueryStatus
    {
        Contact,
        NoContact,
        OccludedByTerrain,
        InvalidPose,
        Disabled,
        Faulted,
        UnclassifiedContact
    }
}

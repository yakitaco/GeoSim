namespace GeoSim.Domain.Sensors
{
    /// <summary>Describes the lifecycle state of a virtual sensor.</summary>
    public enum SensorStatus
    {
        Created,
        Ready,
        Active,
        Disabled,
        Faulted,
        Disposed
    }
}

namespace GeoSim.Environment.Command
{
    /// <summary>Exposes read-only estimates, Orders, Launcher state, and results.</summary>
    public interface ICommandCenterView
    {
        /// <summary>Gets a deterministic immutable Command Center snapshot.</summary>
        CommandCenterSnapshot GetSnapshot();
    }
}

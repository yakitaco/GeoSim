namespace GeoSim.Core
{
    /// <summary>
    /// Defines a deterministic participant in one standard simulation stage.
    /// </summary>
    public interface ISimulationTickSystem
    {
        /// <summary>Gets the fixed stage in which the system executes.</summary>
        SimulationStage Stage { get; }

        /// <summary>Gets the unique ordering value within the stage.</summary>
        int ExecutionOrder { get; }

        /// <summary>Executes one fixed simulation tick.</summary>
        /// <param name="context">Immutable tick time values.</param>
        void Tick(SimulationTickContext context);
    }
}

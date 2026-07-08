namespace GeoSim.Core
{
    /// <summary>
    /// Defines the fixed tick stage order from the system specification.
    /// </summary>
    public enum SimulationStage
    {
        ClockAdvance = 0,
        ScenarioEvents = 1,
        GameMovement = 2,
        RenderSync = 3,
        PhysicsSync = 4,
        SensorQuery = 5,
        ObservationError = 6,
        TrackUpdate = 7,
        Communication = 8,
        CommandRules = 9,
        Engagement = 10,
        Diagnostics = 11
    }

    /// <summary>Describes the lifecycle state of a simulation world.</summary>
    public enum SimulationWorldState
    {
        Constructed,
        Ready,
        Running,
        Paused,
        Faulted,
        Disposed
    }

    /// <summary>Defines the severity order used for simulation log filtering.</summary>
    public enum SimulationLogLevel
    {
        Trace,
        Debug,
        Information,
        Warning,
        Error
    }

    /// <summary>Classifies configuration, initialization, core, geography, and event diagnostics.</summary>
    public enum SimulationLogCategory
    {
        ConfigurationError,
        InitializationError,
        CoreError,
        GeographyError,
        VisualizationError,
        EventError,
        SensorError
    }
}

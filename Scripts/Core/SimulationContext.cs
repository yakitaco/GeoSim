namespace GeoSim.Core
{
    /// <summary>
    /// Exposes world-owned services to tick systems without transferring ownership.
    /// </summary>
    public sealed class SimulationContext
    {
        internal SimulationContext(
            SimulationClock clock,
            SimulationEventBus eventBus,
            SimulationEventIdGenerator eventIdGenerator,
            EntityIdGenerator entityIdGenerator,
            EntityRegistry entityRegistry,
            SeededRandom random,
            SimulationLogger logger)
        {
            Clock = clock;
            EventBus = eventBus;
            EventIdGenerator = eventIdGenerator;
            EntityIdGenerator = entityIdGenerator;
            EntityRegistry = entityRegistry;
            Random = random;
            Logger = logger;
        }

        /// <summary>Gets the world clock.</summary>
        public SimulationClock Clock { get; }

        /// <summary>Gets the world event bus.</summary>
        public SimulationEventBus EventBus { get; }

        /// <summary>Gets the event identifier generator.</summary>
        public SimulationEventIdGenerator EventIdGenerator { get; }

        /// <summary>Gets the entity identifier generator.</summary>
        public EntityIdGenerator EntityIdGenerator { get; }

        /// <summary>Gets the entity identity registry.</summary>
        public EntityRegistry EntityRegistry { get; }

        /// <summary>Gets the deterministic random service.</summary>
        public SeededRandom Random { get; }

        /// <summary>Gets the structured logger.</summary>
        public SimulationLogger Logger { get; }
    }
}

using System;

namespace GeoSim.Core
{
    /// <summary>
    /// Issues non-reusable, monotonically increasing entity identifiers.
    /// </summary>
    public sealed class EntityIdGenerator
    {
        private ulong _lastIssued;

        /// <summary>Initializes a generator whose first identifier is one.</summary>
        public EntityIdGenerator()
            : this(0UL)
        {
        }

        internal EntityIdGenerator(ulong lastIssued)
        {
            _lastIssued = lastIssued;
        }

        /// <summary>Issues the next world-local entity identifier.</summary>
        /// <returns>A unique identifier greater than zero.</returns>
        /// <exception cref="OverflowException">The unsigned identifier space is exhausted.</exception>
        public EntityId NextId()
        {
            if (_lastIssued == ulong.MaxValue)
            {
                throw new OverflowException("Entity identifier space is exhausted.");
            }

            _lastIssued++;
            return new EntityId(_lastIssued);
        }
    }

    /// <summary>
    /// Issues non-reusable, monotonically increasing simulation event identifiers.
    /// </summary>
    public sealed class SimulationEventIdGenerator
    {
        private ulong _lastIssued;

        /// <summary>Initializes a generator whose first identifier is one.</summary>
        public SimulationEventIdGenerator()
            : this(0UL)
        {
        }

        internal SimulationEventIdGenerator(ulong lastIssued)
        {
            _lastIssued = lastIssued;
        }

        /// <summary>Issues the next world-local event identifier.</summary>
        /// <returns>A unique identifier greater than zero.</returns>
        /// <exception cref="OverflowException">The unsigned identifier space is exhausted.</exception>
        public SimulationEventId NextId()
        {
            if (_lastIssued == ulong.MaxValue)
            {
                throw new OverflowException("Simulation event identifier space is exhausted.");
            }

            _lastIssued++;
            return new SimulationEventId(_lastIssued);
        }
    }
}

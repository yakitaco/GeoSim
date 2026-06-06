using System;
using System.Collections.Generic;

namespace GeoSim.Core
{
    /// <summary>
    /// Stores entity identities without depending on concrete entity implementations.
    /// </summary>
    public sealed class EntityRegistry
    {
        private readonly Dictionary<EntityId, IEntityIdentity> _entities = new Dictionary<EntityId, IEntityIdentity>();

        /// <summary>Gets the number of registered identities.</summary>
        public int Count
        {
            get { return _entities.Count; }
        }

        /// <summary>Registers an identity unless it is null, invalid, or already present.</summary>
        /// <param name="entity">Identity to register.</param>
        /// <returns>True when the identity was added.</returns>
        public bool Register(IEntityIdentity entity)
        {
            if (entity == null || !entity.Id.IsValid || _entities.ContainsKey(entity.Id))
            {
                return false;
            }

            _entities.Add(entity.Id, entity);
            return true;
        }

        /// <summary>Unregisters an identity by its world-local identifier.</summary>
        /// <param name="entityId">Identifier to remove.</param>
        /// <returns>True when an entry was removed.</returns>
        public bool Unregister(EntityId entityId)
        {
            return _entities.Remove(entityId);
        }

        /// <summary>Attempts to retrieve an identity by its identifier.</summary>
        /// <param name="entityId">Identifier to find.</param>
        /// <param name="entity">The identity when found; otherwise null.</param>
        /// <returns>True when an identity was found.</returns>
        public bool TryGet(EntityId entityId, out IEntityIdentity entity)
        {
            return _entities.TryGetValue(entityId, out entity);
        }

        /// <summary>Checks whether an identifier is registered.</summary>
        /// <param name="entityId">Identifier to check.</param>
        /// <returns>True when the identifier is registered.</returns>
        public bool Contains(EntityId entityId)
        {
            return _entities.ContainsKey(entityId);
        }

        /// <summary>Removes all registered identities.</summary>
        public void Clear()
        {
            _entities.Clear();
        }
    }
}

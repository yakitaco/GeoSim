using System;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Domain.Entities
{
    /// <summary>Stores domain identity, geographic position, lifecycle, and presentation metadata.</summary>
    public abstract class SimEntity : IEntityIdentity, IEntityPositionWriter
    {
        private GeoCoordinate _position;

        internal SimEntity(
            EntityId id,
            GeoCoordinate position,
            EntityKind kind,
            string displayName,
            string displayKey,
            double displayScale,
            EntityCreationContext context)
        {
            if (!id.IsValid)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }

            Id = id;
            _position = position ?? throw new ArgumentNullException(nameof(position));
            Kind = kind;
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            DisplayKey = displayKey;
            DisplayScale = displayScale;
            context = context ?? throw new ArgumentNullException(nameof(context));
            CreatedAtSeconds = context.SimulationTimeSeconds;
            UpdatedAtSeconds = context.SimulationTimeSeconds;
            ConfigurationId = context.ConfigurationId;
            LifecycleState = EntityLifecycleState.Created;
        }

        /// <summary>Gets the world-local runtime identifier.</summary>
        public EntityId Id { get; }
        /// <summary>Gets the authoritative WGS84 position.</summary>
        public GeoCoordinate Position { get { return _position; } }
        /// <summary>Gets the entity category.</summary>
        public EntityKind Kind { get; }
        /// <summary>Gets the authored display name.</summary>
        public string DisplayName { get; }
        /// <summary>Gets the current lifecycle state.</summary>
        public EntityLifecycleState LifecycleState { get; private set; }
        /// <summary>Gets the stable presentation key.</summary>
        public string DisplayKey { get; }
        /// <summary>Gets the presentation scale in Unity units.</summary>
        public double DisplayScale { get; }
        /// <summary>Gets the simulation time in seconds when the entity was created.</summary>
        public double CreatedAtSeconds { get; }
        /// <summary>Gets the simulation time in seconds of the latest state update.</summary>
        public double UpdatedAtSeconds { get; private set; }
        /// <summary>Gets the definition identifier used to create the entity.</summary>
        public EntityDefinitionId ConfigurationId { get; }

        internal void MarkRegistered()
        {
            EnsureState(EntityLifecycleState.Created);
            LifecycleState = EntityLifecycleState.Registered;
        }

        internal void MarkActive()
        {
            if (LifecycleState != EntityLifecycleState.Registered && LifecycleState != EntityLifecycleState.Disabled)
            {
                throw new InvalidOperationException("The entity cannot become active from its current lifecycle state.");
            }

            LifecycleState = EntityLifecycleState.Active;
        }

        internal void MarkDisabled()
        {
            EnsureState(EntityLifecycleState.Active);
            LifecycleState = EntityLifecycleState.Disabled;
        }

        internal void MarkRemoved()
        {
            if (LifecycleState == EntityLifecycleState.Removed)
            {
                return;
            }

            if (LifecycleState != EntityLifecycleState.Active && LifecycleState != EntityLifecycleState.Disabled)
            {
                throw new InvalidOperationException("Only registered active entities can be removed.");
            }

            LifecycleState = EntityLifecycleState.Removed;
        }

        void IEntityPositionWriter.SetPositionFromMovement(GeoCoordinate position, SimulationTickContext context)
        {
            if (position == null)
            {
                throw new ArgumentNullException(nameof(position));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            EnsureState(EntityLifecycleState.Active);
            if (_position.Equals(position))
            {
                return;
            }

            _position = position;
            UpdatedAtSeconds = context.SimulationTimeSeconds;
        }

        private void EnsureState(EntityLifecycleState expected)
        {
            if (LifecycleState != expected)
            {
                throw new InvalidOperationException("The requested lifecycle transition is invalid.");
            }
        }
    }

    /// <summary>Provides shared lifecycle behavior for fictional threat entities.</summary>
    public abstract class ThreatEntity : SimEntity
    {
        internal ThreatEntity(
            EntityId id,
            GeoCoordinate position,
            EntityKind kind,
            string displayName,
            string displayKey,
            double displayScale,
            EntityCreationContext context)
            : base(id, position, kind, displayName, displayKey, displayScale, context)
        {
        }
    }

    /// <summary>Represents a fictional ballistic threat category without movement state.</summary>
    public sealed class BallisticThreatEntity : ThreatEntity
    {
        internal BallisticThreatEntity(
            EntityId id,
            GeoCoordinate position,
            string displayName,
            string displayKey,
            double displayScale,
            EntityCreationContext context)
            : base(id, position, EntityKind.BallisticThreat, displayName, displayKey, displayScale, context)
        {
        }
    }

    /// <summary>Represents an interceptor without guidance or engagement state.</summary>
    public sealed class InterceptorEntity : SimEntity
    {
        internal InterceptorEntity(
            EntityId id,
            GeoCoordinate position,
            string displayName,
            string displayKey,
            double displayScale,
            EntityCreationContext context)
            : base(id, position, EntityKind.Interceptor, displayName, displayKey, displayScale, context)
        {
        }
    }

    /// <summary>Provides shared initial state for facility entities.</summary>
    public abstract class FacilityEntity : SimEntity
    {
        internal FacilityEntity(
            EntityId id,
            GeoCoordinate position,
            EntityKind kind,
            string displayName,
            string displayKey,
            double displayScale,
            bool operational,
            double headingDegrees,
            EntityCreationContext context)
            : base(id, position, kind, displayName, displayKey, displayScale, context)
        {
            IsOperational = operational;
            HeadingDegrees = headingDegrees;
        }

        /// <summary>Gets the initial operational state.</summary>
        public bool IsOperational { get; }
        /// <summary>Gets the heading clockwise from geodetic north in degrees.</summary>
        public double HeadingDegrees { get; }
    }

    /// <summary>Represents a facility presentation role without sensor behavior.</summary>
    public sealed class RadarFacility : FacilityEntity
    {
        internal RadarFacility(EntityId id, GeoCoordinate position, string displayName, string displayKey, double displayScale, bool operational, double heading, EntityCreationContext context)
            : base(id, position, EntityKind.RadarFacility, displayName, displayKey, displayScale, operational, heading, context) { }
    }

    /// <summary>Represents a command-center presentation role.</summary>
    public sealed class CommandCenterFacility : FacilityEntity
    {
        internal CommandCenterFacility(EntityId id, GeoCoordinate position, string displayName, string displayKey, double displayScale, bool operational, double heading, EntityCreationContext context)
            : base(id, position, EntityKind.CommandCenterFacility, displayName, displayKey, displayScale, operational, heading, context) { }
    }

    /// <summary>Represents a launcher presentation role without inventory or launch behavior.</summary>
    public sealed class LauncherFacility : FacilityEntity
    {
        internal LauncherFacility(EntityId id, GeoCoordinate position, string displayName, string displayKey, double displayScale, bool operational, double heading, EntityCreationContext context)
            : base(id, position, EntityKind.LauncherFacility, displayName, displayKey, displayScale, operational, heading, context) { }
    }
}

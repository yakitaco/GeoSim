using System;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Domain.Entities
{
    /// <summary>Stores domain identity, geographic position, lifecycle, and presentation metadata.</summary>
    public abstract class SimEntity : IEntityIdentity
    {
        private GeoCoordinate _position;

        internal SimEntity(EntityId id, GeoCoordinate position, EntityKind kind, string displayKey, double displayScale)
        {
            if (!id.IsValid)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }

            Id = id;
            _position = position ?? throw new ArgumentNullException(nameof(position));
            Kind = kind;
            DisplayKey = displayKey;
            DisplayScale = displayScale;
            LifecycleState = EntityLifecycleState.Created;
        }

        /// <summary>Gets the world-local runtime identifier.</summary>
        public EntityId Id { get; }
        /// <summary>Gets the authoritative WGS84 position.</summary>
        public GeoCoordinate Position { get { return _position; } }
        /// <summary>Gets the entity category.</summary>
        public EntityKind Kind { get; }
        /// <summary>Gets the current lifecycle state.</summary>
        public EntityLifecycleState LifecycleState { get; private set; }
        /// <summary>Gets the stable presentation key.</summary>
        public string DisplayKey { get; }
        /// <summary>Gets the presentation scale in Unity units.</summary>
        public double DisplayScale { get; }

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

        internal void ChangePosition(GeoCoordinate position)
        {
            if (position == null)
            {
                throw new ArgumentNullException(nameof(position));
            }

            EnsureState(EntityLifecycleState.Active);
            _position = position;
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
        internal ThreatEntity(EntityId id, GeoCoordinate position, EntityKind kind, string displayKey, double displayScale)
            : base(id, position, kind, displayKey, displayScale)
        {
        }
    }

    /// <summary>Represents a fictional ballistic threat category without movement state.</summary>
    public sealed class BallisticThreatEntity : ThreatEntity
    {
        internal BallisticThreatEntity(EntityId id, GeoCoordinate position, string displayKey, double displayScale)
            : base(id, position, EntityKind.BallisticThreat, displayKey, displayScale)
        {
        }
    }

    /// <summary>Represents an interceptor without guidance or engagement state.</summary>
    public sealed class InterceptorEntity : SimEntity
    {
        internal InterceptorEntity(EntityId id, GeoCoordinate position, string displayKey, double displayScale)
            : base(id, position, EntityKind.Interceptor, displayKey, displayScale)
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
            string displayKey,
            double displayScale,
            bool operational,
            double headingDegrees)
            : base(id, position, kind, displayKey, displayScale)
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
        internal RadarFacility(EntityId id, GeoCoordinate position, string displayKey, double displayScale, bool operational, double heading)
            : base(id, position, EntityKind.RadarFacility, displayKey, displayScale, operational, heading) { }
    }

    /// <summary>Represents a command-center presentation role.</summary>
    public sealed class CommandCenterFacility : FacilityEntity
    {
        internal CommandCenterFacility(EntityId id, GeoCoordinate position, string displayKey, double displayScale, bool operational, double heading)
            : base(id, position, EntityKind.CommandCenterFacility, displayKey, displayScale, operational, heading) { }
    }

    /// <summary>Represents a launcher presentation role without inventory or launch behavior.</summary>
    public sealed class LauncherFacility : FacilityEntity
    {
        internal LauncherFacility(EntityId id, GeoCoordinate position, string displayKey, double displayScale, bool operational, double heading)
            : base(id, position, EntityKind.LauncherFacility, displayKey, displayScale, operational, heading) { }
    }
}

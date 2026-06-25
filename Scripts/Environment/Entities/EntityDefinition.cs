using System;
using GeoSim.Configuration;
using GeoSim.Core;

namespace GeoSim.Domain.Entities
{
    /// <summary>Defines immutable type-specific initial entity data.</summary>
    public abstract class EntityDefinition
    {
        /// <summary>Initializes an entity definition.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="kind">Entity kind.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        protected EntityDefinition(EntityDefinitionId definitionId, EntityKind kind, string displayKey)
            : this(definitionId, kind, displayKey, displayKey)
        {
        }

        /// <summary>Initializes an entity definition with an authored name and presentation key.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="kind">Entity kind.</param>
        /// <param name="displayName">Human-readable authored name.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        protected EntityDefinition(EntityDefinitionId definitionId, EntityKind kind, string displayName, string displayKey)
        {
            if (!definitionId.IsValid)
            {
                throw new ArgumentOutOfRangeException(nameof(definitionId));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("A display name is required.", nameof(displayName));
            }

            if (string.IsNullOrWhiteSpace(displayKey))
            {
                throw new ArgumentException("A display key is required.", nameof(displayKey));
            }

            DefinitionId = definitionId;
            Kind = kind;
            DisplayName = displayName;
            DisplayKey = displayKey;
        }

        /// <summary>Gets the reusable definition identifier.</summary>
        public EntityDefinitionId DefinitionId { get; }
        /// <summary>Gets the entity category.</summary>
        public EntityKind Kind { get; }
        /// <summary>Gets the authored display name.</summary>
        public string DisplayName { get; }
        /// <summary>Gets the stable presentation key.</summary>
        public string DisplayKey { get; }
        internal abstract SimEntity Create(
            EntityId id,
            GeoSim.Geography.GeoCoordinate position,
            double displayScale,
            EntityDefaultsConfig defaults,
            EntityCreationContext context);
    }

    /// <summary>Defines initial data for one fictional threat entity.</summary>
    public sealed class ThreatDefinition : EntityDefinition
    {
        /// <summary>Initializes a threat definition.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="kind">Supported threat category.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        public ThreatDefinition(EntityDefinitionId definitionId, ThreatKind kind, string displayKey)
            : base(definitionId, EntityKind.BallisticThreat, displayKey)
        {
            if (kind != ThreatKind.Ballistic)
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            ThreatKind = kind;
        }

        /// <summary>Initializes a threat definition with an authored name.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="kind">Supported threat category.</param>
        /// <param name="displayName">Human-readable authored name.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        public ThreatDefinition(EntityDefinitionId definitionId, ThreatKind kind, string displayName, string displayKey)
            : base(definitionId, EntityKind.BallisticThreat, displayName, displayKey)
        {
            if (kind != ThreatKind.Ballistic)
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            ThreatKind = kind;
        }

        /// <summary>Gets the threat category.</summary>
        public ThreatKind ThreatKind { get; }

        internal override SimEntity Create(
            EntityId id,
            GeoSim.Geography.GeoCoordinate position,
            double displayScale,
            EntityDefaultsConfig defaults,
            EntityCreationContext context)
        {
            return new BallisticThreatEntity(id, position, DisplayName, DisplayKey, displayScale, context);
        }
    }

    /// <summary>Defines initial data for one facility entity.</summary>
    public sealed class FacilityDefinition : EntityDefinition
    {
        private readonly bool _usesConfiguredDefaults;

        /// <summary>Initializes a facility definition that uses configured operational and heading defaults.</summary>
        public FacilityDefinition(EntityDefinitionId definitionId, FacilityKind kind, string displayKey)
            : base(definitionId, ToEntityKind(kind), displayKey)
        {
            FacilityKind = kind;
            _usesConfiguredDefaults = true;
        }

        /// <summary>Initializes a facility definition with an authored name and configured defaults.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="kind">Facility role.</param>
        /// <param name="displayName">Human-readable authored name.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        public FacilityDefinition(EntityDefinitionId definitionId, FacilityKind kind, string displayName, string displayKey)
            : base(definitionId, ToEntityKind(kind), displayName, displayKey)
        {
            FacilityKind = kind;
            _usesConfiguredDefaults = true;
        }

        /// <summary>Initializes a facility definition with validated heading and operational state.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="kind">Facility role.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        /// <param name="defaultOperational">Initial operational state.</param>
        /// <param name="defaultHeadingDegrees">Heading clockwise from geodetic north.</param>
        public FacilityDefinition(
            EntityDefinitionId definitionId,
            FacilityKind kind,
            string displayKey,
            bool defaultOperational,
            double defaultHeadingDegrees)
            : base(definitionId, ToEntityKind(kind), displayKey)
        {
            if (double.IsNaN(defaultHeadingDegrees) || double.IsInfinity(defaultHeadingDegrees))
            {
                throw new ArgumentOutOfRangeException(nameof(defaultHeadingDegrees));
            }

            FacilityKind = kind;
            DefaultOperational = defaultOperational;
            DefaultHeadingDegrees = GeoSim.Geography.GeoMath.NormalizeBearingDegrees(defaultHeadingDegrees);
        }

        /// <summary>Initializes a facility definition with authored name and explicit initial state.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="kind">Facility role.</param>
        /// <param name="displayName">Human-readable authored name.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        /// <param name="defaultOperational">Initial operational state.</param>
        /// <param name="defaultHeadingDegrees">Heading clockwise from geodetic north.</param>
        public FacilityDefinition(
            EntityDefinitionId definitionId,
            FacilityKind kind,
            string displayName,
            string displayKey,
            bool defaultOperational,
            double defaultHeadingDegrees)
            : base(definitionId, ToEntityKind(kind), displayName, displayKey)
        {
            if (double.IsNaN(defaultHeadingDegrees) || double.IsInfinity(defaultHeadingDegrees))
            {
                throw new ArgumentOutOfRangeException(nameof(defaultHeadingDegrees));
            }

            FacilityKind = kind;
            DefaultOperational = defaultOperational;
            DefaultHeadingDegrees = GeoSim.Geography.GeoMath.NormalizeBearingDegrees(defaultHeadingDegrees);
        }

        /// <summary>Gets the facility role.</summary>
        public FacilityKind FacilityKind { get; }
        /// <summary>Gets its initial operational state.</summary>
        public bool DefaultOperational { get; }
        /// <summary>Gets its normalized heading clockwise from geodetic north.</summary>
        public double DefaultHeadingDegrees { get; }

        internal override SimEntity Create(
            EntityId id,
            GeoSim.Geography.GeoCoordinate position,
            double displayScale,
            EntityDefaultsConfig defaults,
            EntityCreationContext context)
        {
            bool operational = _usesConfiguredDefaults ? defaults.Facility.DefaultOperational : DefaultOperational;
            double heading = _usesConfiguredDefaults ? defaults.Facility.DefaultHeadingDegrees : DefaultHeadingDegrees;
            switch (FacilityKind)
            {
                case FacilityKind.Radar:
                    return new RadarFacility(id, position, DisplayName, DisplayKey, displayScale, operational, heading, context);
                case FacilityKind.CommandCenter:
                    return new CommandCenterFacility(id, position, DisplayName, DisplayKey, displayScale, operational, heading, context);
                case FacilityKind.Launcher:
                    return new LauncherFacility(id, position, DisplayName, DisplayKey, displayScale, operational, heading, context);
                default:
                    throw new ArgumentOutOfRangeException(nameof(FacilityKind));
            }
        }

        private static EntityKind ToEntityKind(FacilityKind kind)
        {
            switch (kind)
            {
                case FacilityKind.Radar: return EntityKind.RadarFacility;
                case FacilityKind.CommandCenter: return EntityKind.CommandCenterFacility;
                case FacilityKind.Launcher: return EntityKind.LauncherFacility;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }

    /// <summary>Defines initial data for an interceptor entity.</summary>
    public sealed class InterceptorDefinition : EntityDefinition
    {
        /// <summary>Initializes an interceptor definition.</summary>
        public InterceptorDefinition(EntityDefinitionId definitionId, string displayKey)
            : base(definitionId, EntityKind.Interceptor, displayKey)
        {
        }

        /// <summary>Initializes an interceptor definition with an authored name.</summary>
        /// <param name="definitionId">Reusable definition identifier.</param>
        /// <param name="displayName">Human-readable authored name.</param>
        /// <param name="displayKey">Stable presentation key.</param>
        public InterceptorDefinition(EntityDefinitionId definitionId, string displayName, string displayKey)
            : base(definitionId, EntityKind.Interceptor, displayName, displayKey)
        {
        }

        internal override SimEntity Create(
            EntityId id,
            GeoSim.Geography.GeoCoordinate position,
            double displayScale,
            EntityDefaultsConfig defaults,
            EntityCreationContext context)
        {
            return new InterceptorEntity(id, position, DisplayName, DisplayKey, displayScale, context);
        }
    }
}

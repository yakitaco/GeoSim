namespace GeoSim.Configuration
{
    /// <summary>Contains optional defaults and capacity for initial domain entities.</summary>
    public sealed class EntityDefaultsConfig
    {
        /// <summary>Gets or sets the lifecycle state assigned to newly created entities.</summary>
        public string DefaultLifecycleState { get; set; }

        /// <summary>Gets or sets display settings for threat entities.</summary>
        public EntityDisplayConfig Threat { get; set; }

        /// <summary>Gets or sets display settings for interceptor entities.</summary>
        public EntityDisplayConfig Interceptor { get; set; }

        /// <summary>Gets or sets display and initial-state settings for facilities.</summary>
        public FacilityDefaultsConfig Facility { get; set; }

        /// <summary>Gets or sets the maximum number of registered entities.</summary>
        public int MaximumEntities { get; set; }

        internal EntityDefaultsConfig Copy()
        {
            return new EntityDefaultsConfig
            {
                DefaultLifecycleState = DefaultLifecycleState,
                Threat = Threat == null ? null : Threat.Copy(),
                Interceptor = Interceptor == null ? null : Interceptor.Copy(),
                Facility = Facility == null ? null : Facility.Copy(),
                MaximumEntities = MaximumEntities
            };
        }
    }

    /// <summary>Contains a visual scale for an entity category.</summary>
    public sealed class EntityDisplayConfig
    {
        /// <summary>Gets or sets the display scale in Unity units.</summary>
        public double DisplayScale { get; set; }

        internal EntityDisplayConfig Copy()
        {
            return new EntityDisplayConfig { DisplayScale = DisplayScale };
        }
    }

    /// <summary>Contains display and initial operational settings for facilities.</summary>
    public sealed class FacilityDefaultsConfig
    {
        /// <summary>Gets or sets the display scale in Unity units.</summary>
        public double DisplayScale { get; set; }

        /// <summary>Gets or sets the default heading in degrees clockwise from geodetic north.</summary>
        public double DefaultHeadingDegrees { get; set; }

        /// <summary>Gets or sets the initial operational state.</summary>
        public bool DefaultOperational { get; set; }

        internal FacilityDefaultsConfig Copy()
        {
            return new FacilityDefaultsConfig
            {
                DisplayScale = DisplayScale,
                DefaultHeadingDegrees = DefaultHeadingDegrees,
                DefaultOperational = DefaultOperational
            };
        }
    }
}

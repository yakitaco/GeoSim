namespace GeoSim.Configuration
{
    /// <summary>Associates one Scenario Launcher instance with a presentation profile.</summary>
    public sealed class LauncherProfileConfig
    {
        /// <summary>Gets or sets the stable Launcher instance key.</summary>
        public string InstanceKey { get; set; }
        /// <summary>Gets or sets the stable movement profile identifier.</summary>
        public string ProfileId { get; set; }

        internal LauncherProfileConfig Copy()
        {
            return (LauncherProfileConfig)MemberwiseClone();
        }
    }
}

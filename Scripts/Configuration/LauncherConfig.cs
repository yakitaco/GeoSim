using System.Collections.Generic;

namespace GeoSim.Configuration
{
    /// <summary>Contains fictional game inventory and presentation binding settings.</summary>
    public sealed class LauncherConfig
    {
        /// <summary>Gets or sets the Scenario interceptor definition identifier.</summary>
        public string InterceptorDefinitionId { get; set; }
        /// <summary>Gets or sets the initial fictional game inventory count.</summary>
        public int InitialInventory { get; set; }
        /// <summary>Gets or sets the maximum fictional game inventory count.</summary>
        public int MaximumInventory { get; set; }
        /// <summary>Gets or sets whether a committed launch schedules a refill.</summary>
        public bool AutoRefillEnabled { get; set; }
        /// <summary>Gets or sets the amount added by one scheduled refill.</summary>
        public int RefillAmount { get; set; }
        /// <summary>Gets or sets the refill delay in simulation ticks.</summary>
        public int RefillDelayTicks { get; set; }
        /// <summary>Gets or sets the ordered launcher-instance to movement-profile bindings.</summary>
        public List<LauncherProfileConfig> ProfileByInstanceKey { get; set; }

        /// <summary>Creates a deep copy of the Launcher settings and profile bindings.</summary>
        public LauncherConfig Copy()
        {
            var profiles = new List<LauncherProfileConfig>();
            if (ProfileByInstanceKey != null)
            {
                foreach (LauncherProfileConfig profile in ProfileByInstanceKey)
                {
                    profiles.Add(profile == null ? null : profile.Copy());
                }
            }

            return new LauncherConfig
            {
                InterceptorDefinitionId = InterceptorDefinitionId,
                InitialInventory = InitialInventory,
                MaximumInventory = MaximumInventory,
                AutoRefillEnabled = AutoRefillEnabled,
                RefillAmount = RefillAmount,
                RefillDelayTicks = RefillDelayTicks,
                ProfileByInstanceKey = ProfileByInstanceKey == null ? null : profiles
            };
        }
    }
}

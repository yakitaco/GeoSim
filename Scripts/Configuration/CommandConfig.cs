namespace GeoSim.Configuration
{
    /// <summary>Contains bounded command request and history settings.</summary>
    public sealed class CommandConfig
    {
        /// <summary>Gets or sets the Scenario instance key of the Command Center, or null when commands are not composed.</summary>
        public string FacilityInstanceKey { get; set; }
        /// <summary>Gets or sets whether stale estimate orders are allowed.</summary>
        public bool AllowStaleTrackOrder { get; set; }
        /// <summary>Gets or sets the minimum accepted Track confidence.</summary>
        public double MinimumTrackConfidence { get; set; }
        /// <summary>Gets or sets whether the current Track version is required before launch.</summary>
        public bool RequireCurrentTrackVersion { get; set; }
        /// <summary>Gets or sets the maximum order lifetime in ticks.</summary>
        public int OrderTimeoutTicks { get; set; }
        /// <summary>Gets or sets the pending request queue capacity.</summary>
        public int RequestQueueCapacity { get; set; }
        /// <summary>Gets or sets the maximum number of active Orders.</summary>
        public int ActiveOrderCapacity { get; set; }
        /// <summary>Gets or sets the retained Order history capacity.</summary>
        public int OrderHistoryCapacity { get; set; }
        /// <summary>Gets or sets the retained result history capacity.</summary>
        public int ResultHistoryCapacity { get; set; }
        /// <summary>Gets or sets the RequestId deduplication capacity.</summary>
        public int RequestDedupCapacity { get; set; }
        /// <summary>Gets or sets the RequestId deduplication retention in ticks.</summary>
        public int RequestDedupRetentionTicks { get; set; }

        /// <summary>Creates a copy of the command settings.</summary>
        public CommandConfig Copy()
        {
            return (CommandConfig)MemberwiseClone();
        }
    }
}

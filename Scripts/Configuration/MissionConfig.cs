namespace GeoSim.Configuration
{
    /// <summary>Contains bounded game presentation mission settings.</summary>
    public sealed class MissionConfig
    {
        /// <summary>Gets or sets the maximum mission duration in simulation ticks.</summary>
        public int TimeoutTicks { get; set; }
        /// <summary>Gets or sets whether a Track that becomes stale before launch cancels the Order.</summary>
        public bool CancelIfTrackStalesBeforeLaunch { get; set; }

        /// <summary>Creates a copy of the mission settings.</summary>
        public MissionConfig Copy()
        {
            return (MissionConfig)MemberwiseClone();
        }
    }
}

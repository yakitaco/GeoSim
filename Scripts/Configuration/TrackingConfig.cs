namespace GeoSim.Configuration
{
    /// <summary>Contains bounded game-only Track processing settings.</summary>
    public sealed class TrackingConfig
    {
        public double AssociationDistanceMeters { get; set; }
        public int AssociationMaximumAgeTicks { get; set; }
        public int ActivationObservationCount { get; set; }
        public int ActivationWindowTicks { get; set; }
        public int CoastAfterTicks { get; set; }
        public int LostAfterTicks { get; set; }
        public int ReacquireWindowTicks { get; set; }
        public int ArchiveAfterTicks { get; set; }
        public int ClosedRetentionTicks { get; set; }
        public double SmoothingAlpha { get; set; }
        public double MotionChangeThresholdMeters { get; set; }
        public double ConfidenceGain { get; set; }
        public double ConfidenceDecayPerTick { get; set; }
        public double LostConfidenceMaximum { get; set; }
        public double MeasurementUncertaintyFloorMeters { get; set; }
        public double UncertaintyGrowthMetersPerTick { get; set; }
        public double UncertaintyMaximumMeters { get; set; }
        public int ObservationBufferCapacity { get; set; }
        public int TotalObservationBufferCapacity { get; set; }
        public int ObservationInboxCapacity { get; set; }
        public int ObservationDedupCapacity { get; set; }
        public int ObservationDedupWindowTicks { get; set; }
        public int ObservationRetentionTicks { get; set; }
        public int GlobalTrackCapacity { get; set; }

        internal TrackingConfig Copy()
        {
            return (TrackingConfig)MemberwiseClone();
        }
    }
}

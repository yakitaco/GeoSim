using System.Collections.Generic;

namespace GeoSim.Configuration
{
    /// <summary>Contains virtual sensor settings.</summary>
    public sealed class SensorsConfig
    {
        /// <summary>Gets or sets configured radar sensor instances.</summary>
        public List<RadarSensorInstanceConfig> RadarInstances { get; set; }

        /// <summary>Gets or sets shared radar settings and configured instances.</summary>
        public RadarSensorSettings Radar { get; set; }

        internal SensorsConfig Copy()
        {
            var instances = new List<RadarSensorInstanceConfig>();
            if (RadarInstances != null)
            {
                foreach (RadarSensorInstanceConfig instance in RadarInstances)
                {
                    instances.Add(instance == null ? null : instance.Copy());
                }
            }

            return new SensorsConfig
            {
                RadarInstances = RadarInstances == null ? null : instances,
                Radar = Radar == null ? null : Radar.Copy()
            };
        }
    }

    /// <summary>Contains bounded game-only settings shared by radar sensor instances.</summary>
    public sealed class RadarSensorSettings
    {
        /// <summary>Gets or sets the scan period in simulation ticks.</summary>
        public int ScanPeriodTicks { get; set; }

        /// <summary>Gets or sets the number of abstract ray samples per scan.</summary>
        public int RaysPerScan { get; set; }

        /// <summary>Gets or sets the maximum query range in meters.</summary>
        public double MaxRangeMeters { get; set; }

        /// <summary>Gets or sets the horizontal half span in degrees.</summary>
        public double AzimuthHalfSpanDegrees { get; set; }

        /// <summary>Gets or sets the minimum scan elevation in degrees.</summary>
        public double ElevationMinDegrees { get; set; }

        /// <summary>Gets or sets the maximum scan elevation in degrees.</summary>
        public double ElevationMaxDegrees { get; set; }

        /// <summary>Gets or sets the query trigger policy.</summary>
        public SensorQueryTriggerInteraction QueryTriggerInteraction { get; set; }

        /// <summary>Gets or sets the maximum absolute range error in meters.</summary>
        public double RangeErrorMaxMeters { get; set; }

        /// <summary>Gets or sets the maximum absolute bearing error in degrees.</summary>
        public double BearingErrorMaxDegrees { get; set; }

        /// <summary>Gets or sets the maximum absolute elevation error in degrees.</summary>
        public double ElevationErrorMaxDegrees { get; set; }

        /// <summary>Gets or sets the game-only candidate detection failure probability.</summary>
        public double DetectionFailureProbability { get; set; }

        /// <summary>Gets or sets the integer processing delay in ticks.</summary>
        public int ProcessingDelayTicks { get; set; }

        /// <summary>Gets or sets the base game-only observation confidence.</summary>
        public double ConfidenceBase { get; set; }

        /// <summary>Gets or sets the range scale used by the confidence formula in meters.</summary>
        public double RangeQualityScaleMeters { get; set; }

        /// <summary>Gets or sets the maximum number of pending observations per sensor.</summary>
        public int MaxPendingObservations { get; set; }

        internal RadarSensorSettings Copy()
        {
            return new RadarSensorSettings
            {
                ScanPeriodTicks = ScanPeriodTicks,
                RaysPerScan = RaysPerScan,
                MaxRangeMeters = MaxRangeMeters,
                AzimuthHalfSpanDegrees = AzimuthHalfSpanDegrees,
                ElevationMinDegrees = ElevationMinDegrees,
                ElevationMaxDegrees = ElevationMaxDegrees,
                QueryTriggerInteraction = QueryTriggerInteraction,
                RangeErrorMaxMeters = RangeErrorMaxMeters,
                BearingErrorMaxDegrees = BearingErrorMaxDegrees,
                ElevationErrorMaxDegrees = ElevationErrorMaxDegrees,
                DetectionFailureProbability = DetectionFailureProbability,
                ProcessingDelayTicks = ProcessingDelayTicks,
                ConfidenceBase = ConfidenceBase,
                RangeQualityScaleMeters = RangeQualityScaleMeters,
                MaxPendingObservations = MaxPendingObservations
            };
        }
    }

    /// <summary>Identifies the supported trigger behavior for virtual sensor queries.</summary>
    public enum SensorQueryTriggerInteraction
    {
        Ignore
    }

    /// <summary>Associates one virtual sensor identifier with its own Scenario facility instance.</summary>
    public sealed class RadarSensorInstanceConfig
    {
        /// <summary>Gets or sets whether this sensor begins enabled.</summary>
        public bool Enabled { get; set; }

        /// <summary>Gets or sets the stable lowercase sensor identifier.</summary>
        public string SensorId { get; set; }

        /// <summary>Gets or sets the Scenario instance key of the sensor's own Facility.</summary>
        public string FacilityInstanceKey { get; set; }

        internal RadarSensorInstanceConfig Copy()
        {
            return new RadarSensorInstanceConfig
            {
                Enabled = Enabled,
                SensorId = SensorId,
                FacilityInstanceKey = FacilityInstanceKey
            };
        }
    }
}

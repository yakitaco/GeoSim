using System.Collections.Generic;

namespace GeoSim.Configuration
{
    /// <summary>Contains bounded fictional communication settings for one World.</summary>
    public sealed class CommunicationConfig
    {
        public CommunicationDelayMode DelayMode { get; set; }
        public int DefaultDelayTicks { get; set; }
        public int MinimumDelayTicks { get; set; }
        public int MaximumDelayTicks { get; set; }
        public double LossProbability { get; set; }
        public double DuplicateProbability { get; set; }
        public int MessageTtlTicks { get; set; }
        public int MaxQueuedTicks { get; set; }
        public int QueueCapacity { get; set; }
        public int DeduplicationCapacity { get; set; }
        public int DeduplicationWindowTicks { get; set; }
        public int MaxMessageBytes { get; set; }
        public int TrackReportPeriodTicks { get; set; }
        public List<CommunicationLinkConfig> Links { get; set; }
        public int StaleAfterTicks { get; set; }

        internal CommunicationConfig Copy()
        {
            var links = new List<CommunicationLinkConfig>();
            if (Links != null)
            {
                foreach (CommunicationLinkConfig link in Links)
                {
                    links.Add(link == null ? null : link.Copy());
                }
            }

            return new CommunicationConfig
            {
                DelayMode = DelayMode,
                DefaultDelayTicks = DefaultDelayTicks,
                MinimumDelayTicks = MinimumDelayTicks,
                MaximumDelayTicks = MaximumDelayTicks,
                LossProbability = LossProbability,
                DuplicateProbability = DuplicateProbability,
                MessageTtlTicks = MessageTtlTicks,
                MaxQueuedTicks = MaxQueuedTicks,
                QueueCapacity = QueueCapacity,
                DeduplicationCapacity = DeduplicationCapacity,
                DeduplicationWindowTicks = DeduplicationWindowTicks,
                MaxMessageBytes = MaxMessageBytes,
                TrackReportPeriodTicks = TrackReportPeriodTicks,
                Links = Links == null ? null : links,
                StaleAfterTicks = StaleAfterTicks
            };
        }
    }

    /// <summary>Chooses the configured game-only communication delay rule.</summary>
    public enum CommunicationDelayMode
    {
        Fixed,
        UniformTicks
    }

    /// <summary>Describes the configured initial state of a fictional facility link.</summary>
    public enum CommunicationConnectionState
    {
        Connected,
        Disconnected
    }

    /// <summary>Defines one directed fictional communication link between Facility instances.</summary>
    public sealed class CommunicationLinkConfig
    {
        public string SourceFacilityInstanceKey { get; set; }
        public string DestinationFacilityInstanceKey { get; set; }
        public CommunicationConnectionState ConnectionState { get; set; }

        internal CommunicationLinkConfig Copy()
        {
            return (CommunicationLinkConfig)MemberwiseClone();
        }
    }
}

using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Communication
{
    /// <summary>Submits periodic estimate-only reports from local managers to configured links.</summary>
    public sealed class TrackReportPublisher : ISimulationTickSystem
    {
        private readonly IReadOnlyList<TrackManager> _managers;
        private readonly CommunicationNetwork _network;
        private readonly CommunicationConfig _config;

        /// <summary>Initializes a periodic estimate report publisher.</summary>
        public TrackReportPublisher(
            IEnumerable<TrackManager> managers,
            CommunicationNetwork network,
            CommunicationConfig config,
            int executionOrder)
        {
            if (managers == null)
            {
                throw new ArgumentNullException(nameof(managers));
            }

            _network = network ?? throw new ArgumentNullException(nameof(network));
            _config = CopyConfig(config);
            if (executionOrder < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(executionOrder));
            }

            var ordered = new List<TrackManager>(managers);
            if (ordered.Exists(manager => manager == null))
            {
                throw new ArgumentException("Track managers cannot contain null entries.", nameof(managers));
            }

            ordered.Sort((left, right) => left.FacilityId.CompareTo(right.FacilityId));
            _managers = ordered.AsReadOnly();
            ExecutionOrder = executionOrder;
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.TrackUpdate; } }

        /// <inheritdoc />
        public int ExecutionOrder { get; }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.TickIndex % _config.TrackReportPeriodTicks != 0)
            {
                return;
            }

            foreach (TrackManager manager in _managers)
            {
                IReadOnlyList<EntityId> destinations = _network.GetDestinations(manager.FacilityId);
                IReadOnlyList<TrackSnapshot> snapshots = manager.GetSnapshot();
                foreach (TrackSnapshot snapshot in snapshots)
                {
                    foreach (EntityId destination in destinations)
                    {
                        long expiryTick = checked(context.TickIndex + _config.MessageTtlTicks);
                        double expiryTime = expiryTick * context.FixedTickSeconds;
                        var message = new CommunicationMessage(
                            _network.CreateMessageId(),
                            CommunicationMessage.CurrentSchemaVersion,
                            CommunicationMessageType.TrackReport,
                            manager.FacilityId,
                            destination,
                            snapshot.CreatedAtSeconds,
                            context.SimulationTimeSeconds,
                            expiryTime,
                            snapshot.CreatedAtTickIndex,
                            context.TickIndex,
                            expiryTick,
                            CommunicationPriority.Normal,
                            snapshot);
                        _network.Submit(message);
                    }
                }
            }
        }

        private static CommunicationConfig CopyConfig(CommunicationConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (config.TrackReportPeriodTicks < 1 || config.MessageTtlTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(config));
            }

            return new CommunicationConfig
            {
                DelayMode = config.DelayMode,
                DefaultDelayTicks = config.DefaultDelayTicks,
                MinimumDelayTicks = config.MinimumDelayTicks,
                MaximumDelayTicks = config.MaximumDelayTicks,
                LossProbability = config.LossProbability,
                DuplicateProbability = config.DuplicateProbability,
                MessageTtlTicks = config.MessageTtlTicks,
                MaxQueuedTicks = config.MaxQueuedTicks,
                QueueCapacity = config.QueueCapacity,
                DeduplicationCapacity = config.DeduplicationCapacity,
                DeduplicationWindowTicks = config.DeduplicationWindowTicks,
                MaxMessageBytes = config.MaxMessageBytes,
                TrackReportPeriodTicks = config.TrackReportPeriodTicks,
                Links = config.Links == null ? null : new List<CommunicationLinkConfig>(config.Links),
                StaleAfterTicks = config.StaleAfterTicks
            };
        }
    }
}

using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;

namespace GeoSim.Environment.Communication
{
    /// <summary>Resolves one configured directed link to World-local Facility identifiers.</summary>
    public sealed class CommunicationLinkBinding
    {
        /// <summary>Initializes a directed link between distinct Facility endpoints.</summary>
        public CommunicationLinkBinding(
            EntityId sourceFacilityId,
            EntityId destinationFacilityId,
            CommunicationConnectionState initialState)
        {
            if (!sourceFacilityId.IsValid || !destinationFacilityId.IsValid || sourceFacilityId == destinationFacilityId)
            {
                throw new ArgumentException("A link requires distinct valid Facility identifiers.");
            }

            if (!Enum.IsDefined(typeof(CommunicationConnectionState), initialState))
            {
                throw new ArgumentOutOfRangeException(nameof(initialState));
            }

            SourceFacilityId = sourceFacilityId;
            DestinationFacilityId = destinationFacilityId;
            InitialState = initialState;
        }

        /// <summary>Gets the source Facility identifier.</summary>
        public EntityId SourceFacilityId { get; }
        /// <summary>Gets the destination Facility identifier.</summary>
        public EntityId DestinationFacilityId { get; }
        /// <summary>Gets the configured initial connected/disconnected state.</summary>
        public CommunicationConnectionState InitialState { get; }
    }

    /// <summary>Simulates bounded directed Facility message queues with deterministic delay and loss.</summary>
    public sealed class CommunicationNetwork : ISimulationTickSystem, IDisposable
    {
        private readonly CommunicationConfig _config;
        private readonly ICommunicationCodec _codec;
        private readonly SimulationEventBus _eventBus;
        private readonly SimulationEventIdGenerator _eventIdGenerator;
        private readonly CommunicationMessageIdGenerator _messageIdGenerator;
        private readonly SimulationLogger _logger;
        private readonly Dictionary<EntityId, bool> _endpoints = new Dictionary<EntityId, bool>();
        private readonly SortedDictionary<LinkKey, LinkRuntime> _links = new SortedDictionary<LinkKey, LinkRuntime>();
        private readonly List<QueuedMessage> _outgoing = new List<QueuedMessage>();
        private readonly List<ScheduledDelivery> _scheduled = new List<ScheduledDelivery>();
        private readonly Dictionary<EntityId, List<CommunicationDelivery>> _delivered = new Dictionary<EntityId, List<CommunicationDelivery>>();
        private readonly List<LinkStateChange> _pendingStateChanges = new List<LinkStateChange>();
        private long _lastTickIndex;
        private bool _disposed;

        /// <summary>Initializes bounded directed message queues and their deterministic random streams.</summary>
        public CommunicationNetwork(
            CommunicationConfig config,
            IEnumerable<EntityId> facilityEndpoints,
            IEnumerable<CommunicationLinkBinding> links,
            SeededRandom random,
            ICommunicationCodec codec,
            SimulationEventBus eventBus,
            SimulationEventIdGenerator eventIdGenerator,
            CommunicationMessageIdGenerator messageIdGenerator,
            SimulationLogger logger,
            int executionOrder)
        {
            _config = CopyConfig(config);
            if (facilityEndpoints == null)
            {
                throw new ArgumentNullException(nameof(facilityEndpoints));
            }

            if (links == null)
            {
                throw new ArgumentNullException(nameof(links));
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _eventIdGenerator = eventIdGenerator ?? throw new ArgumentNullException(nameof(eventIdGenerator));
            _messageIdGenerator = messageIdGenerator ?? throw new ArgumentNullException(nameof(messageIdGenerator));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            if (executionOrder < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(executionOrder));
            }

            ExecutionOrder = executionOrder;
            foreach (EntityId endpoint in facilityEndpoints)
            {
                if (!endpoint.IsValid || _endpoints.ContainsKey(endpoint))
                {
                    throw new ArgumentException("Communication endpoint identifiers must be valid and unique.", nameof(facilityEndpoints));
                }

                _endpoints.Add(endpoint, true);
                _delivered.Add(endpoint, new List<CommunicationDelivery>());
            }

            foreach (CommunicationLinkBinding link in links)
            {
                if (link == null)
                {
                    throw new ArgumentException("Resolved communication links cannot contain null entries.", nameof(links));
                }

                if (!_endpoints.ContainsKey(link.SourceFacilityId) || !_endpoints.ContainsKey(link.DestinationFacilityId))
                {
                    throw new ArgumentException("Every communication link must resolve to registered Facility endpoints.", nameof(links));
                }

                var key = new LinkKey(link.SourceFacilityId, link.DestinationFacilityId);
                if (_links.ContainsKey(key))
                {
                    throw new ArgumentException("Resolved communication link pairs must be unique.", nameof(links));
                }

                string streamKey = "communication.delivery."
                    + link.SourceFacilityId.ToHexString().ToLowerInvariant()
                    + "."
                    + link.DestinationFacilityId.ToHexString().ToLowerInvariant();
                _links.Add(key, new LinkRuntime(link, random.GetStream(streamKey)));
            }
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.Communication; } }

        /// <inheritdoc />
        public int ExecutionOrder { get; }

        /// <summary>Gets queued messages that have not yet been consumed by destination systems.</summary>
        public int PendingCount
        {
            get
            {
                EnsureActive();
                int count = _outgoing.Count + _scheduled.Count;
                foreach (List<CommunicationDelivery> deliveries in _delivered.Values)
                {
                    count += deliveries.Count;
                }

                return count;
            }
        }

        /// <summary>Gets the configured destinations for one sender in identifier order.</summary>
        public IReadOnlyList<EntityId> GetDestinations(EntityId sourceFacilityId)
        {
            EnsureActive();
            var destinations = new List<EntityId>();
            foreach (KeyValuePair<LinkKey, LinkRuntime> pair in _links)
            {
                if (pair.Key.SourceFacilityId == sourceFacilityId)
                {
                    destinations.Add(pair.Key.DestinationFacilityId);
                }
            }

            return destinations.AsReadOnly();
        }

        /// <summary>Issues the next World-local message identifier.</summary>
        public CommunicationMessageId CreateMessageId()
        {
            EnsureActive();
            return _messageIdGenerator.NextId();
        }

        /// <summary>Gets the current effective state for a directed link.</summary>
        public CommunicationLinkState GetLinkState(EntityId sourceFacilityId, EntityId destinationFacilityId)
        {
            EnsureActive();
            LinkRuntime link;
            if (!_links.TryGetValue(new LinkKey(sourceFacilityId, destinationFacilityId), out link))
            {
                return CommunicationLinkState.Disconnected;
            }

            return link.GetEffectiveState(_config);
        }

        /// <summary>Queues a connection state change for application at the next Communication stage.</summary>
        public bool SetLinkState(EntityId sourceFacilityId, EntityId destinationFacilityId, CommunicationLinkState state)
        {
            EnsureActive();
            if (!Enum.IsDefined(typeof(CommunicationLinkState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            var key = new LinkKey(sourceFacilityId, destinationFacilityId);
            if (!_links.ContainsKey(key))
            {
                return false;
            }

            _pendingStateChanges.Add(new LinkStateChange(key, state));
            return true;
        }

        /// <summary>Submits a validated message for deterministic Stage I scheduling.</summary>
        public CommunicationSendResult Submit(CommunicationMessage message)
        {
            EnsureActive();
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            if (message.SchemaVersion != CommunicationMessage.CurrentSchemaVersion
                || message.MessageType != CommunicationMessageType.TrackReport
                || message.Payload == null
                || _lastTickIndex == long.MaxValue
                || message.SentAtTickIndex != _lastTickIndex + 1
                || !_endpoints.ContainsKey(message.SourceFacilityId)
                || !_endpoints.ContainsKey(message.DestinationFacilityId)
                || !_endpoints[message.SourceFacilityId]
                || !_endpoints[message.DestinationFacilityId])
            {
                CommunicationSendStatus status = _endpoints.ContainsKey(message.SourceFacilityId)
                    && _endpoints.ContainsKey(message.DestinationFacilityId)
                    ? CommunicationSendStatus.InvalidMessage
                    : CommunicationSendStatus.EndpointUnavailable;
                LogSendFailure(status, message);
                return new CommunicationSendResult(status, message.MessageId);
            }

            if (message.ExpiryTickIndex - message.SentAtTickIndex > _config.MessageTtlTicks
                || ContainsQueuedMessageId(message.MessageId))
            {
                LogSendFailure(CommunicationSendStatus.InvalidMessage, message);
                return new CommunicationSendResult(CommunicationSendStatus.InvalidMessage, message.MessageId);
            }

            byte[] encoded = _codec.Encode(message);
            if (encoded == null || encoded.Length > _config.MaxMessageBytes)
            {
                LogSendFailure(CommunicationSendStatus.MessageTooLarge, message);
                return new CommunicationSendResult(CommunicationSendStatus.MessageTooLarge, message.MessageId);
            }

            var key = new LinkKey(message.SourceFacilityId, message.DestinationFacilityId);
            if (GetLinkQueueCount(key) >= _config.QueueCapacity)
            {
                LogSendFailure(CommunicationSendStatus.CapacityExceeded, message);
                return new CommunicationSendResult(CommunicationSendStatus.CapacityExceeded, message.MessageId);
            }

            _outgoing.Add(new QueuedMessage(message, message.SentAtTickIndex));
            return new CommunicationSendResult(CommunicationSendStatus.Accepted, message.MessageId);
        }

        /// <summary>Removes all deliveries queued for one endpoint in deterministic arrival order.</summary>
        public IReadOnlyList<CommunicationDelivery> DrainDeliveries(EntityId destinationFacilityId)
        {
            EnsureActive();
            List<CommunicationDelivery> deliveries;
            if (!_delivered.TryGetValue(destinationFacilityId, out deliveries))
            {
                return Array.Empty<CommunicationDelivery>();
            }

            deliveries.Sort(CompareDeliveries);
            var result = deliveries.ToArray();
            deliveries.Clear();
            return Array.AsReadOnly(result);
        }

        /// <summary>Marks an endpoint unavailable and discards all queued inbound deliveries.</summary>
        public void UnregisterEndpoint(EntityId facilityId)
        {
            EnsureActive();
            bool registered;
            if (!_endpoints.TryGetValue(facilityId, out registered) || !registered)
            {
                return;
            }

            _endpoints[facilityId] = false;
            List<CommunicationDelivery> deliveries = _delivered[facilityId];
            foreach (CommunicationDelivery delivery in deliveries)
            {
                Drop(delivery.Message, _lastTickIndex, delivery.ReceivedAtSeconds, CommunicationDropReason.DestinationUnavailable);
            }

            deliveries.Clear();
            for (int index = _scheduled.Count - 1; index >= 0; index--)
            {
                if (_scheduled[index].Message.DestinationFacilityId == facilityId)
                {
                    Drop(_scheduled[index].Message, _lastTickIndex, _scheduled[index].Message.SentAtSeconds, CommunicationDropReason.DestinationUnavailable);
                    _scheduled.RemoveAt(index);
                }
            }

            for (int index = _outgoing.Count - 1; index >= 0; index--)
            {
                if (_outgoing[index].Message.DestinationFacilityId == facilityId)
                {
                    Drop(
                        _outgoing[index].Message,
                        _lastTickIndex,
                        _outgoing[index].Message.SentAtSeconds,
                        CommunicationDropReason.DestinationUnavailable);
                    _outgoing.RemoveAt(index);
                }
            }
        }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            EnsureActive();
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.TickIndex < _lastTickIndex)
            {
                throw new InvalidOperationException("CommunicationNetwork ticks must be monotonic.");
            }

            _lastTickIndex = context.TickIndex;
            ApplyLinkStateChanges(context);
            ProcessOutgoing(context);
            DeliverDue(context);
            ExpireQueued(context);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _outgoing.Clear();
            _scheduled.Clear();
            foreach (List<CommunicationDelivery> deliveries in _delivered.Values)
            {
                deliveries.Clear();
            }

            _pendingStateChanges.Clear();
            _endpoints.Clear();
            _links.Clear();
            _delivered.Clear();
            _disposed = true;
        }

        private void ApplyLinkStateChanges(SimulationTickContext context)
        {
            _pendingStateChanges.Sort((left, right) => left.Key.CompareTo(right.Key));
            foreach (LinkStateChange change in _pendingStateChanges)
            {
                LinkRuntime link;
                if (!_links.TryGetValue(change.Key, out link))
                {
                    continue;
                }

                CommunicationLinkState previous = link.GetEffectiveState(_config);
                link.IsConnected = change.State != CommunicationLinkState.Disconnected;
                CommunicationLinkState current = link.GetEffectiveState(_config);
                if (previous != current)
                {
                    _eventBus.Publish(new CommunicationLinkStateChangedEvent(
                        _eventIdGenerator.NextId(),
                        context.TickIndex,
                        context.SimulationTimeSeconds,
                        change.Key.SourceFacilityId,
                        change.Key.DestinationFacilityId,
                        previous,
                        current));
                    _logger.Log(
                        SimulationLogLevel.Information,
                        SimulationLogCategory.CoreError,
                        nameof(CommunicationNetwork),
                        "communication.link.state.changed",
                        "A directed communication link changed from " + previous + " to " + current + ".",
                        change.Key.SourceFacilityId);
                }
            }

            _pendingStateChanges.Clear();
        }

        private void DeliverDue(SimulationTickContext context)
        {
            _scheduled.Sort(CompareScheduledDeliveries);
            int dueCount = 0;
            while (dueCount < _scheduled.Count && _scheduled[dueCount].DueTickIndex <= context.TickIndex)
            {
                ScheduledDelivery scheduled = _scheduled[dueCount];
                CommunicationMessage message = scheduled.Message;
                bool available;
                if (!_endpoints.TryGetValue(message.DestinationFacilityId, out available) || !available)
                {
                    Drop(message, context.TickIndex, context.SimulationTimeSeconds, CommunicationDropReason.DestinationUnavailable);
                }
                else if (context.TickIndex >= message.ExpiryTickIndex)
                {
                    Drop(message, context.TickIndex, context.SimulationTimeSeconds, CommunicationDropReason.Expired);
                }
                else
                {
                    var delivery = new CommunicationDelivery(
                        message,
                        context.TickIndex,
                        context.SimulationTimeSeconds);
                    _delivered[message.DestinationFacilityId].Add(delivery);
                    _eventBus.Publish(new TrackReportReceivedEvent(
                        _eventIdGenerator.NextId(),
                        context.TickIndex,
                        context.SimulationTimeSeconds,
                        message.DestinationFacilityId,
                        message.MessageId,
                        message.SourceFacilityId));
                }

                dueCount++;
            }

            if (dueCount > 0)
            {
                _scheduled.RemoveRange(0, dueCount);
            }
        }

        private void ProcessOutgoing(SimulationTickContext context)
        {
            _outgoing.Sort(CompareQueuedMessages);
            var retained = new List<QueuedMessage>(_outgoing.Count);
            foreach (QueuedMessage queued in _outgoing)
            {
                CommunicationMessage message = queued.Message;
                if (context.TickIndex >= message.ExpiryTickIndex)
                {
                    Drop(message, context.TickIndex, context.SimulationTimeSeconds, CommunicationDropReason.Expired);
                    continue;
                }

                if (context.TickIndex - queued.QueuedAtTickIndex >= _config.MaxQueuedTicks)
                {
                    Drop(message, context.TickIndex, context.SimulationTimeSeconds, CommunicationDropReason.QueueAgeExceeded);
                    continue;
                }

                bool sourceAvailable;
                bool destinationAvailable;
                if (!_endpoints.TryGetValue(message.SourceFacilityId, out sourceAvailable)
                    || !sourceAvailable
                    || !_endpoints.TryGetValue(message.DestinationFacilityId, out destinationAvailable)
                    || !destinationAvailable)
                {
                    Drop(message, context.TickIndex, context.SimulationTimeSeconds, CommunicationDropReason.DestinationUnavailable);
                    continue;
                }

                LinkRuntime link;
                if (!_links.TryGetValue(new LinkKey(message.SourceFacilityId, message.DestinationFacilityId), out link)
                    || !link.IsConnected)
                {
                    retained.Add(queued);
                    continue;
                }

                int delayTicks = SelectDelay(link);
                bool lost = link.RandomStream.NextUnitDouble() < _config.LossProbability;
                if (lost)
                {
                    Drop(message, context.TickIndex, context.SimulationTimeSeconds, CommunicationDropReason.ProbabilisticLoss);
                    continue;
                }

                long dueTickIndex = checked(context.TickIndex + delayTicks);
                _scheduled.Add(new ScheduledDelivery(message, dueTickIndex));
                PublishSent(message, context);
                if (link.RandomStream.NextUnitDouble() < _config.DuplicateProbability
                    && GetLinkQueueCount(new LinkKey(message.SourceFacilityId, message.DestinationFacilityId)) < _config.QueueCapacity)
                {
                    _scheduled.Add(new ScheduledDelivery(message, dueTickIndex));
                }
            }

            _outgoing.Clear();
            _outgoing.AddRange(retained);
        }

        private void ExpireQueued(SimulationTickContext context)
        {
            for (int index = _scheduled.Count - 1; index >= 0; index--)
            {
                ScheduledDelivery scheduled = _scheduled[index];
                if (context.TickIndex >= scheduled.Message.ExpiryTickIndex)
                {
                    Drop(scheduled.Message, context.TickIndex, context.SimulationTimeSeconds, CommunicationDropReason.Expired);
                    _scheduled.RemoveAt(index);
                }
            }
        }

        private int SelectDelay(LinkRuntime link)
        {
            if (_config.DelayMode == CommunicationDelayMode.Fixed)
            {
                return _config.DefaultDelayTicks;
            }

            return link.RandomStream.NextInt(
                _config.MinimumDelayTicks,
                checked(_config.MaximumDelayTicks + 1));
        }

        private int GetLinkQueueCount(LinkKey key)
        {
            int count = 0;
            foreach (QueuedMessage queued in _outgoing)
            {
                if (queued.Message.SourceFacilityId == key.SourceFacilityId
                    && queued.Message.DestinationFacilityId == key.DestinationFacilityId)
                {
                    count++;
                }
            }

            foreach (ScheduledDelivery scheduled in _scheduled)
            {
                if (scheduled.Message.SourceFacilityId == key.SourceFacilityId
                    && scheduled.Message.DestinationFacilityId == key.DestinationFacilityId)
                {
                    count++;
                }
            }

            List<CommunicationDelivery> deliveries;
            if (_delivered.TryGetValue(key.DestinationFacilityId, out deliveries))
            {
                foreach (CommunicationDelivery delivery in deliveries)
                {
                    if (delivery.Message.SourceFacilityId == key.SourceFacilityId)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private bool ContainsQueuedMessageId(CommunicationMessageId messageId)
        {
            foreach (QueuedMessage queued in _outgoing)
            {
                if (queued.Message.MessageId == messageId)
                {
                    return true;
                }
            }

            foreach (ScheduledDelivery scheduled in _scheduled)
            {
                if (scheduled.Message.MessageId == messageId)
                {
                    return true;
                }
            }

            foreach (List<CommunicationDelivery> deliveries in _delivered.Values)
            {
                foreach (CommunicationDelivery delivery in deliveries)
                {
                    if (delivery.Message.MessageId == messageId)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void LogSendFailure(CommunicationSendStatus status, CommunicationMessage message)
        {
            _logger.Log(
                status == CommunicationSendStatus.CapacityExceeded
                    ? SimulationLogLevel.Warning
                    : SimulationLogLevel.Error,
                SimulationLogCategory.CoreError,
                nameof(CommunicationNetwork),
                "communication.message.submit.rejected",
                "Message " + message.MessageId + " was rejected with status " + status + ".",
                message.SourceFacilityId);
        }

        private void PublishSent(CommunicationMessage message, SimulationTickContext context)
        {
            _eventBus.Publish(new TrackReportSentEvent(
                _eventIdGenerator.NextId(),
                context.TickIndex,
                context.SimulationTimeSeconds,
                message.SourceFacilityId,
                message.MessageId,
                message.DestinationFacilityId));
        }

        private void Drop(
            CommunicationMessage message,
            long tickIndex,
            double occurredAtSeconds,
            CommunicationDropReason reason)
        {
            if (tickIndex < 0 || double.IsNaN(occurredAtSeconds) || double.IsInfinity(occurredAtSeconds) || occurredAtSeconds < 0.0)
            {
                return;
            }

            _eventBus.Publish(new CommunicationMessageDroppedEvent(
                _eventIdGenerator.NextId(),
                tickIndex,
                occurredAtSeconds,
                message.SourceFacilityId,
                message.MessageId,
                reason));
            _logger.Log(
                SimulationLogLevel.Debug,
                SimulationLogCategory.CoreError,
                nameof(CommunicationNetwork),
                "communication.message.dropped",
                "A queued estimate message was discarded with reason " + reason + ".",
                message.SourceFacilityId);
        }

        private static int CompareQueuedMessages(QueuedMessage left, QueuedMessage right)
        {
            int timeComparison = left.Message.SentAtSeconds.CompareTo(right.Message.SentAtSeconds);
            if (timeComparison != 0)
            {
                return timeComparison;
            }

            int priorityComparison = right.Message.Priority.CompareTo(left.Message.Priority);
            return priorityComparison != 0
                ? priorityComparison
                : left.Message.MessageId.CompareTo(right.Message.MessageId);
        }

        private static int CompareScheduledDeliveries(ScheduledDelivery left, ScheduledDelivery right)
        {
            int tickComparison = left.DueTickIndex.CompareTo(right.DueTickIndex);
            if (tickComparison != 0)
            {
                return tickComparison;
            }

            int priorityComparison = right.Message.Priority.CompareTo(left.Message.Priority);
            return priorityComparison != 0
                ? priorityComparison
                : left.Message.MessageId.CompareTo(right.Message.MessageId);
        }

        private static int CompareDeliveries(CommunicationDelivery left, CommunicationDelivery right)
        {
            int tickComparison = left.ReceivedAtTickIndex.CompareTo(right.ReceivedAtTickIndex);
            if (tickComparison != 0)
            {
                return tickComparison;
            }

            int priorityComparison = right.Message.Priority.CompareTo(left.Message.Priority);
            return priorityComparison != 0
                ? priorityComparison
                : left.Message.MessageId.CompareTo(right.Message.MessageId);
        }

        private static CommunicationConfig CopyConfig(CommunicationConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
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

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(CommunicationNetwork));
            }
        }

        private readonly struct LinkKey : IComparable<LinkKey>
        {
            public LinkKey(EntityId sourceFacilityId, EntityId destinationFacilityId)
            {
                SourceFacilityId = sourceFacilityId;
                DestinationFacilityId = destinationFacilityId;
            }

            public EntityId SourceFacilityId { get; }
            public EntityId DestinationFacilityId { get; }

            public int CompareTo(LinkKey other)
            {
                int sourceComparison = SourceFacilityId.CompareTo(other.SourceFacilityId);
                return sourceComparison != 0 ? sourceComparison : DestinationFacilityId.CompareTo(other.DestinationFacilityId);
            }
        }

        private sealed class LinkRuntime
        {
            public LinkRuntime(CommunicationLinkBinding binding, IRandomStream randomStream)
            {
                IsConnected = binding.InitialState == CommunicationConnectionState.Connected;
                RandomStream = randomStream;
            }

            public bool IsConnected { get; set; }
            public IRandomStream RandomStream { get; }

            public CommunicationLinkState GetEffectiveState(CommunicationConfig config)
            {
                if (!IsConnected)
                {
                    return CommunicationLinkState.Disconnected;
                }

                bool delayPossible = config.DelayMode == CommunicationDelayMode.Fixed
                    ? config.DefaultDelayTicks > 0
                    : config.MaximumDelayTicks > 0;
                return delayPossible ? CommunicationLinkState.Delayed : CommunicationLinkState.Connected;
            }
        }

        private readonly struct QueuedMessage
        {
            public QueuedMessage(CommunicationMessage message, long queuedAtTickIndex)
            {
                Message = message;
                QueuedAtTickIndex = queuedAtTickIndex;
            }

            public CommunicationMessage Message { get; }
            public long QueuedAtTickIndex { get; }
        }

        private readonly struct ScheduledDelivery
        {
            public ScheduledDelivery(CommunicationMessage message, long dueTickIndex)
            {
                Message = message;
                DueTickIndex = dueTickIndex;
            }

            public CommunicationMessage Message { get; }
            public long DueTickIndex { get; }
        }

        private readonly struct LinkStateChange
        {
            public LinkStateChange(LinkKey key, CommunicationLinkState state)
            {
                Key = key;
                State = state;
            }

            public LinkKey Key { get; }
            public CommunicationLinkState State { get; }
        }
    }
}

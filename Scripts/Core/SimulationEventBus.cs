using System;
using System.Collections.Generic;

namespace GeoSim.Core
{
    /// <summary>
    /// Queues typed events and dispatches a deterministic FIFO batch at tick boundaries.
    /// </summary>
    public sealed class SimulationEventBus
    {
        private readonly Queue<ISimulationEvent> _pendingEvents = new Queue<ISimulationEvent>();
        private readonly List<Subscription> _subscriptions = new List<Subscription>();
        private readonly Queue<Action> _pendingMutations = new Queue<Action>();
        private readonly SimulationLogger _logger;
        private long _nextSubscriptionId;
        private bool _isDispatching;

        /// <summary>Initializes an event bus with its diagnostic logger.</summary>
        /// <param name="logger">Logger used for subscriber failures and reentrant dispatch.</param>
        public SimulationEventBus(SimulationLogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>Subscribes to events assignable to the requested event type.</summary>
        /// <typeparam name="TEvent">Event contract to receive.</typeparam>
        /// <param name="handler">Subscriber callback.</param>
        /// <returns>A token that removes the subscription.</returns>
        public SubscriptionToken Subscribe<TEvent>(Action<TEvent> handler)
            where TEvent : ISimulationEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            if (_nextSubscriptionId == long.MaxValue)
            {
                throw new OverflowException("Event subscription identifier space is exhausted.");
            }

            long id = ++_nextSubscriptionId;
            var subscription = new Subscription(
                id,
                typeof(TEvent),
                simulationEvent => handler((TEvent)simulationEvent));

            Mutate(() => _subscriptions.Add(subscription));
            return new SubscriptionToken(this, id);
        }

        /// <summary>Adds an event to the pending FIFO queue without invoking subscribers.</summary>
        /// <typeparam name="TEvent">Concrete event type.</typeparam>
        /// <param name="simulationEvent">Event to publish.</param>
        /// <exception cref="ArgumentNullException">The event is null.</exception>
        /// <exception cref="ArgumentException">The event metadata is invalid.</exception>
        public void Publish<TEvent>(TEvent simulationEvent)
            where TEvent : ISimulationEvent
        {
            if (ReferenceEquals(simulationEvent, null))
            {
                throw new ArgumentNullException(nameof(simulationEvent));
            }

            if (!simulationEvent.EventId.IsValid
                || simulationEvent.TickIndex < 0
                || double.IsNaN(simulationEvent.OccurredAtSeconds)
                || double.IsInfinity(simulationEvent.OccurredAtSeconds)
                || simulationEvent.OccurredAtSeconds < 0.0)
            {
                throw new ArgumentException("Event metadata must contain a valid ID and finite non-negative time.", nameof(simulationEvent));
            }

            _pendingEvents.Enqueue(simulationEvent);
        }

        /// <summary>Dispatches the FIFO batch that existed when dispatch began.</summary>
        /// <returns>The number of events in the dispatched batch.</returns>
        public int DispatchPending()
        {
            if (_isDispatching)
            {
                _logger.Log(
                    SimulationLogLevel.Warning,
                    SimulationLogCategory.EventError,
                    nameof(SimulationEventBus),
                    "event.dispatch.reentrant",
                    "Reentrant event dispatch was rejected.");
                return 0;
            }

            int batchSize = _pendingEvents.Count;
            if (batchSize == 0)
            {
                return 0;
            }

            _isDispatching = true;
            try
            {
                for (int eventIndex = 0; eventIndex < batchSize; eventIndex++)
                {
                    ISimulationEvent simulationEvent = _pendingEvents.Dequeue();
                    int subscriptionCount = _subscriptions.Count;
                    Type eventType = simulationEvent.GetType();
                    for (int index = 0; index < subscriptionCount; index++)
                    {
                        Subscription subscription = _subscriptions[index];
                        if (!subscription.EventType.IsAssignableFrom(eventType))
                        {
                            continue;
                        }

                        try
                        {
                            subscription.Handler(simulationEvent);
                        }
                        catch (Exception exception)
                        {
                            _logger.Log(
                                SimulationLogLevel.Error,
                                SimulationLogCategory.EventError,
                                nameof(SimulationEventBus),
                                "event.subscriber.failed",
                                "An event subscriber failed; dispatch continued.",
                                simulationEvent.PublisherId,
                                simulationEvent.EventId,
                                exception);
                        }
                    }
                }
            }
            finally
            {
                _isDispatching = false;
                ApplyPendingMutations();
            }

            return batchSize;
        }

        /// <summary>Removes all subscriptions and pending events.</summary>
        public void Clear()
        {
            Mutate(ClearCore);
        }

        internal void Unsubscribe(long subscriptionId)
        {
            Mutate(() => _subscriptions.RemoveAll(subscription => subscription.Id == subscriptionId));
        }

        private void Mutate(Action mutation)
        {
            if (_isDispatching)
            {
                _pendingMutations.Enqueue(mutation);
            }
            else
            {
                mutation();
            }
        }

        private void ApplyPendingMutations()
        {
            if (_pendingMutations.Count == 0)
            {
                return;
            }

            while (_pendingMutations.Count > 0)
            {
                _pendingMutations.Dequeue()();
            }
        }

        private void ClearCore()
        {
            _subscriptions.Clear();
            _pendingEvents.Clear();
            _pendingMutations.Clear();
        }

        private sealed class Subscription
        {
            public Subscription(long id, Type eventType, Action<ISimulationEvent> handler)
            {
                Id = id;
                EventType = eventType;
                Handler = handler;
            }

            public long Id { get; }
            public Type EventType { get; }
            public Action<ISimulationEvent> Handler { get; }
        }
    }
}

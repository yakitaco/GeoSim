using System;
using GeoSim.Core;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;

namespace GeoSim.Environment.Command
{
    /// <summary>Base metadata shared by game command and outcome events.</summary>
    public abstract class CommandSimulationEvent : ISimulationEvent
    {
        protected CommandSimulationEvent(SimulationEventId eventId, long tickIndex, double occurredAtSeconds, EntityId publisherId)
        {
            if (!eventId.IsValid || !publisherId.IsValid || tickIndex < 0
                || double.IsNaN(occurredAtSeconds) || double.IsInfinity(occurredAtSeconds) || occurredAtSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(eventId));
            }

            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            PublisherId = publisherId;
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }
        /// <inheritdoc />
        public long TickIndex { get; }
        /// <inheritdoc />
        public double OccurredAtSeconds { get; }
        /// <inheritdoc />
        public EntityId? PublisherId { get; }
    }

    /// <summary>Records a game Order creation or state transition.</summary>
    public sealed class OrderChangedEvent : CommandSimulationEvent
    {
        public OrderChangedEvent(SimulationEventId eventId, long tickIndex, double occurredAtSeconds, EntityId publisherId, EngagementOrderView order)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId)
        {
            Order = order ?? throw new ArgumentNullException(nameof(order));
        }

        /// <summary>Gets the immutable Order view after the transition.</summary>
        public EngagementOrderView Order { get; }
    }

    /// <summary>Records a Launcher status or inventory change.</summary>
    public sealed class LauncherStatusChangedEvent : CommandSimulationEvent
    {
        public LauncherStatusChangedEvent(SimulationEventId eventId, long tickIndex, double occurredAtSeconds, LauncherSummary launcher)
            : base(eventId, tickIndex, occurredAtSeconds, (launcher ?? throw new ArgumentNullException(nameof(launcher))).LauncherId)
        {
            Launcher = launcher;
        }

        /// <summary>Gets the immutable Launcher summary.</summary>
        public LauncherSummary Launcher { get; }
    }

    /// <summary>Records a fictional game inventory balance change.</summary>
    public sealed class LaunchInventoryChangedEvent : CommandSimulationEvent
    {
        public LaunchInventoryChangedEvent(SimulationEventId eventId, long tickIndex, double occurredAtSeconds, LauncherSummary launcher)
            : base(eventId, tickIndex, occurredAtSeconds, (launcher ?? throw new ArgumentNullException(nameof(launcher))).LauncherId)
        {
            Launcher = launcher;
        }

        /// <summary>Gets the immutable inventory and Launcher status summary.</summary>
        public LauncherSummary Launcher { get; }
    }

    /// <summary>Records one immutable game engagement result.</summary>
    public sealed class EngagementResultRecordedEvent : CommandSimulationEvent
    {
        public EngagementResultRecordedEvent(SimulationEventId eventId, long tickIndex, double occurredAtSeconds, EntityId publisherId, EngagementResult result)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId)
        {
            Result = result ?? throw new ArgumentNullException(nameof(result));
        }

        /// <summary>Gets the recorded immutable result.</summary>
        public EngagementResult Result { get; }
    }

    /// <summary>Records an interceptor presentation lifecycle change.</summary>
    public sealed class InterceptorMissionChangedEvent : CommandSimulationEvent
    {
        public InterceptorMissionChangedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId publisherId,
            EngagementOrderId orderId,
            EntityId interceptorId,
            InterceptorMissionState state)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId)
        {
            if (!orderId.IsValid || !interceptorId.IsValid || !Enum.IsDefined(typeof(InterceptorMissionState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(orderId));
            }

            OrderId = orderId;
            InterceptorId = interceptorId;
            State = state;
        }

        /// <summary>Gets the owning Order identifier.</summary>
        public EngagementOrderId OrderId { get; }
        /// <summary>Gets the presentation Entity identifier.</summary>
        public EntityId InterceptorId { get; }
        /// <summary>Gets the presentation lifecycle state.</summary>
        public InterceptorMissionState State { get; }
    }
}

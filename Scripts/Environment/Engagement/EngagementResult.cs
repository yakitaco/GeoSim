using System;
using GeoSim.Environment.Command;
using GeoSim.Environment.Tracking;
using GeoSim.Core;

namespace GeoSim.Environment.Engagement
{
    /// <summary>Stores one immutable game outcome without target truth or geometry.</summary>
    public sealed class EngagementResult
    {
        public EngagementResult(
            EngagementOrderId orderId,
            TrackId trackId,
            EntityId launcherId,
            EngagementResultKind kind,
            EngagementResultReason reason,
            long resolvedAtTick,
            double resolvedAtSeconds,
            int ruleVersion,
            string randomStreamKey,
            double? randomDraw)
        {
            if (!orderId.IsValid || !trackId.IsValid || !launcherId.IsValid)
            {
                throw new ArgumentException("Valid Order, Track, and Launcher identifiers are required.");
            }

            if (!Enum.IsDefined(typeof(EngagementResultKind), kind)
                || !Enum.IsDefined(typeof(EngagementResultReason), reason)
                || resolvedAtTick < 0
                || !IsFiniteNonNegative(resolvedAtSeconds)
                || ruleVersion < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            if (randomDraw.HasValue
                && (double.IsNaN(randomDraw.Value) || double.IsInfinity(randomDraw.Value)
                    || randomDraw.Value < 0.0 || randomDraw.Value >= 1.0))
            {
                throw new ArgumentOutOfRangeException(nameof(randomDraw));
            }

            OrderId = orderId;
            TrackId = trackId;
            LauncherId = launcherId;
            Kind = kind;
            Reason = reason;
            ResolvedAtTick = resolvedAtTick;
            ResolvedAtSeconds = resolvedAtSeconds;
            RuleVersion = ruleVersion;
            RandomStreamKey = randomStreamKey ?? string.Empty;
            RandomDraw = randomDraw;
        }

        /// <summary>Gets the unique result key.</summary>
        public EngagementOrderId OrderId { get; }
        /// <summary>Gets the estimate record identifier used by the Order.</summary>
        public TrackId TrackId { get; }
        /// <summary>Gets the assigned Launcher identifier.</summary>
        public EntityId LauncherId { get; }
        /// <summary>Gets the abstract game outcome.</summary>
        public EngagementResultKind Kind { get; }
        /// <summary>Gets the stable outcome reason.</summary>
        public EngagementResultReason Reason { get; }
        /// <summary>Gets the resolved tick.</summary>
        public long ResolvedAtTick { get; }
        /// <summary>Gets the resolved simulation time in seconds.</summary>
        public double ResolvedAtSeconds { get; }
        /// <summary>Gets the configuration schema used for the result.</summary>
        public int RuleVersion { get; }
        /// <summary>Gets the deterministic stream key used for the result.</summary>
        public string RandomStreamKey { get; }
        /// <summary>Gets the optional draw used for a completed game rule.</summary>
        public double? RandomDraw { get; }

        private static bool IsFiniteNonNegative(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0.0;
        }
    }

    /// <summary>Defines supported abstract game outcomes.</summary>
    public enum EngagementResultKind
    {
        Success,
        Failure,
        Cancelled,
        Expired,
        Indeterminate
    }

    /// <summary>Defines stable reasons for game outcomes.</summary>
    public enum EngagementResultReason
    {
        GameRuleSuccess,
        GameRuleFailure,
        PlayerCancelled,
        ScenarioCancelled,
        OrderTimeout,
        MissionTimeout,
        PresentationFailure,
        TrackUnavailable,
        LauncherUnavailable,
        ScenarioOverride,
        ResolverInputInvalid
    }
}

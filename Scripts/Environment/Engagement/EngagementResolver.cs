using System;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Environment.Command;
using GeoSim.Environment.Launcher;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Engagement
{
    /// <summary>Resolves completed presentation missions through bounded fictional game rules.</summary>
    public sealed class EngagementResolver
    {
        public const string RandomStreamKey = "game.engagement";
        private readonly GameRuleConfig _rules;
        private readonly int _ruleVersion;
        private readonly IRandomStream _random;
        private readonly IScenarioEngagementOutcomeProvider _scenarioOverrides;

        /// <summary>Initializes the resolver with immutable rules and a purpose-specific random stream.</summary>
        public EngagementResolver(
            GameRuleConfig rules,
            int ruleVersion,
            IRandomStream random,
            IScenarioEngagementOutcomeProvider scenarioOverrides = null)
        {
            _rules = (rules ?? throw new ArgumentNullException(nameof(rules))).Copy();
            if (ruleVersion < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(ruleVersion));
            }

            _ruleVersion = ruleVersion;
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _scenarioOverrides = scenarioOverrides;
        }

        /// <summary>Creates one immutable result using no target truth or geometry.</summary>
        public EngagementResult Resolve(EngagementResolutionInput input, long tickIndex, double simulationTimeSeconds)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (tickIndex < 0 || double.IsNaN(simulationTimeSeconds)
                || double.IsInfinity(simulationTimeSeconds) || simulationTimeSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickIndex));
            }

            EngagementOrder order = input.Order;
            if (input.MissionSignal.Kind == EngagementMissionSignalKind.Cancelled)
            {
                return Create(order, EngagementResultKind.Cancelled, input.MissionSignal.Reason, tickIndex, simulationTimeSeconds, null);
            }

            if (input.MissionSignal.Kind == EngagementMissionSignalKind.TimedOut)
            {
                EngagementResultReason timeoutReason = input.MissionSignal.Reason == EngagementResultReason.OrderTimeout
                    ? EngagementResultReason.OrderTimeout
                    : EngagementResultReason.MissionTimeout;
                return Create(order, EngagementResultKind.Expired, timeoutReason, tickIndex, simulationTimeSeconds, null);
            }

            if (input.MissionSignal.Kind == EngagementMissionSignalKind.Failed)
            {
                return Create(order, EngagementResultKind.Indeterminate, EngagementResultReason.PresentationFailure, tickIndex, simulationTimeSeconds, null);
            }

            if (!input.LaunchCommitted)
            {
                return Create(order, EngagementResultKind.Indeterminate, EngagementResultReason.ResolverInputInvalid, tickIndex, simulationTimeSeconds, null);
            }

            if (input.StatusAtLaunch != LauncherStatus.Ready)
            {
                return Create(order, EngagementResultKind.Indeterminate, EngagementResultReason.LauncherUnavailable, tickIndex, simulationTimeSeconds, null);
            }

            if (input.Track == null
                || input.Track.TrackId != order.TrackId
                || input.Track.Status == TrackStatus.Closed
                || input.Track.IsStale)
            {
                return Create(order, EngagementResultKind.Indeterminate, EngagementResultReason.TrackUnavailable, tickIndex, simulationTimeSeconds, null);
            }

            if (_rules.ScenarioOverrideEnabled
                && _scenarioOverrides != null
                && _scenarioOverrides.TryConsumeOverride(order.OrderId, out ScenarioOutcomeOverride outcome)
                && outcome != null
                && Enum.IsDefined(typeof(ScenarioOutcomeKind), outcome.Kind))
            {
                EngagementResultKind overrideKind = ConvertKind(outcome.Kind);
                return Create(order, overrideKind, EngagementResultReason.ScenarioOverride, tickIndex, simulationTimeSeconds, null);
            }

            double probability = _rules.BaseSuccessProbability
                + _rules.ConfidenceWeight * (input.Track.Confidence - 0.5)
                + _rules.ScenarioAdjustment;
            probability = Math.Max(0.0, Math.Min(1.0, probability));
            double draw = _random.NextUnitDouble();
            EngagementResultKind kind = draw < probability
                ? EngagementResultKind.Success
                : EngagementResultKind.Failure;
            EngagementResultReason reason = kind == EngagementResultKind.Success
                ? EngagementResultReason.GameRuleSuccess
                : EngagementResultReason.GameRuleFailure;
            return Create(order, kind, reason, tickIndex, simulationTimeSeconds, draw);
        }

        private EngagementResult Create(
            EngagementOrder order,
            EngagementResultKind kind,
            EngagementResultReason reason,
            long tickIndex,
            double simulationTimeSeconds,
            double? randomDraw)
        {
            return new EngagementResult(
                order.OrderId,
                order.TrackId,
                order.LauncherId,
                kind,
                reason,
                tickIndex,
                simulationTimeSeconds,
                _ruleVersion,
                RandomStreamKey,
                randomDraw);
        }

        private static EngagementResultKind ConvertKind(ScenarioOutcomeKind kind)
        {
            switch (kind)
            {
                case ScenarioOutcomeKind.Success: return EngagementResultKind.Success;
                case ScenarioOutcomeKind.Failure: return EngagementResultKind.Failure;
                case ScenarioOutcomeKind.Indeterminate: return EngagementResultKind.Indeterminate;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }
}

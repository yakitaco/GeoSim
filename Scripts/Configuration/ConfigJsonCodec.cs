using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GeoSim.Geography;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Reads and writes the configuration JSON schema without external packages.
    /// </summary>
    public sealed class ConfigJsonCodec : IConfigJsonCodec
    {
        private readonly GeoSimDefaultConfig _defaults;

        /// <summary>Initializes the codec.</summary>
        /// <param name="defaults">Factory used to fill omitted values.</param>
        public ConfigJsonCodec(GeoSimDefaultConfig defaults)
        {
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
        }

        /// <inheritdoc />
        public GeoSimConfig Deserialize(string jsonText, out IReadOnlyList<string> unknownKeys)
        {
            ConfigDecodeResult result = DeserializeDetailed(jsonText);
            unknownKeys = result.UnknownKeys;
            return result.Config;
        }

        /// <inheritdoc />
        public string Serialize(GeoSimConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (config.General == null
                || config.Simulation == null
                || config.Geography == null
                || config.Geography.ReferenceOrigin == null
                || config.Rendering == null
                || config.Tracking == null
                || config.Communication == null)
            {
                throw new ArgumentException("All configuration sections and the reference origin are required.", nameof(config));
            }

            var builder = new StringBuilder(1024);
            builder.Append("{\"schemaVersion\":");
            builder.Append(config.SchemaVersion.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"general\":{\"masterSeed\":\"");
            builder.Append(config.General.MasterSeed.ToString("X16", CultureInfo.InvariantCulture));
            builder.Append("\",\"minimumLogLevel\":");
            AppendJsonString(builder, config.General.MinimumLogLevel);
            builder.Append("},\"simulation\":{\"fixedTickSeconds\":");
            AppendNumber(builder, config.Simulation.FixedTickSeconds);
            builder.Append(",\"initialTimeScale\":");
            AppendNumber(builder, config.Simulation.InitialTimeScale);
            builder.Append(",\"minimumTimeScale\":");
            AppendNumber(builder, config.Simulation.MinimumTimeScale);
            builder.Append(",\"maximumTimeScale\":");
            AppendNumber(builder, config.Simulation.MaximumTimeScale);
            builder.Append(",\"maximumTicksPerFrame\":");
            builder.Append(config.Simulation.MaximumTicksPerFrame.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"startPaused\":");
            builder.Append(config.Simulation.StartPaused ? "true" : "false");
            builder.Append("},\"geography\":{\"referenceOrigin\":{\"latitudeDegrees\":");
            AppendNumber(builder, config.Geography.ReferenceOrigin.LatitudeDegrees);
            builder.Append(",\"longitudeDegrees\":");
            AppendNumber(builder, config.Geography.ReferenceOrigin.LongitudeDegrees);
            builder.Append(",\"ellipsoidalHeightMeters\":");
            AppendNumber(builder, config.Geography.ReferenceOrigin.EllipsoidalHeightMeters);
            builder.Append("}},\"rendering\":{\"metersPerUnityUnit\":");
            AppendNumber(builder, config.Rendering.MetersPerUnityUnit);
            builder.Append(",\"createCameraIfMissing\":");
            builder.Append(config.Rendering.CreateCameraIfMissing ? "true" : "false");
            builder.Append(",\"createDirectionalLightIfMissing\":");
            builder.Append(config.Rendering.CreateDirectionalLightIfMissing ? "true" : "false");
            builder.Append(",\"createBootstrapFloor\":");
            builder.Append(config.Rendering.CreateBootstrapFloor ? "true" : "false");
            builder.Append(",\"bootstrapFloorSizeMeters\":");
            AppendNumber(builder, config.Rendering.BootstrapFloorSizeMeters);
            builder.Append('}');
            if (config.Terrain != null)
            {
                builder.Append(",\"terrain\":");
                AppendTerrain(builder, config.Terrain);
            }

            if (config.EntityDefaults != null)
            {
                builder.Append(",\"entityDefaults\":");
                AppendEntityDefaults(builder, config.EntityDefaults);
            }

            if (config.Scenario != null)
            {
                builder.Append(",\"scenario\":{\"enabled\":");
                builder.Append(config.Scenario.Enabled ? "true" : "false");
                builder.Append(",\"selectedScenarioId\":");
                if (config.Scenario.SelectedScenarioId == null)
                {
                    builder.Append("null");
                }
                else
                {
                    AppendJsonString(builder, config.Scenario.SelectedScenarioId);
                }

                builder.Append(",\"maximumScheduledEvents\":");
                builder.Append(config.Scenario.MaximumScheduledEvents.ToString(CultureInfo.InvariantCulture));
                builder.Append(",\"maximumDurationTicks\":");
                builder.Append(config.Scenario.MaximumDurationTicks.ToString(CultureInfo.InvariantCulture));
                builder.Append('}');
            }

            if (config.Movement != null)
            {
                builder.Append(",\"movement\":{\"defaultPlaybackSpeedScale\":");
                AppendNumber(builder, config.Movement.DefaultPlaybackSpeedScale);
                builder.Append(",\"minimumPlaybackSpeedScale\":");
                AppendNumber(builder, config.Movement.MinimumPlaybackSpeedScale);
                builder.Append(",\"maximumPlaybackSpeedScale\":");
                AppendNumber(builder, config.Movement.MaximumPlaybackSpeedScale);
                builder.Append(",\"maximumWaypointsPerProfile\":");
                builder.Append(config.Movement.MaximumWaypointsPerProfile.ToString(CultureInfo.InvariantCulture));
                builder.Append(",\"maximumProfileDurationTicks\":");
                builder.Append(config.Movement.MaximumProfileDurationTicks.ToString(CultureInfo.InvariantCulture));
                builder.Append('}');
            }

            if (config.Sensors != null)
            {
                builder.Append(",\"sensors\":");
                AppendSensors(builder, config.Sensors);
            }

            builder.Append(",\"tracking\":");
            AppendTracking(builder, config.Tracking);
            builder.Append(",\"communication\":");
            AppendCommunication(builder, config.Communication);
            if (config.Command != null)
            {
                builder.Append(",\"command\":");
                AppendCommand(builder, config.Command);
            }

            if (config.Launcher != null)
            {
                builder.Append(",\"launcher\":");
                AppendLauncher(builder, config.Launcher);
            }

            if (config.Mission != null)
            {
                builder.Append(",\"mission\":");
                AppendMission(builder, config.Mission);
            }

            if (config.GameRule != null)
            {
                builder.Append(",\"gameRule\":");
                AppendGameRule(builder, config.GameRule);
            }

            builder.Append('}');
            return builder.ToString();
        }

        internal ConfigDecodeResult DeserializeDetailed(string jsonText)
        {
            if (jsonText == null)
            {
                throw new ArgumentNullException(nameof(jsonText));
            }

            JsonNode root = new JsonParser(jsonText).Parse();
            if (root.Kind != JsonKind.Object)
            {
                throw new FormatException("The configuration root must be a JSON object.");
            }

            GeoSimConfig config = _defaults.CreateDefaults();
            var issues = new List<ConfigIssue>();
            var unknownKeys = new List<string>();
            CollectUnknown(root, string.Empty, RootKeys, unknownKeys, issues);

            JsonNode schemaNode;
            if (root.ObjectValue.TryGetValue("schemaVersion", out schemaNode))
            {
                int schemaVersion;
                if (TryReadInt(schemaNode, out schemaVersion))
                {
                    config.SchemaVersion = schemaVersion;
                }
                else
                {
                    issues.Add(Issue("schemaVersion", "config.value.invalidType", "Schema version must be an integer."));
                }
            }
            else
            {
                issues.Add(Issue("schemaVersion", "config.value.missing", "Schema version was replaced with its default."));
            }

            config.General = ReadGeneral(root, config.General, issues);
            config.Simulation = ReadSimulation(root, config.Simulation, issues);
            config.Geography = ReadGeography(root, config.Geography, issues);
            config.Rendering = ReadRendering(root, config.Rendering, issues);
            config.Terrain = ReadTerrain(root, config.Terrain, config.Geography.ReferenceOrigin, issues);
            config.EntityDefaults = ReadEntityDefaults(root, config.EntityDefaults, issues);
            config.Scenario = ReadScenario(root, config.Scenario, issues);
            config.Movement = ReadMovement(root, config.Movement, issues);
            config.Sensors = ReadSensors(root, config.Sensors, issues);
            config.Tracking = ReadTracking(root, config.Tracking, issues);
            config.Communication = ReadCommunication(root, config.Communication, issues);
            config.Command = ReadCommand(root, config.Command, issues);
            config.Launcher = ReadLauncher(root, config.Launcher, issues);
            config.Mission = ReadMission(root, config.Mission, issues);
            config.GameRule = ReadGameRule(root, config.GameRule, issues);
            return new ConfigDecodeResult(config, unknownKeys.AsReadOnly(), issues.AsReadOnly());
        }

        private static CommandConfig ReadCommand(JsonNode root, CommandConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("command", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("command", "config.section.invalid", "The command section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "command", CommandKeys, null, issues);
            return new CommandConfig
            {
                FacilityInstanceKey = ReadNullableString(section, "facilityInstanceKey", "command.facilityInstanceKey", defaults.FacilityInstanceKey, issues),
                AllowStaleTrackOrder = ReadBoolean(section, "allowStaleTrackOrder", "command.allowStaleTrackOrder", defaults.AllowStaleTrackOrder, issues),
                MinimumTrackConfidence = ReadDouble(section, "minimumTrackConfidence", "command.minimumTrackConfidence", defaults.MinimumTrackConfidence, issues),
                RequireCurrentTrackVersion = ReadBoolean(section, "requireCurrentTrackVersion", "command.requireCurrentTrackVersion", defaults.RequireCurrentTrackVersion, issues),
                OrderTimeoutTicks = ReadInt(section, "orderTimeoutTicks", "command.orderTimeoutTicks", defaults.OrderTimeoutTicks, issues),
                RequestQueueCapacity = ReadInt(section, "requestQueueCapacity", "command.requestQueueCapacity", defaults.RequestQueueCapacity, issues),
                ActiveOrderCapacity = ReadInt(section, "activeOrderCapacity", "command.activeOrderCapacity", defaults.ActiveOrderCapacity, issues),
                OrderHistoryCapacity = ReadInt(section, "orderHistoryCapacity", "command.orderHistoryCapacity", defaults.OrderHistoryCapacity, issues),
                ResultHistoryCapacity = ReadInt(section, "resultHistoryCapacity", "command.resultHistoryCapacity", defaults.ResultHistoryCapacity, issues),
                RequestDedupCapacity = ReadInt(section, "requestDedupCapacity", "command.requestDedupCapacity", defaults.RequestDedupCapacity, issues),
                RequestDedupRetentionTicks = ReadInt(section, "requestDedupRetentionTicks", "command.requestDedupRetentionTicks", defaults.RequestDedupRetentionTicks, issues)
            };
        }

        private static LauncherConfig ReadLauncher(JsonNode root, LauncherConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("launcher", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("launcher", "config.section.invalid", "The launcher section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "launcher", LauncherKeys, null, issues);
            return new LauncherConfig
            {
                InterceptorDefinitionId = ReadNullableString(section, "interceptorDefinitionId", "launcher.interceptorDefinitionId", defaults.InterceptorDefinitionId, issues),
                InitialInventory = ReadInt(section, "initialInventory", "launcher.initialInventory", defaults.InitialInventory, issues),
                MaximumInventory = ReadInt(section, "maximumInventory", "launcher.maximumInventory", defaults.MaximumInventory, issues),
                AutoRefillEnabled = ReadBoolean(section, "autoRefillEnabled", "launcher.autoRefillEnabled", defaults.AutoRefillEnabled, issues),
                RefillAmount = ReadInt(section, "refillAmount", "launcher.refillAmount", defaults.RefillAmount, issues),
                RefillDelayTicks = ReadInt(section, "refillDelayTicks", "launcher.refillDelayTicks", defaults.RefillDelayTicks, issues),
                ProfileByInstanceKey = ReadLauncherProfiles(section, defaults.ProfileByInstanceKey, issues)
            };
        }

        private static List<LauncherProfileConfig> ReadLauncherProfiles(
            JsonNode launcher,
            IList<LauncherProfileConfig> defaults,
            IList<ConfigIssue> issues)
        {
            JsonNode array;
            if (!launcher.ObjectValue.TryGetValue("profileByInstanceKey", out array))
            {
                issues.Add(Issue("launcher.profileByInstanceKey", "config.value.missing", "Launcher profile bindings were replaced with their default."));
                return CopyLauncherProfiles(defaults);
            }

            if (array.Kind != JsonKind.Array)
            {
                issues.Add(Issue("launcher.profileByInstanceKey", "config.value.invalidType", "Launcher profile bindings must be an array and were replaced with their default."));
                return CopyLauncherProfiles(defaults);
            }

            var profiles = new List<LauncherProfileConfig>();
            for (int index = 0; index < array.ArrayValue.Count; index++)
            {
                JsonNode profile = array.ArrayValue[index];
                string path = "launcher.profileByInstanceKey[" + index + "]";
                if (profile.Kind != JsonKind.Object)
                {
                    issues.Add(Issue(path, "config.value.invalidType", "Each Launcher profile binding must be an object."));
                    return CopyLauncherProfiles(defaults);
                }

                CollectUnknown(profile, path, LauncherProfileKeys, null, issues);
                profiles.Add(new LauncherProfileConfig
                {
                    InstanceKey = ReadString(profile, "instanceKey", path + ".instanceKey", string.Empty, issues),
                    ProfileId = ReadString(profile, "profileId", path + ".profileId", string.Empty, issues)
                });
            }

            return profiles;
        }

        private static List<LauncherProfileConfig> CopyLauncherProfiles(IList<LauncherProfileConfig> profiles)
        {
            var result = new List<LauncherProfileConfig>();
            if (profiles != null)
            {
                foreach (LauncherProfileConfig profile in profiles)
                {
                    result.Add(profile == null ? null : profile.Copy());
                }
            }

            return result;
        }

        private static MissionConfig ReadMission(JsonNode root, MissionConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("mission", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("mission", "config.section.invalid", "The mission section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "mission", MissionKeys, null, issues);
            return new MissionConfig
            {
                TimeoutTicks = ReadInt(section, "timeoutTicks", "mission.timeoutTicks", defaults.TimeoutTicks, issues),
                CancelIfTrackStalesBeforeLaunch = ReadBoolean(section, "cancelIfTrackStalesBeforeLaunch", "mission.cancelIfTrackStalesBeforeLaunch", defaults.CancelIfTrackStalesBeforeLaunch, issues)
            };
        }

        private static GameRuleConfig ReadGameRule(JsonNode root, GameRuleConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("gameRule", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("gameRule", "config.section.invalid", "The gameRule section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "gameRule", GameRuleKeys, null, issues);
            return new GameRuleConfig
            {
                BaseSuccessProbability = ReadDouble(section, "baseSuccessProbability", "gameRule.baseSuccessProbability", defaults.BaseSuccessProbability, issues),
                ConfidenceWeight = ReadDouble(section, "confidenceWeight", "gameRule.confidenceWeight", defaults.ConfidenceWeight, issues),
                ScenarioAdjustment = ReadDouble(section, "scenarioAdjustment", "gameRule.scenarioAdjustment", defaults.ScenarioAdjustment, issues),
                ScenarioOverrideEnabled = ReadBoolean(section, "scenarioOverrideEnabled", "gameRule.scenarioOverrideEnabled", defaults.ScenarioOverrideEnabled, issues)
            };
        }

        private static ScenarioConfig ReadScenario(JsonNode root, ScenarioConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("scenario", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("scenario", "config.section.invalid", "The scenario section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "scenario", ScenarioKeys, null, issues);
            return new ScenarioConfig
            {
                Enabled = ReadBoolean(section, "enabled", "scenario.enabled", defaults.Enabled, issues),
                SelectedScenarioId = ReadNullableString(section, "selectedScenarioId", "scenario.selectedScenarioId", defaults.SelectedScenarioId, issues),
                MaximumScheduledEvents = ReadInt(section, "maximumScheduledEvents", "scenario.maximumScheduledEvents", defaults.MaximumScheduledEvents, issues),
                MaximumDurationTicks = ReadLong(section, "maximumDurationTicks", "scenario.maximumDurationTicks", defaults.MaximumDurationTicks, issues)
            };
        }

        private static MovementConfig ReadMovement(JsonNode root, MovementConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("movement", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("movement", "config.section.invalid", "The movement section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "movement", MovementKeys, null, issues);
            return new MovementConfig
            {
                DefaultPlaybackSpeedScale = ReadDouble(section, "defaultPlaybackSpeedScale", "movement.defaultPlaybackSpeedScale", defaults.DefaultPlaybackSpeedScale, issues),
                MinimumPlaybackSpeedScale = ReadDouble(section, "minimumPlaybackSpeedScale", "movement.minimumPlaybackSpeedScale", defaults.MinimumPlaybackSpeedScale, issues),
                MaximumPlaybackSpeedScale = ReadDouble(section, "maximumPlaybackSpeedScale", "movement.maximumPlaybackSpeedScale", defaults.MaximumPlaybackSpeedScale, issues),
                MaximumWaypointsPerProfile = ReadInt(section, "maximumWaypointsPerProfile", "movement.maximumWaypointsPerProfile", defaults.MaximumWaypointsPerProfile, issues),
                MaximumProfileDurationTicks = ReadLong(section, "maximumProfileDurationTicks", "movement.maximumProfileDurationTicks", defaults.MaximumProfileDurationTicks, issues)
            };
        }

        private static TrackingConfig ReadTracking(JsonNode root, TrackingConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("tracking", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("tracking", "config.section.invalid", "The tracking section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "tracking", TrackingKeys, null, issues);
            return new TrackingConfig
            {
                AssociationDistanceMeters = ReadDouble(section, "associationDistanceMeters", "tracking.associationDistanceMeters", defaults.AssociationDistanceMeters, issues),
                AssociationMaximumAgeTicks = ReadInt(section, "associationMaximumAgeTicks", "tracking.associationMaximumAgeTicks", defaults.AssociationMaximumAgeTicks, issues),
                ActivationObservationCount = ReadInt(section, "activationObservationCount", "tracking.activationObservationCount", defaults.ActivationObservationCount, issues),
                ActivationWindowTicks = ReadInt(section, "activationWindowTicks", "tracking.activationWindowTicks", defaults.ActivationWindowTicks, issues),
                CoastAfterTicks = ReadInt(section, "coastAfterTicks", "tracking.coastAfterTicks", defaults.CoastAfterTicks, issues),
                LostAfterTicks = ReadInt(section, "lostAfterTicks", "tracking.lostAfterTicks", defaults.LostAfterTicks, issues),
                ReacquireWindowTicks = ReadInt(section, "reacquireWindowTicks", "tracking.reacquireWindowTicks", defaults.ReacquireWindowTicks, issues),
                ArchiveAfterTicks = ReadInt(section, "archiveAfterTicks", "tracking.archiveAfterTicks", defaults.ArchiveAfterTicks, issues),
                ClosedRetentionTicks = ReadInt(section, "closedRetentionTicks", "tracking.closedRetentionTicks", defaults.ClosedRetentionTicks, issues),
                SmoothingAlpha = ReadDouble(section, "smoothingAlpha", "tracking.smoothingAlpha", defaults.SmoothingAlpha, issues),
                MotionChangeThresholdMeters = ReadDouble(section, "motionChangeThresholdMeters", "tracking.motionChangeThresholdMeters", defaults.MotionChangeThresholdMeters, issues),
                ConfidenceGain = ReadDouble(section, "confidenceGain", "tracking.confidenceGain", defaults.ConfidenceGain, issues),
                ConfidenceDecayPerTick = ReadDouble(section, "confidenceDecayPerTick", "tracking.confidenceDecayPerTick", defaults.ConfidenceDecayPerTick, issues),
                LostConfidenceMaximum = ReadDouble(section, "lostConfidenceMaximum", "tracking.lostConfidenceMaximum", defaults.LostConfidenceMaximum, issues),
                MeasurementUncertaintyFloorMeters = ReadDouble(section, "measurementUncertaintyFloorMeters", "tracking.measurementUncertaintyFloorMeters", defaults.MeasurementUncertaintyFloorMeters, issues),
                UncertaintyGrowthMetersPerTick = ReadDouble(section, "uncertaintyGrowthMetersPerTick", "tracking.uncertaintyGrowthMetersPerTick", defaults.UncertaintyGrowthMetersPerTick, issues),
                UncertaintyMaximumMeters = ReadDouble(section, "uncertaintyMaximumMeters", "tracking.uncertaintyMaximumMeters", defaults.UncertaintyMaximumMeters, issues),
                ObservationBufferCapacity = ReadInt(section, "observationBufferCapacity", "tracking.observationBufferCapacity", defaults.ObservationBufferCapacity, issues),
                TotalObservationBufferCapacity = ReadInt(section, "totalObservationBufferCapacity", "tracking.totalObservationBufferCapacity", defaults.TotalObservationBufferCapacity, issues),
                ObservationInboxCapacity = ReadInt(section, "observationInboxCapacity", "tracking.observationInboxCapacity", defaults.ObservationInboxCapacity, issues),
                ObservationDedupCapacity = ReadInt(section, "observationDedupCapacity", "tracking.observationDedupCapacity", defaults.ObservationDedupCapacity, issues),
                ObservationDedupWindowTicks = ReadInt(section, "observationDedupWindowTicks", "tracking.observationDedupWindowTicks", defaults.ObservationDedupWindowTicks, issues),
                ObservationRetentionTicks = ReadInt(section, "observationRetentionTicks", "tracking.observationRetentionTicks", defaults.ObservationRetentionTicks, issues),
                GlobalTrackCapacity = ReadInt(section, "globalTrackCapacity", "tracking.globalTrackCapacity", defaults.GlobalTrackCapacity, issues)
            };
        }

        private static CommunicationConfig ReadCommunication(
            JsonNode root,
            CommunicationConfig defaults,
            IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("communication", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("communication", "config.section.invalid", "The communication section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "communication", CommunicationKeys, null, issues);
            string delayModeText = ReadString(
                section,
                "delayMode",
                "communication.delayMode",
                defaults.DelayMode.ToString(),
                issues);
            CommunicationDelayMode delayMode;
            if (!Enum.TryParse(delayModeText, false, out delayMode)
                || !Enum.IsDefined(typeof(CommunicationDelayMode), delayMode))
            {
                delayMode = (CommunicationDelayMode)(-1);
            }

            return new CommunicationConfig
            {
                DelayMode = delayMode,
                DefaultDelayTicks = ReadInt(section, "defaultDelayTicks", "communication.defaultDelayTicks", defaults.DefaultDelayTicks, issues),
                MinimumDelayTicks = ReadInt(section, "minimumDelayTicks", "communication.minimumDelayTicks", defaults.MinimumDelayTicks, issues),
                MaximumDelayTicks = ReadInt(section, "maximumDelayTicks", "communication.maximumDelayTicks", defaults.MaximumDelayTicks, issues),
                LossProbability = ReadDouble(section, "lossProbability", "communication.lossProbability", defaults.LossProbability, issues),
                DuplicateProbability = ReadDouble(section, "duplicateProbability", "communication.duplicateProbability", defaults.DuplicateProbability, issues),
                MessageTtlTicks = ReadInt(section, "messageTtlTicks", "communication.messageTtlTicks", defaults.MessageTtlTicks, issues),
                MaxQueuedTicks = ReadInt(section, "maxQueuedTicks", "communication.maxQueuedTicks", defaults.MaxQueuedTicks, issues),
                QueueCapacity = ReadInt(section, "queueCapacity", "communication.queueCapacity", defaults.QueueCapacity, issues),
                DeduplicationCapacity = ReadInt(section, "deduplicationCapacity", "communication.deduplicationCapacity", defaults.DeduplicationCapacity, issues),
                DeduplicationWindowTicks = ReadInt(section, "deduplicationWindowTicks", "communication.deduplicationWindowTicks", defaults.DeduplicationWindowTicks, issues),
                MaxMessageBytes = ReadInt(section, "maxMessageBytes", "communication.maxMessageBytes", defaults.MaxMessageBytes, issues),
                TrackReportPeriodTicks = ReadInt(section, "trackReportPeriodTicks", "communication.trackReportPeriodTicks", defaults.TrackReportPeriodTicks, issues),
                Links = ReadCommunicationLinks(section, defaults.Links, issues),
                StaleAfterTicks = ReadInt(section, "staleAfterTicks", "communication.staleAfterTicks", defaults.StaleAfterTicks, issues)
            };
        }

        private static List<CommunicationLinkConfig> ReadCommunicationLinks(
            JsonNode communication,
            IList<CommunicationLinkConfig> defaults,
            IList<ConfigIssue> issues)
        {
            JsonNode array;
            if (!communication.ObjectValue.TryGetValue("links", out array))
            {
                issues.Add(Issue("communication.links", "config.value.missing", "Communication links were replaced with their default."));
                return CopyCommunicationLinks(defaults);
            }

            if (array.Kind != JsonKind.Array)
            {
                issues.Add(Issue("communication.links", "config.value.invalidType", "Communication links must be an array and were replaced with their default."));
                return CopyCommunicationLinks(defaults);
            }

            var links = new List<CommunicationLinkConfig>();
            for (int index = 0; index < array.ArrayValue.Count; index++)
            {
                JsonNode link = array.ArrayValue[index];
                string path = "communication.links[" + index + "]";
                if (link.Kind != JsonKind.Object)
                {
                    issues.Add(Issue(path, "config.value.invalidType", "Each communication link must be an object."));
                    return CopyCommunicationLinks(defaults);
                }

                CollectUnknown(link, path, CommunicationLinkKeys, null, issues);
                string stateText = ReadString(link, "connectionState", path + ".connectionState", "Connected", issues);
                CommunicationConnectionState state;
                if (!Enum.TryParse(stateText, false, out state)
                    || !Enum.IsDefined(typeof(CommunicationConnectionState), state))
                {
                    state = (CommunicationConnectionState)(-1);
                }

                links.Add(new CommunicationLinkConfig
                {
                    SourceFacilityInstanceKey = ReadString(link, "sourceFacilityInstanceKey", path + ".sourceFacilityInstanceKey", string.Empty, issues),
                    DestinationFacilityInstanceKey = ReadString(link, "destinationFacilityInstanceKey", path + ".destinationFacilityInstanceKey", string.Empty, issues),
                    ConnectionState = state
                });
            }

            return links;
        }

        private static List<CommunicationLinkConfig> CopyCommunicationLinks(IList<CommunicationLinkConfig> links)
        {
            var result = new List<CommunicationLinkConfig>();
            foreach (CommunicationLinkConfig link in links)
            {
                result.Add(link == null ? null : link.Copy());
            }

            return result;
        }

        private static SensorsConfig ReadSensors(JsonNode root, SensorsConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("sensors", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("sensors", "config.section.invalid", "The sensors section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "sensors", SensorsKeys, null, issues);
            JsonNode radar;
            if (!section.ObjectValue.TryGetValue("radar", out radar))
            {
                issues.Add(Issue("sensors.radar", "config.section.missing", "The radar section was replaced with defaults."));
                return defaults.Copy();
            }

            if (radar.Kind != JsonKind.Object)
            {
                issues.Add(Issue("sensors.radar", "config.section.invalid", "The radar section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(radar, "sensors.radar", RadarSensorKeys, null, issues);
            string triggerText = ReadString(
                radar,
                "queryTriggerInteraction",
                "sensors.radar.queryTriggerInteraction",
                defaults.Radar.QueryTriggerInteraction.ToString(),
                issues);
            SensorQueryTriggerInteraction triggerInteraction;
            if (!Enum.TryParse(triggerText, false, out triggerInteraction)
                || !Enum.IsDefined(typeof(SensorQueryTriggerInteraction), triggerInteraction))
            {
                triggerInteraction = (SensorQueryTriggerInteraction)(-1);
            }

            return new SensorsConfig
            {
                RadarInstances = ReadRadarSensorInstances(radar, defaults.RadarInstances, issues),
                Radar = new RadarSensorSettings
                {
                    ScanPeriodTicks = ReadInt(radar, "scanPeriodTicks", "sensors.radar.scanPeriodTicks", defaults.Radar.ScanPeriodTicks, issues),
                    RaysPerScan = ReadInt(radar, "raysPerScan", "sensors.radar.raysPerScan", defaults.Radar.RaysPerScan, issues),
                    MaxRangeMeters = ReadDouble(radar, "maxRangeMeters", "sensors.radar.maxRangeMeters", defaults.Radar.MaxRangeMeters, issues),
                    AzimuthHalfSpanDegrees = ReadDouble(radar, "azimuthHalfSpanDegrees", "sensors.radar.azimuthHalfSpanDegrees", defaults.Radar.AzimuthHalfSpanDegrees, issues),
                    ElevationMinDegrees = ReadDouble(radar, "elevationMinDegrees", "sensors.radar.elevationMinDegrees", defaults.Radar.ElevationMinDegrees, issues),
                    ElevationMaxDegrees = ReadDouble(radar, "elevationMaxDegrees", "sensors.radar.elevationMaxDegrees", defaults.Radar.ElevationMaxDegrees, issues),
                    QueryTriggerInteraction = triggerInteraction,
                    RangeErrorMaxMeters = ReadDouble(radar, "rangeErrorMaxMeters", "sensors.radar.rangeErrorMaxMeters", defaults.Radar.RangeErrorMaxMeters, issues),
                    BearingErrorMaxDegrees = ReadDouble(radar, "bearingErrorMaxDegrees", "sensors.radar.bearingErrorMaxDegrees", defaults.Radar.BearingErrorMaxDegrees, issues),
                    ElevationErrorMaxDegrees = ReadDouble(radar, "elevationErrorMaxDegrees", "sensors.radar.elevationErrorMaxDegrees", defaults.Radar.ElevationErrorMaxDegrees, issues),
                    DetectionFailureProbability = ReadDouble(radar, "detectionFailureProbability", "sensors.radar.detectionFailureProbability", defaults.Radar.DetectionFailureProbability, issues),
                    ProcessingDelayTicks = ReadInt(radar, "processingDelayTicks", "sensors.radar.processingDelayTicks", defaults.Radar.ProcessingDelayTicks, issues),
                    ConfidenceBase = ReadDouble(radar, "confidenceBase", "sensors.radar.confidenceBase", defaults.Radar.ConfidenceBase, issues),
                    RangeQualityScaleMeters = ReadDouble(radar, "rangeQualityScaleMeters", "sensors.radar.rangeQualityScaleMeters", defaults.Radar.RangeQualityScaleMeters, issues),
                    MaxPendingObservations = ReadInt(radar, "maxPendingObservations", "sensors.radar.maxPendingObservations", defaults.Radar.MaxPendingObservations, issues)
                }
            };
        }

        private static List<RadarSensorInstanceConfig> ReadRadarSensorInstances(
            JsonNode radar,
            IList<RadarSensorInstanceConfig> defaults,
            IList<ConfigIssue> issues)
        {
            JsonNode array;
            if (!radar.ObjectValue.TryGetValue("instances", out array))
            {
                issues.Add(Issue("sensors.radar.instances", "config.value.missing", "The sensor instance list was replaced with its default."));
                return CopyRadarSensorInstances(defaults);
            }

            if (array.Kind != JsonKind.Array)
            {
                issues.Add(Issue("sensors.radar.instances", "config.value.invalidType", "Sensor instances must be an array and were replaced with their default."));
                return CopyRadarSensorInstances(defaults);
            }

            var instances = new List<RadarSensorInstanceConfig>();
            for (int index = 0; index < array.ArrayValue.Count; index++)
            {
                JsonNode instance = array.ArrayValue[index];
                string path = "sensors.radar.instances[" + index + "]";
                if (instance.Kind != JsonKind.Object)
                {
                    issues.Add(Issue(path, "config.value.invalidType", "Each sensor instance must be an object."));
                    return CopyRadarSensorInstances(defaults);
                }

                CollectUnknown(instance, path, RadarSensorInstanceKeys, null, issues);
                instances.Add(new RadarSensorInstanceConfig
                {
                    Enabled = ReadBoolean(instance, "enabled", path + ".enabled", false, issues),
                    SensorId = ReadString(instance, "sensorId", path + ".sensorId", string.Empty, issues),
                    FacilityInstanceKey = ReadString(instance, "facilityInstanceKey", path + ".facilityInstanceKey", string.Empty, issues)
                });
            }

            return instances;
        }

        private static List<RadarSensorInstanceConfig> CopyRadarSensorInstances(
            IList<RadarSensorInstanceConfig> instances)
        {
            var result = new List<RadarSensorInstanceConfig>();
            foreach (RadarSensorInstanceConfig instance in instances)
            {
                result.Add(instance == null ? null : instance.Copy());
            }

            return result;
        }

        private static TerrainConfig ReadTerrain(
            JsonNode root,
            TerrainConfig defaults,
            GeoCoordinate referenceOrigin,
            IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("terrain", out section))
            {
                TerrainConfig absentDefaults = defaults.Copy();
                absentDefaults.Center = referenceOrigin;
                return absentDefaults;
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("terrain", "config.section.invalid", "The terrain section must be an object and was replaced with defaults."));
                TerrainConfig invalidDefaults = defaults.Copy();
                invalidDefaults.Center = referenceOrigin;
                return invalidDefaults;
            }

            CollectUnknown(section, "terrain", TerrainKeys, null, issues);
            return new TerrainConfig
            {
                Enabled = ReadBoolean(section, "enabled", "terrain.enabled", defaults.Enabled, issues),
                Center = ReadTerrainCenter(section, referenceOrigin, issues),
                WidthMeters = ReadDouble(section, "widthMeters", "terrain.widthMeters", defaults.WidthMeters, issues),
                DepthMeters = ReadDouble(section, "depthMeters", "terrain.depthMeters", defaults.DepthMeters, issues),
                SamplesEast = ReadInt(section, "samplesEast", "terrain.samplesEast", defaults.SamplesEast, issues),
                SamplesNorth = ReadInt(section, "samplesNorth", "terrain.samplesNorth", defaults.SamplesNorth, issues),
                BaseHeightOffsetMeters = ReadDouble(section, "baseHeightOffsetMeters", "terrain.baseHeightOffsetMeters", defaults.BaseHeightOffsetMeters, issues),
                Features = ReadFeatures(section, defaults.Features, issues),
                GeneratedFeatureCount = ReadInt(section, "generatedFeatureCount", "terrain.generatedFeatureCount", defaults.GeneratedFeatureCount, issues),
                MinimumFeatureRadiusMeters = ReadDouble(section, "minimumFeatureRadiusMeters", "terrain.minimumFeatureRadiusMeters", defaults.MinimumFeatureRadiusMeters, issues),
                MaximumFeatureRadiusMeters = ReadDouble(section, "maximumFeatureRadiusMeters", "terrain.maximumFeatureRadiusMeters", defaults.MaximumFeatureRadiusMeters, issues),
                MinimumFeatureAmplitudeMeters = ReadDouble(section, "minimumFeatureAmplitudeMeters", "terrain.minimumFeatureAmplitudeMeters", defaults.MinimumFeatureAmplitudeMeters, issues),
                MaximumFeatureAmplitudeMeters = ReadDouble(section, "maximumFeatureAmplitudeMeters", "terrain.maximumFeatureAmplitudeMeters", defaults.MaximumFeatureAmplitudeMeters, issues),
                MinimumShapeExponent = ReadDouble(section, "minimumShapeExponent", "terrain.minimumShapeExponent", defaults.MinimumShapeExponent, issues),
                MaximumShapeExponent = ReadDouble(section, "maximumShapeExponent", "terrain.maximumShapeExponent", defaults.MaximumShapeExponent, issues),
                ColliderEnabled = ReadBoolean(section, "colliderEnabled", "terrain.colliderEnabled", defaults.ColliderEnabled, issues),
                ColliderLayerName = ReadString(section, "colliderLayerName", "terrain.colliderLayerName", defaults.ColliderLayerName, issues),
                ContactLayerName = ReadString(section, "contactLayerName", "terrain.contactLayerName", defaults.ContactLayerName, issues),
                VisualOnlyLayerName = ReadString(section, "visualOnlyLayerName", "terrain.visualOnlyLayerName", defaults.VisualOnlyLayerName, issues)
            };
        }

        private static GeoCoordinate ReadTerrainCenter(
            JsonNode terrain,
            GeoCoordinate referenceOrigin,
            IList<ConfigIssue> issues)
        {
            JsonNode center;
            if (!terrain.ObjectValue.TryGetValue("center", out center))
            {
                return referenceOrigin;
            }

            if (center.Kind != JsonKind.Object)
            {
                issues.Add(Issue("terrain.center", "config.value.invalidType", "The terrain center was set to the geography reference origin."));
                return referenceOrigin;
            }

            CollectUnknown(center, "terrain.center", OriginKeys, null, issues);
            double latitude = ReadDouble(center, "latitudeDegrees", "terrain.center.latitudeDegrees", referenceOrigin.LatitudeDegrees, issues);
            double longitude = ReadDouble(center, "longitudeDegrees", "terrain.center.longitudeDegrees", referenceOrigin.LongitudeDegrees, issues);
            double height = ReadDouble(center, "ellipsoidalHeightMeters", "terrain.center.ellipsoidalHeightMeters", referenceOrigin.EllipsoidalHeightMeters, issues);
            try
            {
                return new GeoCoordinate(latitude, longitude, height);
            }
            catch (ArgumentException exception)
            {
                issues.Add(Issue("terrain.center", "config.value.outOfRange", exception.Message));
                return referenceOrigin;
            }
        }

        private static List<TerrainFeatureDefinition> ReadFeatures(
            JsonNode terrain,
            IList<TerrainFeatureDefinition> defaults,
            IList<ConfigIssue> issues)
        {
            JsonNode array;
            if (!terrain.ObjectValue.TryGetValue("features", out array))
            {
                issues.Add(Issue("terrain.features", "config.value.missing", "The value was replaced with its default."));
                return CopyFeatures(defaults);
            }

            if (array.Kind != JsonKind.Array)
            {
                issues.Add(Issue("terrain.features", "config.value.invalidType", "The value must be an array and was replaced with its default."));
                return CopyFeatures(defaults);
            }

            var features = new List<TerrainFeatureDefinition>();
            for (int index = 0; index < array.ArrayValue.Count; index++)
            {
                JsonNode featureNode = array.ArrayValue[index];
                string path = "terrain.features[" + index + "]";
                if (featureNode.Kind != JsonKind.Object)
                {
                    issues.Add(Issue(path, "config.value.invalidType", "Each terrain feature must be an object."));
                    return CopyFeatures(defaults);
                }

                CollectUnknown(featureNode, path, TerrainFeatureKeys, null, issues);
                string kindText = ReadString(featureNode, "kind", path + ".kind", string.Empty, issues);
                TerrainFeatureKind kind;
                if (!Enum.TryParse(kindText, false, out kind) || !Enum.IsDefined(typeof(TerrainFeatureKind), kind))
                {
                    issues.Add(Issue(path + ".kind", "config.value.invalid", "The terrain feature kind is unsupported."));
                    return CopyFeatures(defaults);
                }

                features.Add(new TerrainFeatureDefinition
                {
                    Kind = kind,
                    EastMeters = ReadDouble(featureNode, "eastMeters", path + ".eastMeters", 0.0, issues),
                    NorthMeters = ReadDouble(featureNode, "northMeters", path + ".northMeters", 0.0, issues),
                    RadiusMeters = ReadDouble(featureNode, "radiusMeters", path + ".radiusMeters", 0.0, issues),
                    AmplitudeMeters = ReadDouble(featureNode, "amplitudeMeters", path + ".amplitudeMeters", 0.0, issues),
                    ShapeExponent = ReadDouble(featureNode, "shapeExponent", path + ".shapeExponent", 0.0, issues)
                });
            }

            return features;
        }

        private static List<TerrainFeatureDefinition> CopyFeatures(IList<TerrainFeatureDefinition> features)
        {
            var result = new List<TerrainFeatureDefinition>();
            foreach (TerrainFeatureDefinition feature in features)
            {
                result.Add(feature == null ? null : feature.Copy());
            }

            return result;
        }

        private static EntityDefaultsConfig ReadEntityDefaults(
            JsonNode root,
            EntityDefaultsConfig defaults,
            IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue("entityDefaults", out section))
            {
                return defaults.Copy();
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue("entityDefaults", "config.section.invalid", "The entity defaults section must be an object and was replaced with defaults."));
                return defaults.Copy();
            }

            CollectUnknown(section, "entityDefaults", EntityDefaultsKeys, null, issues);
            JsonNode threat = ReadNestedSection(section, "threat", "entityDefaults.threat", ThreatDisplayKeys, issues);
            JsonNode interceptor = ReadNestedSection(section, "interceptor", "entityDefaults.interceptor", ThreatDisplayKeys, issues);
            JsonNode facility = ReadNestedSection(section, "facility", "entityDefaults.facility", FacilityDefaultsKeys, issues);
            return new EntityDefaultsConfig
            {
                DefaultLifecycleState = ReadString(section, "defaultLifecycleState", "entityDefaults.defaultLifecycleState", defaults.DefaultLifecycleState, issues),
                Threat = threat == null
                    ? defaults.Threat.Copy()
                    : new EntityDisplayConfig
                    {
                        DisplayScale = ReadDouble(threat, "displayScale", "entityDefaults.threat.displayScale", defaults.Threat.DisplayScale, issues)
                    },
                Interceptor = interceptor == null
                    ? defaults.Interceptor.Copy()
                    : new EntityDisplayConfig
                    {
                        DisplayScale = ReadDouble(interceptor, "displayScale", "entityDefaults.interceptor.displayScale", defaults.Interceptor.DisplayScale, issues)
                    },
                Facility = facility == null
                    ? defaults.Facility.Copy()
                    : new FacilityDefaultsConfig
                    {
                        DisplayScale = ReadDouble(facility, "displayScale", "entityDefaults.facility.displayScale", defaults.Facility.DisplayScale, issues),
                        DefaultHeadingDegrees = ReadDouble(facility, "defaultHeadingDegrees", "entityDefaults.facility.defaultHeadingDegrees", defaults.Facility.DefaultHeadingDegrees, issues),
                        DefaultOperational = ReadBoolean(facility, "defaultOperational", "entityDefaults.facility.defaultOperational", defaults.Facility.DefaultOperational, issues)
                    },
                MaximumEntities = ReadInt(section, "maximumEntities", "entityDefaults.maximumEntities", defaults.MaximumEntities, issues)
            };
        }

        private static JsonNode ReadNestedSection(
            JsonNode parent,
            string key,
            string path,
            ISet<string> allowedKeys,
            IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!parent.ObjectValue.TryGetValue(key, out section))
            {
                issues.Add(Issue(path, "config.section.missing", "The section was replaced with defaults."));
                return null;
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue(path, "config.section.invalid", "The section must be an object and was replaced with defaults."));
                return null;
            }

            CollectUnknown(section, path, allowedKeys, null, issues);
            return section;
        }

        private static GeneralConfig ReadGeneral(JsonNode root, GeneralConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "general", "general", GeneralKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            ulong seed = defaults.MasterSeed;
            string seedText;
            if (TryReadString(section, "masterSeed", out seedText))
            {
                if (seedText.Length != 16 || !ulong.TryParse(seedText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out seed))
                {
                    issues.Add(Issue("general.masterSeed", "config.value.invalid", "Master seed must contain exactly 16 hexadecimal digits."));
                    seed = defaults.MasterSeed;
                }
            }
            else
            {
                AddMissingOrTypeIssue(section, "masterSeed", "general.masterSeed", "Master seed", issues);
            }

            string logLevel = defaults.MinimumLogLevel;
            if (!TryReadString(section, "minimumLogLevel", out logLevel))
            {
                AddMissingOrTypeIssue(section, "minimumLogLevel", "general.minimumLogLevel", "Minimum log level", issues);
                logLevel = defaults.MinimumLogLevel;
            }

            return new GeneralConfig { MasterSeed = seed, MinimumLogLevel = logLevel };
        }

        private static SimulationConfig ReadSimulation(JsonNode root, SimulationConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "simulation", "simulation", SimulationKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            var result = new SimulationConfig
            {
                FixedTickSeconds = ReadDouble(section, "fixedTickSeconds", "simulation.fixedTickSeconds", defaults.FixedTickSeconds, issues),
                InitialTimeScale = ReadDouble(section, "initialTimeScale", "simulation.initialTimeScale", defaults.InitialTimeScale, issues),
                MinimumTimeScale = ReadDouble(section, "minimumTimeScale", "simulation.minimumTimeScale", defaults.MinimumTimeScale, issues),
                MaximumTimeScale = ReadDouble(section, "maximumTimeScale", "simulation.maximumTimeScale", defaults.MaximumTimeScale, issues),
                MaximumTicksPerFrame = ReadInt(section, "maximumTicksPerFrame", "simulation.maximumTicksPerFrame", defaults.MaximumTicksPerFrame, issues),
                StartPaused = ReadBoolean(section, "startPaused", "simulation.startPaused", defaults.StartPaused, issues)
            };
            return result;
        }

        private static GeographyConfig ReadGeography(JsonNode root, GeographyConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "geography", "geography", GeographyKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            JsonNode origin;
            if (!section.ObjectValue.TryGetValue("referenceOrigin", out origin) || origin.Kind != JsonKind.Object)
            {
                issues.Add(Issue("geography.referenceOrigin", "config.value.invalid", "Reference origin was replaced with its default."));
                return defaults;
            }

            CollectUnknown(origin, "geography.referenceOrigin", OriginKeys, null, issues);
            double latitude = ReadDouble(origin, "latitudeDegrees", "geography.referenceOrigin.latitudeDegrees", defaults.ReferenceOrigin.LatitudeDegrees, issues);
            double longitude = ReadDouble(origin, "longitudeDegrees", "geography.referenceOrigin.longitudeDegrees", defaults.ReferenceOrigin.LongitudeDegrees, issues);
            double height = ReadDouble(origin, "ellipsoidalHeightMeters", "geography.referenceOrigin.ellipsoidalHeightMeters", defaults.ReferenceOrigin.EllipsoidalHeightMeters, issues);

            try
            {
                return new GeographyConfig { ReferenceOrigin = new GeoCoordinate(latitude, longitude, height) };
            }
            catch (ArgumentException exception)
            {
                issues.Add(Issue("geography.referenceOrigin", "config.value.outOfRange", exception.Message));
                return defaults;
            }
        }

        private static RenderingConfig ReadRendering(JsonNode root, RenderingConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "rendering", "rendering", RenderingKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            return new RenderingConfig
            {
                MetersPerUnityUnit = ReadDouble(section, "metersPerUnityUnit", "rendering.metersPerUnityUnit", defaults.MetersPerUnityUnit, issues),
                CreateCameraIfMissing = ReadBoolean(section, "createCameraIfMissing", "rendering.createCameraIfMissing", defaults.CreateCameraIfMissing, issues),
                CreateDirectionalLightIfMissing = ReadBoolean(section, "createDirectionalLightIfMissing", "rendering.createDirectionalLightIfMissing", defaults.CreateDirectionalLightIfMissing, issues),
                CreateBootstrapFloor = ReadBoolean(section, "createBootstrapFloor", "rendering.createBootstrapFloor", defaults.CreateBootstrapFloor, issues),
                BootstrapFloorSizeMeters = ReadDouble(section, "bootstrapFloorSizeMeters", "rendering.bootstrapFloorSizeMeters", defaults.BootstrapFloorSizeMeters, issues)
            };
        }

        private static JsonNode ReadSection(
            JsonNode root,
            string key,
            string path,
            ISet<string> allowedKeys,
            IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue(key, out section))
            {
                issues.Add(Issue(path, "config.section.missing", "The section was replaced with defaults."));
                return null;
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue(path, "config.section.invalid", "The section must be a JSON object and was replaced with defaults."));
                return null;
            }

            CollectUnknown(section, path, allowedKeys, null, issues);
            return section;
        }

        private static double ReadDouble(JsonNode section, string key, string path, double defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            double result;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (value.Kind != JsonKind.Number || !double.TryParse(value.ScalarValue, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                || double.IsNaN(result) || double.IsInfinity(result))
            {
                issues.Add(Issue(path, "config.value.invalidType", "The value must be a finite JSON number and was replaced with its default."));
                return defaultValue;
            }

            return result;
        }

        private static int ReadInt(JsonNode section, string key, string path, int defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            int result;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (!TryReadInt(value, out result))
            {
                issues.Add(Issue(path, "config.value.invalidType", "The value must be an integer and was replaced with its default."));
                return defaultValue;
            }

            return result;
        }

        private static long ReadLong(JsonNode section, string key, string path, long defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            long result;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (value.Kind != JsonKind.Number
                || !long.TryParse(value.ScalarValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            {
                issues.Add(Issue(path, "config.value.invalidType", "The value must be an integer and was replaced with its default."));
                return defaultValue;
            }

            return result;
        }

        private static bool ReadBoolean(JsonNode section, string key, string path, bool defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (value.Kind != JsonKind.Boolean)
            {
                issues.Add(Issue(path, "config.value.invalidType", "The value must be a boolean and was replaced with its default."));
                return defaultValue;
            }

            return value.BooleanValue;
        }

        private static string ReadString(
            JsonNode section,
            string key,
            string path,
            string defaultValue,
            IList<ConfigIssue> issues)
        {
            string value;
            if (TryReadString(section, key, out value))
            {
                return value;
            }

            AddMissingOrTypeIssue(section, key, path, key, issues);
            return defaultValue;
        }

        private static string ReadNullableString(JsonNode section, string key, string path, string defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (value.Kind == JsonKind.Null)
            {
                return null;
            }

            if (value.Kind == JsonKind.String)
            {
                return value.ScalarValue;
            }

            issues.Add(Issue(path, "config.value.invalidType", "The value must be a string or null and was replaced with its default."));
            return defaultValue;
        }

        private static bool TryReadString(JsonNode section, string key, out string value)
        {
            JsonNode node;
            if (section.ObjectValue.TryGetValue(key, out node) && node.Kind == JsonKind.String)
            {
                value = node.ScalarValue;
                return true;
            }

            value = null;
            return false;
        }

        private static bool TryReadInt(JsonNode node, out int value)
        {
            value = 0;
            return node.Kind == JsonKind.Number
                && int.TryParse(node.ScalarValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static void AddMissingOrTypeIssue(JsonNode section, string key, string path, string label, IList<ConfigIssue> issues)
        {
            JsonNode ignored;
            bool exists = section.ObjectValue.TryGetValue(key, out ignored);
            issues.Add(Issue(
                path,
                exists ? "config.value.invalidType" : "config.value.missing",
                label + (exists ? " must be a string." : " was replaced with its default.")));
        }

        private static void CollectUnknown(
            JsonNode node,
            string prefix,
            ISet<string> accepted,
            IList<string> unknownKeys,
            IList<ConfigIssue> issues)
        {
            foreach (KeyValuePair<string, JsonNode> entry in node.ObjectValue)
            {
                if (!accepted.Contains(entry.Key))
                {
                    string path = string.IsNullOrEmpty(prefix) ? entry.Key : prefix + "." + entry.Key;
                    if (unknownKeys != null)
                    {
                        unknownKeys.Add(path);
                    }

                    issues.Add(Issue(path, "config.key.unknown", "Unknown configuration key was ignored."));
                }
            }
        }

        private static ConfigIssue Issue(string path, string code, string message)
        {
            return new ConfigIssue(path, code, ConfigIssueSeverity.Warning, message);
        }

        private static void AppendTerrain(StringBuilder builder, TerrainConfig terrain)
        {
            if (terrain.Center == null || terrain.Features == null)
            {
                throw new ArgumentException("Terrain center and features are required.", nameof(terrain));
            }

            builder.Append("{\"enabled\":");
            builder.Append(terrain.Enabled ? "true" : "false");
            builder.Append(",\"center\":{\"latitudeDegrees\":");
            AppendNumber(builder, terrain.Center.LatitudeDegrees);
            builder.Append(",\"longitudeDegrees\":");
            AppendNumber(builder, terrain.Center.LongitudeDegrees);
            builder.Append(",\"ellipsoidalHeightMeters\":");
            AppendNumber(builder, terrain.Center.EllipsoidalHeightMeters);
            builder.Append("},\"widthMeters\":");
            AppendNumber(builder, terrain.WidthMeters);
            builder.Append(",\"depthMeters\":");
            AppendNumber(builder, terrain.DepthMeters);
            builder.Append(",\"samplesEast\":");
            builder.Append(terrain.SamplesEast.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"samplesNorth\":");
            builder.Append(terrain.SamplesNorth.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"baseHeightOffsetMeters\":");
            AppendNumber(builder, terrain.BaseHeightOffsetMeters);
            builder.Append(",\"features\":[");
            for (int index = 0; index < terrain.Features.Count; index++)
            {
                TerrainFeatureDefinition feature = terrain.Features[index];
                if (feature == null)
                {
                    throw new ArgumentException("Terrain features cannot contain null entries.", nameof(terrain));
                }

                if (index > 0)
                {
                    builder.Append(',');
                }

                builder.Append("{\"kind\":");
                AppendJsonString(builder, feature.Kind.ToString());
                builder.Append(",\"eastMeters\":");
                AppendNumber(builder, feature.EastMeters);
                builder.Append(",\"northMeters\":");
                AppendNumber(builder, feature.NorthMeters);
                builder.Append(",\"radiusMeters\":");
                AppendNumber(builder, feature.RadiusMeters);
                builder.Append(",\"amplitudeMeters\":");
                AppendNumber(builder, feature.AmplitudeMeters);
                builder.Append(",\"shapeExponent\":");
                AppendNumber(builder, feature.ShapeExponent);
                builder.Append('}');
            }

            builder.Append("],\"generatedFeatureCount\":");
            builder.Append(terrain.GeneratedFeatureCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"minimumFeatureRadiusMeters\":");
            AppendNumber(builder, terrain.MinimumFeatureRadiusMeters);
            builder.Append(",\"maximumFeatureRadiusMeters\":");
            AppendNumber(builder, terrain.MaximumFeatureRadiusMeters);
            builder.Append(",\"minimumFeatureAmplitudeMeters\":");
            AppendNumber(builder, terrain.MinimumFeatureAmplitudeMeters);
            builder.Append(",\"maximumFeatureAmplitudeMeters\":");
            AppendNumber(builder, terrain.MaximumFeatureAmplitudeMeters);
            builder.Append(",\"minimumShapeExponent\":");
            AppendNumber(builder, terrain.MinimumShapeExponent);
            builder.Append(",\"maximumShapeExponent\":");
            AppendNumber(builder, terrain.MaximumShapeExponent);
            builder.Append(",\"colliderEnabled\":");
            builder.Append(terrain.ColliderEnabled ? "true" : "false");
            builder.Append(",\"colliderLayerName\":");
            AppendJsonString(builder, terrain.ColliderLayerName);
            builder.Append(",\"contactLayerName\":");
            AppendJsonString(builder, terrain.ContactLayerName);
            builder.Append(",\"visualOnlyLayerName\":");
            AppendJsonString(builder, terrain.VisualOnlyLayerName);
            builder.Append('}');
        }

        private static void AppendEntityDefaults(StringBuilder builder, EntityDefaultsConfig config)
        {
            if (config.Threat == null || config.Interceptor == null || config.Facility == null)
            {
                throw new ArgumentException("Entity defaults subsections are required.", nameof(config));
            }

            builder.Append("{\"defaultLifecycleState\":");
            AppendJsonString(builder, config.DefaultLifecycleState);
            builder.Append(",\"threat\":{\"displayScale\":");
            AppendNumber(builder, config.Threat.DisplayScale);
            builder.Append("},\"interceptor\":{\"displayScale\":");
            AppendNumber(builder, config.Interceptor.DisplayScale);
            builder.Append("},\"facility\":{\"displayScale\":");
            AppendNumber(builder, config.Facility.DisplayScale);
            builder.Append(",\"defaultHeadingDegrees\":");
            AppendNumber(builder, config.Facility.DefaultHeadingDegrees);
            builder.Append(",\"defaultOperational\":");
            builder.Append(config.Facility.DefaultOperational ? "true" : "false");
            builder.Append("},\"maximumEntities\":");
            builder.Append(config.MaximumEntities.ToString(CultureInfo.InvariantCulture));
            builder.Append('}');
        }

        private static void AppendSensors(StringBuilder builder, SensorsConfig config)
        {
            if (config.Radar == null || config.RadarInstances == null)
            {
                throw new ArgumentException("Radar settings and instances are required.", nameof(config));
            }

            if (!Enum.IsDefined(typeof(SensorQueryTriggerInteraction), config.Radar.QueryTriggerInteraction))
            {
                throw new ArgumentOutOfRangeException(nameof(config), "The sensor trigger policy is unsupported.");
            }

            builder.Append("{\"radar\":{\"instances\":[");
            for (int index = 0; index < config.RadarInstances.Count; index++)
            {
                RadarSensorInstanceConfig instance = config.RadarInstances[index];
                if (instance == null || instance.SensorId == null || instance.FacilityInstanceKey == null)
                {
                    throw new ArgumentException("Radar sensor instances and identifiers are required.", nameof(config));
                }

                if (index > 0)
                {
                    builder.Append(',');
                }

                builder.Append("{\"enabled\":");
                builder.Append(instance.Enabled ? "true" : "false");
                builder.Append(",\"sensorId\":");
                AppendJsonString(builder, instance.SensorId);
                builder.Append(",\"facilityInstanceKey\":");
                AppendJsonString(builder, instance.FacilityInstanceKey);
                builder.Append('}');
            }

            builder.Append("],\"scanPeriodTicks\":");
            builder.Append(config.Radar.ScanPeriodTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"raysPerScan\":");
            builder.Append(config.Radar.RaysPerScan.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"maxRangeMeters\":");
            AppendNumber(builder, config.Radar.MaxRangeMeters);
            builder.Append(",\"azimuthHalfSpanDegrees\":");
            AppendNumber(builder, config.Radar.AzimuthHalfSpanDegrees);
            builder.Append(",\"elevationMinDegrees\":");
            AppendNumber(builder, config.Radar.ElevationMinDegrees);
            builder.Append(",\"elevationMaxDegrees\":");
            AppendNumber(builder, config.Radar.ElevationMaxDegrees);
            builder.Append(",\"queryTriggerInteraction\":");
            AppendJsonString(builder, config.Radar.QueryTriggerInteraction.ToString());
            builder.Append(",\"rangeErrorMaxMeters\":");
            AppendNumber(builder, config.Radar.RangeErrorMaxMeters);
            builder.Append(",\"bearingErrorMaxDegrees\":");
            AppendNumber(builder, config.Radar.BearingErrorMaxDegrees);
            builder.Append(",\"elevationErrorMaxDegrees\":");
            AppendNumber(builder, config.Radar.ElevationErrorMaxDegrees);
            builder.Append(",\"detectionFailureProbability\":");
            AppendNumber(builder, config.Radar.DetectionFailureProbability);
            builder.Append(",\"processingDelayTicks\":");
            builder.Append(config.Radar.ProcessingDelayTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"confidenceBase\":");
            AppendNumber(builder, config.Radar.ConfidenceBase);
            builder.Append(",\"rangeQualityScaleMeters\":");
            AppendNumber(builder, config.Radar.RangeQualityScaleMeters);
            builder.Append(",\"maxPendingObservations\":");
            builder.Append(config.Radar.MaxPendingObservations.ToString(CultureInfo.InvariantCulture));
            builder.Append("}}");
        }

        private static void AppendTracking(StringBuilder builder, TrackingConfig config)
        {
            builder.Append("{\"associationDistanceMeters\":");
            AppendNumber(builder, config.AssociationDistanceMeters);
            builder.Append(",\"associationMaximumAgeTicks\":");
            builder.Append(config.AssociationMaximumAgeTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"activationObservationCount\":");
            builder.Append(config.ActivationObservationCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"activationWindowTicks\":");
            builder.Append(config.ActivationWindowTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"coastAfterTicks\":");
            builder.Append(config.CoastAfterTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"lostAfterTicks\":");
            builder.Append(config.LostAfterTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"reacquireWindowTicks\":");
            builder.Append(config.ReacquireWindowTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"archiveAfterTicks\":");
            builder.Append(config.ArchiveAfterTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"closedRetentionTicks\":");
            builder.Append(config.ClosedRetentionTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"smoothingAlpha\":");
            AppendNumber(builder, config.SmoothingAlpha);
            builder.Append(",\"motionChangeThresholdMeters\":");
            AppendNumber(builder, config.MotionChangeThresholdMeters);
            builder.Append(",\"confidenceGain\":");
            AppendNumber(builder, config.ConfidenceGain);
            builder.Append(",\"confidenceDecayPerTick\":");
            AppendNumber(builder, config.ConfidenceDecayPerTick);
            builder.Append(",\"lostConfidenceMaximum\":");
            AppendNumber(builder, config.LostConfidenceMaximum);
            builder.Append(",\"measurementUncertaintyFloorMeters\":");
            AppendNumber(builder, config.MeasurementUncertaintyFloorMeters);
            builder.Append(",\"uncertaintyGrowthMetersPerTick\":");
            AppendNumber(builder, config.UncertaintyGrowthMetersPerTick);
            builder.Append(",\"uncertaintyMaximumMeters\":");
            AppendNumber(builder, config.UncertaintyMaximumMeters);
            builder.Append(",\"observationBufferCapacity\":");
            builder.Append(config.ObservationBufferCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"totalObservationBufferCapacity\":");
            builder.Append(config.TotalObservationBufferCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"observationInboxCapacity\":");
            builder.Append(config.ObservationInboxCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"observationDedupCapacity\":");
            builder.Append(config.ObservationDedupCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"observationDedupWindowTicks\":");
            builder.Append(config.ObservationDedupWindowTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"observationRetentionTicks\":");
            builder.Append(config.ObservationRetentionTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"globalTrackCapacity\":");
            builder.Append(config.GlobalTrackCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append('}');
        }

        private static void AppendCommunication(StringBuilder builder, CommunicationConfig config)
        {
            builder.Append("{\"delayMode\":");
            AppendJsonString(builder, config.DelayMode.ToString());
            builder.Append(",\"defaultDelayTicks\":");
            builder.Append(config.DefaultDelayTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"minimumDelayTicks\":");
            builder.Append(config.MinimumDelayTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"maximumDelayTicks\":");
            builder.Append(config.MaximumDelayTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"lossProbability\":");
            AppendNumber(builder, config.LossProbability);
            builder.Append(",\"duplicateProbability\":");
            AppendNumber(builder, config.DuplicateProbability);
            builder.Append(",\"messageTtlTicks\":");
            builder.Append(config.MessageTtlTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"maxQueuedTicks\":");
            builder.Append(config.MaxQueuedTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"queueCapacity\":");
            builder.Append(config.QueueCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"deduplicationCapacity\":");
            builder.Append(config.DeduplicationCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"deduplicationWindowTicks\":");
            builder.Append(config.DeduplicationWindowTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"maxMessageBytes\":");
            builder.Append(config.MaxMessageBytes.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"trackReportPeriodTicks\":");
            builder.Append(config.TrackReportPeriodTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"links\":[");
            for (int index = 0; index < config.Links.Count; index++)
            {
                CommunicationLinkConfig link = config.Links[index];
                if (link == null
                    || link.SourceFacilityInstanceKey == null
                    || link.DestinationFacilityInstanceKey == null
                    || !Enum.IsDefined(typeof(CommunicationConnectionState), link.ConnectionState))
                {
                    throw new ArgumentException("Communication link values are required.", nameof(config));
                }

                if (index > 0)
                {
                    builder.Append(',');
                }

                builder.Append("{\"sourceFacilityInstanceKey\":");
                AppendJsonString(builder, link.SourceFacilityInstanceKey);
                builder.Append(",\"destinationFacilityInstanceKey\":");
                AppendJsonString(builder, link.DestinationFacilityInstanceKey);
                builder.Append(",\"connectionState\":");
                AppendJsonString(builder, link.ConnectionState.ToString());
                builder.Append('}');
            }

            builder.Append("],\"staleAfterTicks\":");
            builder.Append(config.StaleAfterTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append('}');
        }

        private static void AppendCommand(StringBuilder builder, CommandConfig config)
        {
            builder.Append("{\"facilityInstanceKey\":");
            if (config.FacilityInstanceKey == null)
            {
                builder.Append("null");
            }
            else
            {
                AppendJsonString(builder, config.FacilityInstanceKey);
            }

            builder.Append(",\"allowStaleTrackOrder\":");
            builder.Append(config.AllowStaleTrackOrder ? "true" : "false");
            builder.Append(",\"minimumTrackConfidence\":");
            AppendNumber(builder, config.MinimumTrackConfidence);
            builder.Append(",\"requireCurrentTrackVersion\":");
            builder.Append(config.RequireCurrentTrackVersion ? "true" : "false");
            builder.Append(",\"orderTimeoutTicks\":");
            builder.Append(config.OrderTimeoutTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"requestQueueCapacity\":");
            builder.Append(config.RequestQueueCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"activeOrderCapacity\":");
            builder.Append(config.ActiveOrderCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"orderHistoryCapacity\":");
            builder.Append(config.OrderHistoryCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"resultHistoryCapacity\":");
            builder.Append(config.ResultHistoryCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"requestDedupCapacity\":");
            builder.Append(config.RequestDedupCapacity.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"requestDedupRetentionTicks\":");
            builder.Append(config.RequestDedupRetentionTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append('}');
        }

        private static void AppendLauncher(StringBuilder builder, LauncherConfig config)
        {
            if (config.ProfileByInstanceKey == null)
            {
                throw new ArgumentException("Launcher profile bindings are required.", nameof(config));
            }

            builder.Append("{\"interceptorDefinitionId\":");
            if (config.InterceptorDefinitionId == null)
            {
                builder.Append("null");
            }
            else
            {
                AppendJsonString(builder, config.InterceptorDefinitionId);
            }

            builder.Append(",\"initialInventory\":");
            builder.Append(config.InitialInventory.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"maximumInventory\":");
            builder.Append(config.MaximumInventory.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"autoRefillEnabled\":");
            builder.Append(config.AutoRefillEnabled ? "true" : "false");
            builder.Append(",\"refillAmount\":");
            builder.Append(config.RefillAmount.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"refillDelayTicks\":");
            builder.Append(config.RefillDelayTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"profileByInstanceKey\":[");
            for (int index = 0; index < config.ProfileByInstanceKey.Count; index++)
            {
                LauncherProfileConfig profile = config.ProfileByInstanceKey[index];
                if (profile == null || profile.InstanceKey == null || profile.ProfileId == null)
                {
                    throw new ArgumentException("Launcher profile bindings and identifiers are required.", nameof(config));
                }

                if (index > 0)
                {
                    builder.Append(',');
                }

                builder.Append("{\"instanceKey\":");
                AppendJsonString(builder, profile.InstanceKey);
                builder.Append(",\"profileId\":");
                AppendJsonString(builder, profile.ProfileId);
                builder.Append('}');
            }

            builder.Append("]}");
        }

        private static void AppendMission(StringBuilder builder, MissionConfig config)
        {
            builder.Append("{\"timeoutTicks\":");
            builder.Append(config.TimeoutTicks.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"cancelIfTrackStalesBeforeLaunch\":");
            builder.Append(config.CancelIfTrackStalesBeforeLaunch ? "true" : "false");
            builder.Append('}');
        }

        private static void AppendGameRule(StringBuilder builder, GameRuleConfig config)
        {
            builder.Append("{\"baseSuccessProbability\":");
            AppendNumber(builder, config.BaseSuccessProbability);
            builder.Append(",\"confidenceWeight\":");
            AppendNumber(builder, config.ConfidenceWeight);
            builder.Append(",\"scenarioAdjustment\":");
            AppendNumber(builder, config.ScenarioAdjustment);
            builder.Append(",\"scenarioOverrideEnabled\":");
            builder.Append(config.ScenarioOverrideEnabled ? "true" : "false");
            builder.Append('}');
        }

        private static void AppendNumber(StringBuilder builder, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "JSON numbers must be finite.");
            }

            builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void AppendJsonString(StringBuilder builder, string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            builder.Append('"');
            foreach (char character in value)
            {
                switch (character)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (character < 0x20)
                        {
                            builder.Append("\\u");
                            builder.Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(character);
                        }

                        break;
                }
            }

            builder.Append('"');
        }

        private static readonly HashSet<string> RootKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "schemaVersion", "general", "simulation", "geography", "rendering", "terrain", "entityDefaults", "scenario", "movement", "sensors", "tracking", "communication", "command", "launcher", "mission", "gameRule"
        };
        private static readonly HashSet<string> GeneralKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "masterSeed", "minimumLogLevel"
        };
        private static readonly HashSet<string> SimulationKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "fixedTickSeconds", "initialTimeScale", "minimumTimeScale", "maximumTimeScale", "maximumTicksPerFrame", "startPaused"
        };
        private static readonly HashSet<string> GeographyKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "referenceOrigin"
        };
        private static readonly HashSet<string> OriginKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "latitudeDegrees", "longitudeDegrees", "ellipsoidalHeightMeters"
        };
        private static readonly HashSet<string> RenderingKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "metersPerUnityUnit", "createCameraIfMissing", "createDirectionalLightIfMissing", "createBootstrapFloor", "bootstrapFloorSizeMeters"
        };
        private static readonly HashSet<string> TerrainKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "enabled", "center", "widthMeters", "depthMeters", "samplesEast", "samplesNorth", "baseHeightOffsetMeters",
            "features", "generatedFeatureCount", "minimumFeatureRadiusMeters", "maximumFeatureRadiusMeters",
            "minimumFeatureAmplitudeMeters", "maximumFeatureAmplitudeMeters", "minimumShapeExponent", "maximumShapeExponent",
            "colliderEnabled", "colliderLayerName", "contactLayerName", "visualOnlyLayerName"
        };
        private static readonly HashSet<string> TerrainFeatureKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "kind", "eastMeters", "northMeters", "radiusMeters", "amplitudeMeters", "shapeExponent"
        };
        private static readonly HashSet<string> EntityDefaultsKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "defaultLifecycleState", "threat", "interceptor", "facility", "maximumEntities"
        };
        private static readonly HashSet<string> ThreatDisplayKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "displayScale"
        };
        private static readonly HashSet<string> FacilityDefaultsKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "displayScale", "defaultHeadingDegrees", "defaultOperational"
        };
        private static readonly HashSet<string> ScenarioKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "enabled", "selectedScenarioId", "maximumScheduledEvents", "maximumDurationTicks"
        };
        private static readonly HashSet<string> MovementKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "defaultPlaybackSpeedScale", "minimumPlaybackSpeedScale", "maximumPlaybackSpeedScale",
            "maximumWaypointsPerProfile", "maximumProfileDurationTicks"
        };
        private static readonly HashSet<string> SensorsKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "radar"
        };
        private static readonly HashSet<string> RadarSensorKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "instances", "scanPeriodTicks", "raysPerScan", "maxRangeMeters", "azimuthHalfSpanDegrees",
            "elevationMinDegrees", "elevationMaxDegrees", "queryTriggerInteraction", "rangeErrorMaxMeters",
            "bearingErrorMaxDegrees", "elevationErrorMaxDegrees", "detectionFailureProbability",
            "processingDelayTicks", "confidenceBase", "rangeQualityScaleMeters", "maxPendingObservations"
        };
        private static readonly HashSet<string> RadarSensorInstanceKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "enabled", "sensorId", "facilityInstanceKey"
        };
        private static readonly HashSet<string> TrackingKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "associationDistanceMeters", "associationMaximumAgeTicks", "activationObservationCount", "activationWindowTicks",
            "coastAfterTicks", "lostAfterTicks", "reacquireWindowTicks", "archiveAfterTicks", "closedRetentionTicks",
            "smoothingAlpha", "motionChangeThresholdMeters", "confidenceGain", "confidenceDecayPerTick",
            "lostConfidenceMaximum", "measurementUncertaintyFloorMeters", "uncertaintyGrowthMetersPerTick",
            "uncertaintyMaximumMeters", "observationBufferCapacity", "totalObservationBufferCapacity",
            "observationInboxCapacity", "observationDedupCapacity", "observationDedupWindowTicks",
            "observationRetentionTicks", "globalTrackCapacity"
        };
        private static readonly HashSet<string> CommunicationKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "delayMode", "defaultDelayTicks", "minimumDelayTicks", "maximumDelayTicks", "lossProbability",
            "duplicateProbability", "messageTtlTicks", "maxQueuedTicks", "queueCapacity", "deduplicationCapacity",
            "deduplicationWindowTicks", "maxMessageBytes", "trackReportPeriodTicks", "links", "staleAfterTicks"
        };
        private static readonly HashSet<string> CommunicationLinkKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "sourceFacilityInstanceKey", "destinationFacilityInstanceKey", "connectionState"
        };
        private static readonly HashSet<string> CommandKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "facilityInstanceKey", "allowStaleTrackOrder", "minimumTrackConfidence", "requireCurrentTrackVersion",
            "orderTimeoutTicks", "requestQueueCapacity", "activeOrderCapacity", "orderHistoryCapacity",
            "resultHistoryCapacity", "requestDedupCapacity", "requestDedupRetentionTicks"
        };
        private static readonly HashSet<string> LauncherKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "interceptorDefinitionId", "initialInventory", "maximumInventory", "autoRefillEnabled",
            "refillAmount", "refillDelayTicks", "profileByInstanceKey"
        };
        private static readonly HashSet<string> LauncherProfileKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "instanceKey", "profileId"
        };
        private static readonly HashSet<string> MissionKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "timeoutTicks", "cancelIfTrackStalesBeforeLaunch"
        };
        private static readonly HashSet<string> GameRuleKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "baseSuccessProbability", "confidenceWeight", "scenarioAdjustment", "scenarioOverrideEnabled"
        };

        internal sealed class ConfigDecodeResult
        {
            public ConfigDecodeResult(GeoSimConfig config, IReadOnlyList<string> unknownKeys, IReadOnlyList<ConfigIssue> issues)
            {
                Config = config;
                UnknownKeys = unknownKeys;
                Issues = issues;
            }

            public GeoSimConfig Config { get; }
            public IReadOnlyList<string> UnknownKeys { get; }
            public IReadOnlyList<ConfigIssue> Issues { get; }
        }

        private enum JsonKind
        {
            Object,
            Array,
            String,
            Number,
            Boolean,
            Null
        }

        private sealed class JsonNode
        {
            public JsonKind Kind { get; private set; }
            public Dictionary<string, JsonNode> ObjectValue { get; private set; }
            public List<JsonNode> ArrayValue { get; private set; }
            public string ScalarValue { get; private set; }
            public bool BooleanValue { get; private set; }

            public static JsonNode Object(Dictionary<string, JsonNode> value)
            {
                return new JsonNode { Kind = JsonKind.Object, ObjectValue = value };
            }

            public static JsonNode Array(List<JsonNode> value)
            {
                return new JsonNode { Kind = JsonKind.Array, ArrayValue = value };
            }

            public static JsonNode Scalar(JsonKind kind, string value, bool booleanValue = false)
            {
                return new JsonNode { Kind = kind, ScalarValue = value, BooleanValue = booleanValue };
            }
        }

        private sealed class JsonParser
        {
            private readonly string _text;
            private int _position;

            public JsonParser(string text)
            {
                _text = text;
            }

            public JsonNode Parse()
            {
                SkipWhitespace();
                JsonNode value = ParseValue(0);
                SkipWhitespace();
                if (_position != _text.Length)
                {
                    throw Error("Unexpected content after the JSON value.");
                }

                return value;
            }

            private JsonNode ParseValue(int depth)
            {
                if (depth > 64 || _position >= _text.Length)
                {
                    throw Error("JSON nesting is too deep or the document is incomplete.");
                }

                char character = _text[_position];
                if (character == '{') return ParseObject(depth + 1);
                if (character == '[') return ParseArray(depth + 1);
                if (character == '"') return JsonNode.Scalar(JsonKind.String, ParseString());
                if (character == 't') { ExpectKeyword("true"); return JsonNode.Scalar(JsonKind.Boolean, null, true); }
                if (character == 'f') { ExpectKeyword("false"); return JsonNode.Scalar(JsonKind.Boolean, null, false); }
                if (character == 'n') { ExpectKeyword("null"); return JsonNode.Scalar(JsonKind.Null, null); }
                return ParseNumber();
            }

            private JsonNode ParseObject(int depth)
            {
                _position++;
                SkipWhitespace();
                var values = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
                if (TryConsume('}'))
                {
                    return JsonNode.Object(values);
                }

                while (true)
                {
                    SkipWhitespace();
                    if (_position >= _text.Length || _text[_position] != '"')
                    {
                        throw Error("Expected an object property name.");
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    Expect(':');
                    SkipWhitespace();
                    JsonNode value = ParseValue(depth);
                    if (values.ContainsKey(key))
                    {
                        throw Error("Duplicate JSON object property.");
                    }

                    values.Add(key, value);
                    SkipWhitespace();
                    if (TryConsume('}'))
                    {
                        return JsonNode.Object(values);
                    }

                    Expect(',');
                }
            }

            private JsonNode ParseArray(int depth)
            {
                _position++;
                SkipWhitespace();
                var values = new List<JsonNode>();
                if (TryConsume(']'))
                {
                    return JsonNode.Array(values);
                }

                while (true)
                {
                    SkipWhitespace();
                    values.Add(ParseValue(depth));
                    SkipWhitespace();
                    if (TryConsume(']'))
                    {
                        return JsonNode.Array(values);
                    }

                    Expect(',');
                }
            }

            private JsonNode ParseNumber()
            {
                int start = _position;
                if (TryConsume('-') && _position >= _text.Length)
                {
                    throw Error("Incomplete number.");
                }

                if (TryConsume('0'))
                {
                    if (_position < _text.Length && char.IsDigit(_text[_position]))
                    {
                        throw Error("Leading zeroes are not valid JSON numbers.");
                    }
                }
                else
                {
                    ConsumeDigits(true);
                }

                if (TryConsume('.'))
                {
                    ConsumeDigits(true);
                }

                if (TryConsume('e') || TryConsume('E'))
                {
                    if (!TryConsume('+')) TryConsume('-');
                    ConsumeDigits(true);
                }

                if (_position == start)
                {
                    throw Error("Expected a JSON value.");
                }

                string number = _text.Substring(start, _position - start);
                double parsed;
                if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                    || double.IsNaN(parsed) || double.IsInfinity(parsed))
                {
                    throw Error("JSON number is outside the supported finite range.");
                }

                return JsonNode.Scalar(JsonKind.Number, number);
            }

            private string ParseString()
            {
                Expect('"');
                var builder = new StringBuilder();
                while (_position < _text.Length)
                {
                    char character = _text[_position++];
                    if (character == '"')
                    {
                        return builder.ToString();
                    }

                    if (character < 0x20)
                    {
                        throw Error("Unescaped control character in JSON string.");
                    }

                    if (character != '\\')
                    {
                        builder.Append(character);
                        continue;
                    }

                    if (_position >= _text.Length)
                    {
                        throw Error("Incomplete JSON escape sequence.");
                    }

                    char escape = _text[_position++];
                    switch (escape)
                    {
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'u': builder.Append(ParseUnicodeEscape()); break;
                        default: throw Error("Invalid JSON escape sequence.");
                    }
                }

                throw Error("Unterminated JSON string.");
            }

            private char ParseUnicodeEscape()
            {
                if (_position + 4 > _text.Length)
                {
                    throw Error("Incomplete Unicode escape sequence.");
                }

                int code = 0;
                for (int index = 0; index < 4; index++)
                {
                    int digit = HexValue(_text[_position++]);
                    if (digit < 0)
                    {
                        throw Error("Invalid Unicode escape sequence.");
                    }

                    code = (code << 4) | digit;
                }

                return (char)code;
            }

            private void ConsumeDigits(bool requireOne)
            {
                int start = _position;
                while (_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9')
                {
                    _position++;
                }

                if (requireOne && _position == start)
                {
                    throw Error("Expected a digit in JSON number.");
                }
            }

            private void ExpectKeyword(string keyword)
            {
                if (_position + keyword.Length > _text.Length
                    || string.CompareOrdinal(_text, _position, keyword, 0, keyword.Length) != 0)
                {
                    throw Error("Invalid JSON literal.");
                }

                _position += keyword.Length;
            }

            private bool TryConsume(char expected)
            {
                if (_position < _text.Length && _text[_position] == expected)
                {
                    _position++;
                    return true;
                }

                return false;
            }

            private void Expect(char expected)
            {
                if (!TryConsume(expected))
                {
                    throw Error("Unexpected JSON token.");
                }
            }

            private void SkipWhitespace()
            {
                while (_position < _text.Length
                    && (_text[_position] == ' ' || _text[_position] == '\t' || _text[_position] == '\r' || _text[_position] == '\n'))
                {
                    _position++;
                }
            }

            private FormatException Error(string message)
            {
                return new FormatException(message + " Position " + _position.ToString(CultureInfo.InvariantCulture) + ".");
            }

            private static int HexValue(char character)
            {
                if (character >= '0' && character <= '9') return character - '0';
                if (character >= 'A' && character <= 'F') return character - 'A' + 10;
                if (character >= 'a' && character <= 'f') return character - 'a' + 10;
                return -1;
            }
        }
    }
}

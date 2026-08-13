using System;
using System.Collections.Generic;
using GeoSim.Geography;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Validates configuration and replaces invalid values with approved defaults.
    /// </summary>
    public sealed class ConfigValidator
    {
        private readonly GeoSimDefaultConfig _defaults;

        /// <summary>Initializes the validator.</summary>
        /// <param name="defaults">Default configuration factory.</param>
        public ConfigValidator(GeoSimDefaultConfig defaults)
        {
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
        }

        /// <summary>
        /// Validates and normalizes a configuration without mutating the supplied instance.
        /// </summary>
        /// <param name="config">Configuration to validate.</param>
        /// <returns>A normalized copy and the issues found.</returns>
        /// <exception cref="ArgumentNullException">The configuration is null.</exception>
        public ConfigValidationResult ValidateAndNormalize(GeoSimConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            GeoSimConfig normalized = config.Copy();
            GeoSimConfig defaults = _defaults.CreateDefaults();
            var issues = new List<ConfigIssue>();
            bool isValid = true;

            if (normalized.SchemaVersion != ConfigMigration.CurrentSchemaVersion)
            {
                AddError(
                    issues,
                    "schemaVersion",
                    "config.version.unsupported",
                    "Only schema version " + ConfigMigration.CurrentSchemaVersion + " is supported.");
                normalized.SchemaVersion = defaults.SchemaVersion;
                isValid = false;
            }

            if (normalized.General == null)
            {
                AddWarning(issues, "general", "config.section.missing", "The general section was replaced with defaults.");
                normalized.General = defaults.General;
            }

            if (!IsValidLogLevel(normalized.General.MinimumLogLevel))
            {
                AddWarning(issues, "general.minimumLogLevel", "config.value.invalid", "The log level was replaced with its default.");
                normalized.General.MinimumLogLevel = defaults.General.MinimumLogLevel;
                isValid = false;
            }

            if (normalized.Simulation == null)
            {
                AddWarning(issues, "simulation", "config.section.missing", "The simulation section was replaced with defaults.");
                normalized.Simulation = defaults.Simulation;
            }

            ValidateSimulation(normalized.Simulation, defaults.Simulation, issues, ref isValid);

            if (normalized.Geography == null)
            {
                AddWarning(issues, "geography", "config.section.missing", "The geography section was replaced with defaults.");
                normalized.Geography = defaults.Geography;
            }
            else if (normalized.Geography.ReferenceOrigin == null)
            {
                AddWarning(issues, "geography.referenceOrigin", "config.value.missing", "The reference origin was replaced with its default.");
                normalized.Geography.ReferenceOrigin = defaults.Geography.ReferenceOrigin;
                isValid = false;
            }

            if (normalized.Rendering == null)
            {
                AddWarning(issues, "rendering", "config.section.missing", "The rendering section was replaced with defaults.");
                normalized.Rendering = defaults.Rendering;
            }

            ValidateRendering(normalized.Rendering, defaults.Rendering, issues, ref isValid);
            if (normalized.Terrain == null)
            {
                normalized.Terrain = CreateTerrainDefaults(defaults, normalized.Geography.ReferenceOrigin);
            }

            ValidateTerrain(normalized, defaults, issues, ref isValid);
            if (normalized.EntityDefaults == null)
            {
                normalized.EntityDefaults = defaults.EntityDefaults.Copy();
            }

            EntityDefaultsConfig entityDefaults = normalized.EntityDefaults;
            ValidateEntityDefaults(ref entityDefaults, defaults.EntityDefaults, issues, ref isValid);
            normalized.EntityDefaults = entityDefaults;
            if (normalized.Scenario == null)
            {
                normalized.Scenario = defaults.Scenario.Copy();
            }

            ScenarioConfig scenario = normalized.Scenario;
            ValidateScenario(ref scenario, defaults.Scenario, issues, ref isValid);
            normalized.Scenario = scenario;
            if (normalized.Movement == null)
            {
                normalized.Movement = defaults.Movement.Copy();
            }

            MovementConfig movement = normalized.Movement;
            ValidateMovement(ref movement, defaults.Movement, issues, ref isValid);
            normalized.Movement = movement;
            if (normalized.Sensors == null)
            {
                normalized.Sensors = defaults.Sensors.Copy();
            }

            SensorsConfig sensors = normalized.Sensors;
            ValidateSensors(ref sensors, defaults.Sensors, issues, ref isValid);
            normalized.Sensors = sensors;
            if (normalized.Tracking == null)
            {
                normalized.Tracking = defaults.Tracking.Copy();
            }

            TrackingConfig tracking = normalized.Tracking;
            ValidateTracking(ref tracking, defaults.Tracking, issues, ref isValid);
            normalized.Tracking = tracking;
            if (normalized.Communication == null)
            {
                normalized.Communication = defaults.Communication.Copy();
            }

            CommunicationConfig communication = normalized.Communication;
            ValidateCommunication(ref communication, defaults.Communication, issues, ref isValid);
            normalized.Communication = communication;
            ValidateEngagementConfiguration(normalized, defaults, issues, ref isValid);
            return new ConfigValidationResult(normalized, isValid, issues);
        }

        private static void ValidateEngagementConfiguration(
            GeoSimConfig config,
            GeoSimConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            if (config.Command == null)
            {
                AddWarning(issues, "command", "config.section.missing", "The command settings were replaced with defaults.");
                config.Command = defaults.Command.Copy();
                isValid = false;
            }

            if (config.Launcher == null)
            {
                AddWarning(issues, "launcher", "config.section.missing", "The launcher settings were replaced with defaults.");
                config.Launcher = defaults.Launcher.Copy();
                isValid = false;
            }

            if (config.Mission == null)
            {
                AddWarning(issues, "mission", "config.section.missing", "The mission settings were replaced with defaults.");
                config.Mission = defaults.Mission.Copy();
                isValid = false;
            }

            if (config.GameRule == null)
            {
                AddWarning(issues, "gameRule", "config.section.missing", "The game rule settings were replaced with defaults.");
                config.GameRule = defaults.GameRule.Copy();
                isValid = false;
            }

            bool commandValid = config.Command.FacilityInstanceKey == null
                || IsStableIdentifier(config.Command.FacilityInstanceKey);
            commandValid = commandValid
                && IsInRange(config.Command.MinimumTrackConfidence, 0.0, 1.0)
                && config.Command.OrderTimeoutTicks >= 1 && config.Command.OrderTimeoutTicks <= 36000
                && config.Command.RequestQueueCapacity >= 1 && config.Command.RequestQueueCapacity <= 100000
                && config.Command.ActiveOrderCapacity >= 1 && config.Command.ActiveOrderCapacity <= 100000
                && config.Command.OrderHistoryCapacity >= config.Command.ActiveOrderCapacity
                && config.Command.OrderHistoryCapacity <= 1000000
                && config.Command.ResultHistoryCapacity >= 1 && config.Command.ResultHistoryCapacity <= 1000000
                && config.Command.RequestDedupCapacity >= 1 && config.Command.RequestDedupCapacity <= 100000
                && config.Command.RequestDedupRetentionTicks >= config.Command.OrderTimeoutTicks
                && config.Command.RequestDedupRetentionTicks <= 1000000;
            if (!commandValid)
            {
                AddWarning(issues, "command", "config.section.invalid", "The command settings violate an identifier, capacity, confidence, or retention bound.");
                config.Command = defaults.Command.Copy();
                isValid = false;
            }

            bool launcherValid = config.Launcher.InterceptorDefinitionId == null
                || IsStableIdentifier(config.Launcher.InterceptorDefinitionId);
            launcherValid = launcherValid
                && config.Launcher.InitialInventory >= 0 && config.Launcher.InitialInventory <= 10000
                && config.Launcher.MaximumInventory >= config.Launcher.InitialInventory
                && config.Launcher.MaximumInventory <= 10000
                && config.Launcher.RefillAmount >= 1
                && config.Launcher.RefillAmount <= config.Launcher.MaximumInventory
                && config.Launcher.RefillDelayTicks >= 0 && config.Launcher.RefillDelayTicks <= 100000
                && (!config.Launcher.AutoRefillEnabled || config.Launcher.RefillDelayTicks >= 1)
                && config.Launcher.ProfileByInstanceKey != null;
            var profileKeys = new HashSet<string>(StringComparer.Ordinal);
            if (launcherValid)
            {
                for (int index = 0; index < config.Launcher.ProfileByInstanceKey.Count; index++)
                {
                    LauncherProfileConfig profile = config.Launcher.ProfileByInstanceKey[index];
                    if (profile == null
                        || !IsStableIdentifier(profile.InstanceKey)
                        || !IsStableIdentifier(profile.ProfileId)
                        || !profileKeys.Add(profile.InstanceKey))
                    {
                        launcherValid = false;
                        AddWarning(issues, "launcher.profileByInstanceKey[" + index + "]", "config.value.invalid", "Launcher profile bindings require unique stable instance keys and valid profile identifiers.");
                        break;
                    }
                }
            }

            if (!launcherValid)
            {
                AddWarning(issues, "launcher", "config.section.invalid", "The launcher settings violate an identifier, inventory, refill, or profile binding constraint.");
                config.Launcher = defaults.Launcher.Copy();
                isValid = false;
            }

            bool missionValid = config.Mission.TimeoutTicks >= 1 && config.Mission.TimeoutTicks <= 100000;
            if (!missionValid)
            {
                AddWarning(issues, "mission.timeoutTicks", "config.value.outOfRange", "The mission timeout was replaced with its default.");
                config.Mission = defaults.Mission.Copy();
                isValid = false;
            }

            bool gameRuleValid = IsInRange(config.GameRule.BaseSuccessProbability, 0.0, 1.0)
                && IsInRange(config.GameRule.ConfidenceWeight, 0.0, 1.0)
                && IsInRange(config.GameRule.ScenarioAdjustment, -0.5, 0.5);
            if (!gameRuleValid)
            {
                AddWarning(issues, "gameRule", "config.section.invalid", "The game rule settings require finite values within their configured probability bounds.");
                config.GameRule = defaults.GameRule.Copy();
                isValid = false;
            }

            bool commandSelected = config.Command.FacilityInstanceKey != null;
            bool launcherSelected = config.Launcher.InterceptorDefinitionId != null
                || config.Launcher.ProfileByInstanceKey.Count > 0;
            if (commandSelected != launcherSelected
                || (config.Scenario.Enabled && !commandSelected)
                || (commandSelected
                    && (!config.Scenario.Enabled
                        || string.IsNullOrEmpty(config.Scenario.SelectedScenarioId)
                        || config.Launcher.InterceptorDefinitionId == null
                        || config.Launcher.ProfileByInstanceKey.Count == 0)))
            {
                AddWarning(issues, "command.facilityInstanceKey", "config.engagement.incomplete", "Command and Launcher settings must be complete and bound to an enabled Scenario.");
                isValid = false;
            }
        }

        private static void ValidateScenario(
            ref ScenarioConfig config,
            ScenarioConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            bool valid = true;
            if (config.Enabled && !IsStableIdentifier(config.SelectedScenarioId))
            {
                AddWarning(issues, "scenario.selectedScenarioId", "config.value.invalid", "An enabled scenario requires a stable scenario identifier.");
                valid = false;
            }
            else if (config.SelectedScenarioId != null && !IsStableIdentifier(config.SelectedScenarioId))
            {
                AddWarning(issues, "scenario.selectedScenarioId", "config.value.invalid", "The selected scenario identifier is invalid.");
                valid = false;
            }

            if (config.MaximumScheduledEvents < 1 || config.MaximumScheduledEvents > 65536)
            {
                AddWarning(issues, "scenario.maximumScheduledEvents", "config.value.outOfRange", "The scheduled event limit was replaced with its default.");
                valid = false;
            }

            if (config.MaximumDurationTicks < 1 || config.MaximumDurationTicks > 3600000)
            {
                AddWarning(issues, "scenario.maximumDurationTicks", "config.value.outOfRange", "The scenario duration limit was replaced with its default.");
                valid = false;
            }

            if (!valid)
            {
                config = defaults.Copy();
                isValid = false;
            }
        }

        private static void ValidateMovement(
            ref MovementConfig config,
            MovementConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            bool valid = IsFinite(config.MinimumPlaybackSpeedScale)
                && config.MinimumPlaybackSpeedScale >= 0.01
                && config.MinimumPlaybackSpeedScale <= 4.0
                && IsFinite(config.MaximumPlaybackSpeedScale)
                && config.MaximumPlaybackSpeedScale >= config.MinimumPlaybackSpeedScale
                && config.MaximumPlaybackSpeedScale <= 4.0
                && IsFinite(config.DefaultPlaybackSpeedScale)
                && config.DefaultPlaybackSpeedScale >= config.MinimumPlaybackSpeedScale
                && config.DefaultPlaybackSpeedScale <= config.MaximumPlaybackSpeedScale
                && config.MaximumWaypointsPerProfile >= 2
                && config.MaximumWaypointsPerProfile <= 1024
                && config.MaximumProfileDurationTicks >= 1
                && config.MaximumProfileDurationTicks <= 3600000;
            if (!valid)
            {
                AddWarning(issues, "movement", "config.section.invalid", "The movement settings were replaced with defaults.");
                config = defaults.Copy();
                isValid = false;
            }
        }

        private static void ValidateSensors(
            ref SensorsConfig config,
            SensorsConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            RadarSensorSettings radar = config.Radar;
            bool valid = radar != null
                && config.RadarInstances != null
                && radar.ScanPeriodTicks >= 1
                && radar.ScanPeriodTicks <= 36000
                && radar.RaysPerScan >= 1
                && radar.RaysPerScan <= 256
                && IsInRange(radar.MaxRangeMeters, 1.0, 2000000.0)
                && IsInRange(radar.AzimuthHalfSpanDegrees, 0.0, 180.0)
                && IsInRange(radar.ElevationMinDegrees, -90.0, 90.0)
                && IsInRange(radar.ElevationMaxDegrees, -90.0, 90.0)
                && radar.ElevationMinDegrees <= radar.ElevationMaxDegrees
                && radar.QueryTriggerInteraction == SensorQueryTriggerInteraction.Ignore
                && IsInRange(radar.RangeErrorMaxMeters, 0.0, 50000.0)
                && IsInRange(radar.BearingErrorMaxDegrees, 0.0, 30.0)
                && IsInRange(radar.ElevationErrorMaxDegrees, 0.0, 30.0)
                && IsInRange(radar.DetectionFailureProbability, 0.0, 1.0)
                && radar.ProcessingDelayTicks >= 0
                && radar.ProcessingDelayTicks <= 36000
                && IsInRange(radar.ConfidenceBase, 0.0, 1.0)
                && IsFinite(radar.RangeQualityScaleMeters)
                && radar.RangeQualityScaleMeters > 0.0
                && radar.MaxPendingObservations >= 1
                && radar.MaxPendingObservations <= 65536;

            if (valid)
            {
                var sensorIds = new HashSet<string>(StringComparer.Ordinal);
                for (int index = 0; index < config.RadarInstances.Count; index++)
                {
                    RadarSensorInstanceConfig instance = config.RadarInstances[index];
                    if (instance == null
                        || !IsStableIdentifier(instance.SensorId)
                        || !IsStableIdentifier(instance.FacilityInstanceKey)
                        || !sensorIds.Add(instance.SensorId))
                    {
                        valid = false;
                        AddWarning(
                            issues,
                            "sensors.radar.instances[" + index + "]",
                            "config.value.invalid",
                            "Radar sensor identifiers and Facility references must be valid and unique.");
                        break;
                    }
                }
            }

            if (!valid)
            {
                AddWarning(issues, "sensors.radar", "config.section.invalid", "The sensor settings were replaced with defaults.");
                config = defaults.Copy();
                isValid = false;
            }
        }

        private static void ValidateTracking(
            ref TrackingConfig config,
            TrackingConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            bool valid = config != null
                && IsInRange(config.AssociationDistanceMeters, 1.0, 500000.0)
                && config.AssociationMaximumAgeTicks >= 1 && config.AssociationMaximumAgeTicks <= 36000
                && config.ActivationObservationCount >= 1 && config.ActivationObservationCount <= 16
                && config.ActivationWindowTicks >= 1 && config.ActivationWindowTicks <= 36000
                && config.CoastAfterTicks >= 1 && config.CoastAfterTicks <= 36000
                && config.LostAfterTicks > config.CoastAfterTicks && config.LostAfterTicks <= 72000
                && config.ReacquireWindowTicks >= config.LostAfterTicks && config.ReacquireWindowTicks <= 144000
                && config.ArchiveAfterTicks >= config.ReacquireWindowTicks && config.ArchiveAfterTicks <= 1000000
                && config.ClosedRetentionTicks >= 1 && config.ClosedRetentionTicks <= 1000000
                && IsInRange(config.SmoothingAlpha, 0.0, 1.0)
                && IsInRange(config.MotionChangeThresholdMeters, 0.0, 100000.0)
                && IsInRange(config.ConfidenceGain, 0.0, 1.0)
                && IsInRange(config.ConfidenceDecayPerTick, 0.0, 1.0)
                && IsInRange(config.LostConfidenceMaximum, 0.0, 1.0)
                && IsInRange(config.MeasurementUncertaintyFloorMeters, 0.0, 100000.0)
                && IsInRange(config.UncertaintyGrowthMetersPerTick, 0.0, 100000.0)
                && IsFinite(config.UncertaintyMaximumMeters)
                && config.UncertaintyMaximumMeters >= config.MeasurementUncertaintyFloorMeters
                && config.ObservationBufferCapacity >= 1 && config.ObservationBufferCapacity <= 4096
                && config.TotalObservationBufferCapacity >= config.ObservationBufferCapacity
                && config.TotalObservationBufferCapacity <= 10000000
                && config.ObservationInboxCapacity >= 1 && config.ObservationInboxCapacity <= 1000000
                && config.ObservationDedupCapacity >= 1 && config.ObservationDedupCapacity <= 1000000
                && config.ObservationRetentionTicks >= 1 && config.ObservationRetentionTicks <= 1000000
                && config.ObservationDedupWindowTicks >= config.ObservationRetentionTicks
                && config.ObservationDedupWindowTicks <= 1000000
                && config.GlobalTrackCapacity >= 1 && config.GlobalTrackCapacity <= 100000;
            if (!valid)
            {
                AddWarning(issues, "tracking", "config.section.invalid", "The tracking settings were replaced with defaults.");
                config = defaults.Copy();
                isValid = false;
            }
        }

        private static void ValidateCommunication(
            ref CommunicationConfig config,
            CommunicationConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            bool valid = config != null
                && Enum.IsDefined(typeof(CommunicationDelayMode), config.DelayMode)
                && config.DefaultDelayTicks >= 0 && config.DefaultDelayTicks <= 36000
                && config.MinimumDelayTicks >= 0
                && config.MinimumDelayTicks <= config.DefaultDelayTicks
                && config.DefaultDelayTicks <= config.MaximumDelayTicks
                && config.MaximumDelayTicks <= 36000
                && IsInRange(config.LossProbability, 0.0, 1.0)
                && IsInRange(config.DuplicateProbability, 0.0, 1.0)
                && config.MessageTtlTicks >= 1 && config.MessageTtlTicks <= 1000000
                && config.MaxQueuedTicks >= 1 && config.MaxQueuedTicks <= config.MessageTtlTicks
                && config.DefaultDelayTicks <= config.MessageTtlTicks
                && config.MaximumDelayTicks <= config.MessageTtlTicks
                && config.QueueCapacity >= 1 && config.QueueCapacity <= 100000
                && config.DeduplicationCapacity >= 1 && config.DeduplicationCapacity <= 1000000
                && config.DeduplicationWindowTicks >= config.MessageTtlTicks
                && config.DeduplicationWindowTicks <= 1000000
                && config.MaxMessageBytes >= 256 && config.MaxMessageBytes <= 1048576
                && config.TrackReportPeriodTicks >= 1 && config.TrackReportPeriodTicks <= 36000
                && config.StaleAfterTicks >= 1 && config.StaleAfterTicks <= 100000
                && config.Links != null;

            if (valid)
            {
                var linkKeys = new HashSet<string>(StringComparer.Ordinal);
                for (int index = 0; index < config.Links.Count; index++)
                {
                    CommunicationLinkConfig link = config.Links[index];
                    if (link == null
                        || !IsStableIdentifier(link.SourceFacilityInstanceKey)
                        || !IsStableIdentifier(link.DestinationFacilityInstanceKey)
                        || string.Equals(
                            link.SourceFacilityInstanceKey,
                            link.DestinationFacilityInstanceKey,
                            StringComparison.Ordinal)
                        || !Enum.IsDefined(typeof(CommunicationConnectionState), link.ConnectionState)
                        || !linkKeys.Add(link.SourceFacilityInstanceKey + "\u001f" + link.DestinationFacilityInstanceKey))
                    {
                        valid = false;
                        AddWarning(
                            issues,
                            "communication.links[" + index + "]",
                            "config.value.invalid",
                            "Communication links require unique, distinct, valid Facility instance keys and a supported state.");
                        break;
                    }
                }
            }

            if (!valid)
            {
                AddWarning(issues, "communication", "config.section.invalid", "The communication settings were replaced with defaults.");
                config = defaults.Copy();
                isValid = false;
            }
        }

        private static void ValidateTerrain(
            GeoSimConfig config,
            GeoSimConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            TerrainConfig terrain = config.Terrain;
            bool sectionIsValid = true;
            if (terrain.Center == null)
            {
                AddWarning(issues, "terrain.center", "config.value.missing", "The terrain center was set to the geography reference origin.");
                terrain.Center = config.Geography.ReferenceOrigin;
                sectionIsValid = false;
            }
            else if (!IsInRange(terrain.Center.EllipsoidalHeightMeters, -500.0, 9000.0))
            {
                AddWarning(issues, "terrain.center.ellipsoidalHeightMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.WidthMeters, 1000.0, 64000.0))
            {
                AddWarning(issues, "terrain.widthMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.DepthMeters, 1000.0, 64000.0))
            {
                AddWarning(issues, "terrain.depthMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsValidSampleCount(terrain.SamplesEast))
            {
                AddWarning(issues, "terrain.samplesEast", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsValidSampleCount(terrain.SamplesNorth))
            {
                AddWarning(issues, "terrain.samplesNorth", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.BaseHeightOffsetMeters, -500.0, 9000.0))
            {
                AddWarning(issues, "terrain.baseHeightOffsetMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (terrain.Features == null || terrain.Features.Count > 64)
            {
                AddWarning(issues, "terrain.features", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }
            else
            {
                for (int index = 0; index < terrain.Features.Count; index++)
                {
                    if (!IsValidFeature(terrain.Features[index], terrain))
                    {
                        AddWarning(issues, "terrain.features[" + index + "]", "config.value.invalid", "The terrain settings were replaced with defaults.");
                        sectionIsValid = false;
                        break;
                    }
                }
            }

            if (terrain.GeneratedFeatureCount < 0 || terrain.GeneratedFeatureCount > 64
                || terrain.Features != null && terrain.Features.Count > 0 && terrain.GeneratedFeatureCount != 0)
            {
                AddWarning(issues, "terrain.generatedFeatureCount", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            double maximumRadius = Math.Min(terrain.WidthMeters, terrain.DepthMeters);
            if (!IsInRange(terrain.MinimumFeatureRadiusMeters, 100.0, maximumRadius))
            {
                AddWarning(issues, "terrain.minimumFeatureRadiusMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.MaximumFeatureRadiusMeters, terrain.MinimumFeatureRadiusMeters, maximumRadius))
            {
                AddWarning(issues, "terrain.maximumFeatureRadiusMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.MinimumFeatureAmplitudeMeters, -1500.0, 0.0))
            {
                AddWarning(issues, "terrain.minimumFeatureAmplitudeMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.MaximumFeatureAmplitudeMeters, 0.0, 3000.0))
            {
                AddWarning(issues, "terrain.maximumFeatureAmplitudeMeters", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.MinimumShapeExponent, 1.0, 3.0))
            {
                AddWarning(issues, "terrain.minimumShapeExponent", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!IsInRange(terrain.MaximumShapeExponent, terrain.MinimumShapeExponent, 3.0))
            {
                AddWarning(issues, "terrain.maximumShapeExponent", "config.value.outOfRange", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (string.IsNullOrWhiteSpace(terrain.ColliderLayerName)
                || string.IsNullOrWhiteSpace(terrain.ContactLayerName)
                || string.IsNullOrWhiteSpace(terrain.VisualOnlyLayerName))
            {
                AddWarning(issues, "terrain.layers", "config.value.invalid", "The terrain settings were replaced with defaults.");
                sectionIsValid = false;
            }

            if (!sectionIsValid)
            {
                config.Terrain = CreateTerrainDefaults(defaults, config.Geography.ReferenceOrigin);
                isValid = false;
            }
        }

        private static void ValidateEntityDefaults(
            ref EntityDefaultsConfig config,
            EntityDefaultsConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            bool sectionIsValid = true;
            if (!string.Equals(config.DefaultLifecycleState, "Active", StringComparison.Ordinal)
                && !string.Equals(config.DefaultLifecycleState, "Disabled", StringComparison.Ordinal))
            {
                AddWarning(issues, "entityDefaults.defaultLifecycleState", "config.value.invalid", "Entity defaults were replaced with defaults.");
                sectionIsValid = false;
            }

            if (config.Threat == null || !IsInRange(config.Threat.DisplayScale, double.Epsilon, 0.1))
            {
                AddWarning(issues, "entityDefaults.threat.displayScale", "config.value.outOfRange", "Entity defaults were replaced with defaults.");
                sectionIsValid = false;
            }

            if (config.Interceptor == null || !IsInRange(config.Interceptor.DisplayScale, double.Epsilon, 0.1))
            {
                AddWarning(issues, "entityDefaults.interceptor.displayScale", "config.value.outOfRange", "Entity defaults were replaced with defaults.");
                sectionIsValid = false;
            }

            if (config.Facility == null
                || !IsInRange(config.Facility.DisplayScale, double.Epsilon, 0.1)
                || !IsFinite(config.Facility.DefaultHeadingDegrees)
                || config.MaximumEntities < 1
                || config.MaximumEntities > 16384)
            {
                AddWarning(issues, "entityDefaults.facility", "config.value.outOfRange", "Entity defaults were replaced with defaults.");
                sectionIsValid = false;
            }
            else
            {
                config.Facility.DefaultHeadingDegrees = GeoMath.NormalizeBearingDegrees(config.Facility.DefaultHeadingDegrees);
            }

            if (!sectionIsValid)
            {
                config = defaults.Copy();
                isValid = false;
            }
        }

        private static bool IsValidFeature(TerrainFeatureDefinition feature, TerrainConfig terrain)
        {
            if (feature == null
                || !Enum.IsDefined(typeof(TerrainFeatureKind), feature.Kind)
                || !IsInRange(feature.EastMeters, -terrain.WidthMeters * 0.5, terrain.WidthMeters * 0.5)
                || !IsInRange(feature.NorthMeters, -terrain.DepthMeters * 0.5, terrain.DepthMeters * 0.5)
                || !IsInRange(feature.RadiusMeters, double.Epsilon, Math.Min(terrain.WidthMeters, terrain.DepthMeters))
                || !IsInRange(feature.ShapeExponent, 1.0, 3.0))
            {
                return false;
            }

            switch (feature.Kind)
            {
                case TerrainFeatureKind.Mountain:
                    return IsInRange(feature.AmplitudeMeters, 0.0, 3000.0);
                case TerrainFeatureKind.Valley:
                    return IsInRange(feature.AmplitudeMeters, -1500.0, 0.0);
                case TerrainFeatureKind.Rolling:
                    return IsInRange(feature.AmplitudeMeters, -250.0, 250.0);
                default:
                    return false;
            }
        }

        private static TerrainConfig CreateTerrainDefaults(GeoSimConfig defaults, GeoCoordinate referenceOrigin)
        {
            TerrainConfig terrain = defaults.Terrain.Copy();
            terrain.Center = referenceOrigin;
            return terrain;
        }

        private static bool IsValidSampleCount(int value)
        {
            if (value < 17 || value > 257)
            {
                return false;
            }

            int intervals = value - 1;
            return (intervals & (intervals - 1)) == 0;
        }

        private static bool IsInRange(double value, double minimum, double maximum)
        {
            return IsFinite(value) && value >= minimum && value <= maximum;
        }

        private static void ValidateSimulation(
            SimulationConfig config,
            SimulationConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            if (!IsFinite(config.FixedTickSeconds) || config.FixedTickSeconds < 0.02 || config.FixedTickSeconds > 0.5)
            {
                AddWarning(issues, "simulation.fixedTickSeconds", "config.value.outOfRange", "The fixed tick duration was replaced with its default.");
                config.FixedTickSeconds = defaults.FixedTickSeconds;
                isValid = false;
            }

            if (!IsFinite(config.MinimumTimeScale) || config.MinimumTimeScale < 0.25 || config.MinimumTimeScale > 4.0)
            {
                AddWarning(issues, "simulation.minimumTimeScale", "config.value.outOfRange", "The minimum time scale was replaced with its default.");
                config.MinimumTimeScale = defaults.MinimumTimeScale;
                isValid = false;
            }

            if (!IsFinite(config.MaximumTimeScale) || config.MaximumTimeScale < config.MinimumTimeScale || config.MaximumTimeScale > 4.0)
            {
                AddWarning(issues, "simulation.maximumTimeScale", "config.value.outOfRange", "The maximum time scale was replaced with its default.");
                config.MaximumTimeScale = defaults.MaximumTimeScale;
                isValid = false;
            }

            if (!IsFinite(config.InitialTimeScale)
                || config.InitialTimeScale < config.MinimumTimeScale
                || config.InitialTimeScale > config.MaximumTimeScale)
            {
                AddWarning(issues, "simulation.initialTimeScale", "config.value.outOfRange", "The initial time scale was replaced with its default.");
                isValid = false;

                if (defaults.InitialTimeScale < config.MinimumTimeScale
                    || defaults.InitialTimeScale > config.MaximumTimeScale)
                {
                    AddWarning(issues, "simulation", "config.section.inconsistent", "The simulation section was replaced with defaults because its time scale bounds exclude the default initial scale.");
                    config.FixedTickSeconds = defaults.FixedTickSeconds;
                    config.InitialTimeScale = defaults.InitialTimeScale;
                    config.MinimumTimeScale = defaults.MinimumTimeScale;
                    config.MaximumTimeScale = defaults.MaximumTimeScale;
                    config.MaximumTicksPerFrame = defaults.MaximumTicksPerFrame;
                    config.StartPaused = defaults.StartPaused;
                }
                else
                {
                    config.InitialTimeScale = defaults.InitialTimeScale;
                }
            }

            if (config.MaximumTicksPerFrame < 1 || config.MaximumTicksPerFrame > 16)
            {
                AddWarning(issues, "simulation.maximumTicksPerFrame", "config.value.outOfRange", "The frame tick limit was replaced with its default.");
                config.MaximumTicksPerFrame = defaults.MaximumTicksPerFrame;
                isValid = false;
            }
        }

        private static void ValidateRendering(
            RenderingConfig config,
            RenderingConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            if (!IsFinite(config.MetersPerUnityUnit) || config.MetersPerUnityUnit <= 0.0)
            {
                AddWarning(issues, "rendering.metersPerUnityUnit", "config.value.outOfRange", "The rendering scale was replaced with its default.");
                config.MetersPerUnityUnit = defaults.MetersPerUnityUnit;
                isValid = false;
            }

            if (!IsFinite(config.BootstrapFloorSizeMeters) || config.BootstrapFloorSizeMeters <= 0.0)
            {
                AddWarning(issues, "rendering.bootstrapFloorSizeMeters", "config.value.outOfRange", "The bootstrap floor size was replaced with its default.");
                config.BootstrapFloorSizeMeters = defaults.BootstrapFloorSizeMeters;
                isValid = false;
            }
        }

        private static bool IsValidLogLevel(string value)
        {
            return string.Equals(value, "Trace", StringComparison.Ordinal)
                || string.Equals(value, "Debug", StringComparison.Ordinal)
                || string.Equals(value, "Information", StringComparison.Ordinal)
                || string.Equals(value, "Warning", StringComparison.Ordinal)
                || string.Equals(value, "Error", StringComparison.Ordinal);
        }

        private static bool IsStableIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64 || !IsLowerAsciiAlphaNumeric(value[0]))
            {
                return false;
            }

            for (int index = 1; index < value.Length; index++)
            {
                char character = value[index];
                if (!IsLowerAsciiAlphaNumeric(character) && character != '.' && character != '_' && character != '-')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsLowerAsciiAlphaNumeric(char value)
        {
            return value >= 'a' && value <= 'z' || value >= '0' && value <= '9';
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static void AddWarning(IList<ConfigIssue> issues, string key, string code, string message)
        {
            issues.Add(new ConfigIssue(key, code, ConfigIssueSeverity.Warning, message));
        }

        private static void AddError(IList<ConfigIssue> issues, string key, string code, string message)
        {
            issues.Add(new ConfigIssue(key, code, ConfigIssueSeverity.Error, message));
        }
    }
}

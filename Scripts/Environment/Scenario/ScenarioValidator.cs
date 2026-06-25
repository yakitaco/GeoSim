using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using GeoSim.Configuration;
using GeoSim.Domain.Entities;
using GeoSim.Environment;
using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Validates scenario references, limits, paths, and terrain coverage before spawning.</summary>
    public sealed class ScenarioValidator
    {
        private readonly GeodesicCalculator _geodesicCalculator;

        /// <summary>Initializes the validator with the approved WGS84 geodesic service.</summary>
        /// <param name="geodesicCalculator">Geodesic calculation boundary.</param>
        public ScenarioValidator(GeodesicCalculator geodesicCalculator)
        {
            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
        }

        /// <summary>Validates a complete scenario graph without allocating World entity identifiers.</summary>
        /// <param name="definition">Immutable authored scenario data.</param>
        /// <param name="config">Validated runtime configuration.</param>
        /// <param name="terrain">Ready terrain provider when terrain is required.</param>
        /// <returns>A domain-ready plan or actionable issues.</returns>
        public ScenarioValidationResult Validate(
            ScenarioDefinition definition,
            GeoSimConfig config,
            TerrainHeightProvider terrain)
        {
            return ValidateCore(definition, config, terrain, true);
        }

        /// <summary>Validates scenario structure and static references before World creation.</summary>
        public ScenarioValidationResult ValidateStatic(ScenarioDefinition definition, GeoSimConfig config)
        {
            return ValidateCore(definition, config, null, false);
        }

        private ScenarioValidationResult ValidateCore(
            ScenarioDefinition definition,
            GeoSimConfig config,
            TerrainHeightProvider terrain,
            bool validateTerrain)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            var issues = new List<ScenarioValidationIssue>();
            var entityDefinitions = new Dictionary<string, EntityDefinition>(StringComparer.Ordinal);
            var entityData = new Dictionary<string, ScenarioEntityDefinition>(StringComparer.Ordinal);
            var profiles = new Dictionary<MovementProfileId, MovementProfileDefinition>();
            var profileData = new Dictionary<string, MovementProfileDefinition>(StringComparer.Ordinal);
            var instanceKeys = new Dictionary<string, ScenarioEntityInstance>(StringComparer.Ordinal);
            var instances = new List<ValidatedScenarioInstance>();
            var eventIds = new HashSet<string>(StringComparer.Ordinal);
            var eventSequences = new HashSet<string>(StringComparer.Ordinal);

            ValidateHeader(definition, issues);
            if (definition.EntityInstances.Count > config.EntityDefaults.MaximumEntities)
            {
                Add(issues, "entityInstances", "scenario.entity.capacity", "Scenario entity count exceeds the configured world capacity.");
            }

            for (int index = 0; index < definition.EntityDefinitions.Count; index++)
            {
                ScenarioEntityDefinition item = definition.EntityDefinitions[index];
                string path = "entityDefinitions[" + index + "]";
                if (item == null || !IsStableIdentifier(item.DefinitionId))
                {
                    Add(issues, path + ".definitionId", "scenario.id.invalid", "A stable definition identifier is required.");
                    continue;
                }

                if (entityData.ContainsKey(item.DefinitionId))
                {
                    Add(issues, path + ".definitionId", "scenario.id.duplicate", "Definition identifiers must be unique.");
                    continue;
                }

                if (!IsDisplayText(item.DisplayName) || !IsStableIdentifier(item.DisplayKey))
                {
                    Add(issues, path, "scenario.definition.invalid", "A valid display name and stable display key are required.");
                    continue;
                }

                EntityDefinition domainDefinition = CreateEntityDefinition(item, path, issues);
                if (domainDefinition == null)
                {
                    continue;
                }

                entityData.Add(item.DefinitionId, item);
                entityDefinitions.Add(item.DefinitionId, domainDefinition);
            }

            for (int index = 0; index < definition.MovementProfiles.Count; index++)
            {
                MovementProfileDefinition profile = definition.MovementProfiles[index];
                string path = "movementProfiles[" + index + "]";
                if (profile == null || !IsStableIdentifier(profile.ProfileId))
                {
                    Add(issues, path + ".profileId", "scenario.id.invalid", "A stable movement profile identifier is required.");
                    continue;
                }

                if (profileData.ContainsKey(profile.ProfileId))
                {
                    Add(issues, path + ".profileId", "scenario.id.duplicate", "Movement profile identifiers must be unique.");
                    continue;
                }

                if (!string.Equals(profile.Kind, "WaypointPath", StringComparison.Ordinal)
                    || profile.Waypoints.Count < 1
                    || profile.Waypoints.Count > config.Movement.MaximumWaypointsPerProfile)
                {
                    Add(issues, path, "scenario.profile.invalid", "The profile kind or waypoint count is unsupported.");
                    continue;
                }

                long duration = 0;
                bool valid = true;
                for (int waypointIndex = 0; waypointIndex < profile.Waypoints.Count; waypointIndex++)
                {
                    WaypointDefinition waypoint = profile.Waypoints[waypointIndex];
                    if (waypoint == null || waypoint.Position == null
                        || waypoint.TravelTicks < 1
                        || waypoint.TravelTicks > config.Movement.MaximumProfileDurationTicks
                        || waypoint.HoldTicks < 0
                        || waypoint.HoldTicks > config.Movement.MaximumProfileDurationTicks)
                    {
                        Add(issues, path + ".waypoints[" + waypointIndex + "]", "scenario.waypoint.invalid", "Waypoint coordinates and integer durations are outside the configured limits.");
                        valid = false;
                        continue;
                    }

                    try
                    {
                        duration = checked(duration + waypoint.TravelTicks + waypoint.HoldTicks);
                    }
                    catch (OverflowException)
                    {
                        Add(issues, path + ".waypoints", "scenario.profile.duration", "Profile duration overflowed its integer tick range.");
                        valid = false;
                        break;
                    }

                    if (duration > config.Movement.MaximumProfileDurationTicks)
                    {
                        Add(issues, path + ".waypoints", "scenario.profile.duration", "Total waypoint duration exceeds the configured profile limit.");
                        valid = false;
                        break;
                    }
                }

                if (valid)
                {
                    profileData.Add(profile.ProfileId, profile);
                    profiles.Add(new MovementProfileId(profile.ProfileId), profile);
                }
            }

            for (int index = 0; index < definition.EntityInstances.Count; index++)
            {
                ScenarioEntityInstance instance = definition.EntityInstances[index];
                string path = "entityInstances[" + index + "]";
                if (instance == null || !IsStableIdentifier(instance.InstanceKey))
                {
                    Add(issues, path + ".instanceKey", "scenario.id.invalid", "A stable instance key is required.");
                    continue;
                }

                if (instanceKeys.ContainsKey(instance.InstanceKey))
                {
                    Add(issues, path + ".instanceKey", "scenario.id.duplicate", "Instance keys must be unique.");
                    continue;
                }

                instanceKeys.Add(instance.InstanceKey, instance);
                if (!entityDefinitions.ContainsKey(instance.DefinitionId))
                {
                    Add(issues, path + ".definitionId", "scenario.reference.missing", "The entity definition reference does not exist.");
                    continue;
                }

                if (instance.InitialPosition == null)
                {
                    Add(issues, path + ".initialPosition", "scenario.coordinate.missing", "An initial WGS84 coordinate is required.");
                    continue;
                }

                if (instance.SpawnTick < 0 || instance.SpawnTick > config.Scenario.MaximumDurationTicks
                    || instance.MovementStartDelayTicks < 0
                    || instance.MovementStartDelayTicks > config.Scenario.MaximumDurationTicks)
                {
                    Add(issues, path, "scenario.tick.outOfRange", "Spawn tick and movement delay must be within the scenario duration.");
                    continue;
                }

                long movementStartTick;
                try
                {
                    movementStartTick = checked(instance.SpawnTick + instance.MovementStartDelayTicks);
                }
                catch (OverflowException)
                {
                    Add(issues, path + ".movementStartDelayTicks", "scenario.tick.overflow", "Movement start tick exceeds the supported range.");
                    continue;
                }

                if (movementStartTick > config.Scenario.MaximumDurationTicks)
                {
                    Add(issues, path + ".movementStartDelayTicks", "scenario.tick.outOfRange", "Movement start exceeds the scenario duration.");
                }

                ScenarioEntityDefinition sourceDefinition = entityData[instance.DefinitionId];
                bool facility = IsFacilityKind(sourceDefinition.Kind);
                if (instance.GroundSnap && (!facility || !definition.RequiresTerrain))
                {
                    Add(issues, path + ".groundSnap", "scenario.groundSnap.invalid", "Ground snap requires a facility and terrain-required scenario.");
                    continue;
                }

                if (instance.MovementProfileId != null && !profileData.ContainsKey(instance.MovementProfileId))
                {
                    Add(issues, path + ".movementProfileId", "scenario.reference.missing", "The movement profile reference does not exist.");
                    continue;
                }

                if (facility && instance.MovementProfileId != null)
                {
                    Add(issues, path + ".movementProfileId", "scenario.facility.movement", "Facility instances cannot use a movement profile.");
                    continue;
                }

                if (instance.MovementProfileId != null
                    && !string.Equals(config.EntityDefaults.DefaultLifecycleState, "Active", StringComparison.Ordinal))
                {
                    Add(issues, path + ".movementProfileId", "scenario.entity.inactive", "Moving entities require the configured initial lifecycle state to be Active.");
                }

                GeoCoordinate effectivePosition = instance.InitialPosition;
                if (validateTerrain && (definition.RequiresTerrain || instance.GroundSnap))
                {
                    if (!TryGetTerrainHeight(terrain, instance.InitialPosition, path + ".initialPosition", issues, out double height))
                    {
                        continue;
                    }

                    if (instance.GroundSnap)
                    {
                        effectivePosition = new GeoCoordinate(
                            instance.InitialPosition.LatitudeDegrees,
                            instance.InitialPosition.LongitudeDegrees,
                            height);
                    }
                }

                if (instance.MovementProfileId != null)
                {
                    MovementProfileDefinition profile = profileData[instance.MovementProfileId];
                    try
                    {
                        var compiled = new WaypointPathProfile(
                            new MovementProfileId(profile.ProfileId),
                            effectivePosition,
                            profile,
                            _geodesicCalculator);
                        long completionTick;
                        try
                        {
                            completionTick = checked(movementStartTick + compiled.TotalDurationTicks);
                        }
                        catch (OverflowException)
                        {
                            Add(issues, path + ".movementProfileId", "scenario.profile.duration", "Movement completion exceeds the supported tick range.");
                            continue;
                        }

                        if (completionTick > config.Scenario.MaximumDurationTicks)
                        {
                            Add(issues, path + ".movementProfileId", "scenario.profile.duration", "Movement completion exceeds the scenario duration limit.");
                        }
                    }
                    catch (ArgumentException exception)
                    {
                        Add(issues, path + ".movementProfileId", "scenario.profile.invalid", exception.Message);
                        continue;
                    }
                    catch (ArithmeticException exception)
                    {
                        Add(issues, path + ".movementProfileId", "scenario.profile.geodesic", exception.Message);
                        continue;
                    }

                    if (validateTerrain && definition.RequiresTerrain)
                    {
                        for (int waypointIndex = 0; waypointIndex < profile.Waypoints.Count; waypointIndex++)
                        {
                            WaypointDefinition waypoint = profile.Waypoints[waypointIndex];
                            if (waypoint != null && waypoint.Position != null)
                            {
                                double ignoredHeight;
                                TryGetTerrainHeight(terrain, waypoint.Position, path + ".movementProfileId.waypoints[" + waypointIndex + "]", issues, out ignoredHeight);
                            }
                        }
                    }
                }

                instances.Add(new ValidatedScenarioInstance(instance, effectivePosition, index));
            }

            ValidateEventsAndEndCondition(definition, config, instanceKeys, profileData, eventIds, eventSequences, issues);

            if (issues.Count > 0)
            {
                return new ScenarioValidationResult(null, issues);
            }

            var readOnlyEntityDefinitions = new ReadOnlyDictionary<string, EntityDefinition>(entityDefinitions);
            var readOnlyProfiles = new ReadOnlyDictionary<MovementProfileId, MovementProfileDefinition>(profiles);
            return new ScenarioValidationResult(
                new ScenarioPlan(definition, readOnlyEntityDefinitions, readOnlyProfiles, instances.AsReadOnly()),
                issues);
        }

        private static void ValidateHeader(ScenarioDefinition definition, IList<ScenarioValidationIssue> issues)
        {
            if (definition.SchemaVersion != 1)
            {
                Add(issues, "schemaVersion", "scenario.version.unsupported", "Only scenario schema version 1 is supported.");
            }

            if (!IsStableIdentifier(definition.ScenarioId))
            {
                Add(issues, "scenarioId", "scenario.id.invalid", "Scenario identifier does not match the stable identifier grammar.");
            }

            if (!IsDisplayText(definition.DisplayName))
            {
                Add(issues, "displayName", "scenario.name.invalid", "Scenario display name must contain 1 to 128 characters.");
            }

            if (definition.GeographicReferenceOrigin == null)
            {
                Add(issues, "geographicReferenceOrigin", "scenario.coordinate.missing", "A WGS84 scenario origin is required.");
            }

            if (definition.EntityDefinitions.Count == 0)
            {
                Add(issues, "entityDefinitions", "scenario.definition.empty", "At least one entity definition is required.");
            }
        }

        private static EntityDefinition CreateEntityDefinition(
            ScenarioEntityDefinition source,
            string path,
            IList<ScenarioValidationIssue> issues)
        {
            var id = new EntityDefinitionId(source.DefinitionId);
            switch (source.Kind)
            {
                case "BallisticThreatEntity":
                    return new ThreatDefinition(id, ThreatKind.Ballistic, source.DisplayName, source.DisplayKey);
                case "InterceptorEntity":
                    return new InterceptorDefinition(id, source.DisplayName, source.DisplayKey);
                case "RadarFacility":
                    return new FacilityDefinition(id, FacilityKind.Radar, source.DisplayName, source.DisplayKey);
                case "CommandCenterFacility":
                    return new FacilityDefinition(id, FacilityKind.CommandCenter, source.DisplayName, source.DisplayKey);
                case "LauncherFacility":
                    return new FacilityDefinition(id, FacilityKind.Launcher, source.DisplayName, source.DisplayKey);
                default:
                    Add(issues, path + ".kind", "scenario.kind.unsupported", "The entity kind is not supported by the scenario contract.");
                    return null;
            }
        }

        private static void ValidateEventsAndEndCondition(
            ScenarioDefinition definition,
            GeoSimConfig config,
            IDictionary<string, ScenarioEntityInstance> instances,
            IDictionary<string, MovementProfileDefinition> profiles,
            ISet<string> eventIds,
            ISet<string> eventSequences,
            IList<ScenarioValidationIssue> issues)
        {
            if (definition.Events.Count > config.Scenario.MaximumScheduledEvents)
            {
                Add(issues, "events", "scenario.event.limit", "Event count exceeds the configured limit.");
            }

            var eventOrder = new List<int>(definition.Events.Count);
            for (int index = 0; index < definition.Events.Count; index++)
            {
                eventOrder.Add(index);
            }

            eventOrder.Sort((leftIndex, rightIndex) =>
            {
                ScenarioEventDefinition left = definition.Events[leftIndex];
                ScenarioEventDefinition right = definition.Events[rightIndex];
                if (left == null || right == null)
                {
                    return left == null ? right == null ? leftIndex.CompareTo(rightIndex) : 1 : -1;
                }

                int tickOrder = left.DueTick.CompareTo(right.DueTick);
                return tickOrder != 0 ? tickOrder : left.Sequence.CompareTo(right.Sequence);
            });

            var actionStates = new Dictionary<string, MovementState>(StringComparer.Ordinal);
            bool hasEndEvent = false;
            foreach (int index in eventOrder)
            {
                ScenarioEventDefinition item = definition.Events[index];
                string path = "events[" + index + "]";
                if (item == null
                    || !IsStableIdentifier(item.EventId)
                    || !Enum.IsDefined(typeof(ScenarioEventKind), item.Kind))
                {
                    Add(issues, path, "scenario.event.invalid", "A stable event identifier and supported event kind are required.");
                    continue;
                }

                if (!eventIds.Add(item.EventId))
                {
                    Add(issues, path + ".eventId", "scenario.id.duplicate", "Scenario event identifiers must be unique.");
                }

                if (item.DueTick < 1 || item.DueTick > config.Scenario.MaximumDurationTicks || item.Sequence < 0)
                {
                    Add(issues, path, "scenario.event.range", "Event tick and sequence are outside their valid range.");
                }

                if (!eventSequences.Add(item.DueTick.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + item.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                {
                    Add(issues, path + ".sequence", "scenario.event.sequence.duplicate", "Events on the same tick require unique sequence values.");
                }

                if (item.Kind == ScenarioEventKind.EndScenario)
                {
                    hasEndEvent = true;
                    if (item.InstanceKey != null)
                    {
                        Add(issues, path + ".instanceKey", "scenario.event.payload.invalid", "EndScenario does not accept an entity target.");
                    }

                    continue;
                }

                if (item.InstanceKey == null || !instances.TryGetValue(item.InstanceKey, out ScenarioEntityInstance target))
                {
                    Add(issues, path + ".instanceKey", "scenario.reference.missing", "A movement action must reference a known scenario instance.");
                    continue;
                }

                if (target.MovementProfileId == null)
                {
                    Add(issues, path + ".instanceKey", "scenario.event.target.invalid", "Movement actions require a moving entity instance.");
                    continue;
                }

                if (target.SpawnTick > item.DueTick)
                {
                    Add(issues, path + ".dueTick", "scenario.event.target.future", "The target instance is not spawned by the event due tick.");
                }

                long movementStartTick;
                try
                {
                    movementStartTick = checked(target.SpawnTick + target.MovementStartDelayTicks);
                }
                catch (OverflowException)
                {
                    Add(issues, path + ".dueTick", "scenario.event.target.notStarted", "The target movement start tick exceeds the supported range.");
                    continue;
                }

                if (!profiles.ContainsKey(target.MovementProfileId))
                {
                    Add(issues, path + ".instanceKey", "scenario.reference.missing", "The target movement profile is not defined.");
                }

                MovementState actionState;
                if (!actionStates.TryGetValue(item.InstanceKey, out actionState))
                {
                    actionState = MovementState.Ready;
                }

                if (movementStartTick <= item.DueTick && actionState == MovementState.Ready)
                {
                    actionState = MovementState.Running;
                }

                switch (item.Kind)
                {
                    case ScenarioEventKind.PauseMovement:
                        if (actionState != MovementState.Running)
                        {
                            Add(issues, path, "scenario.event.action.invalidState", "PauseMovement requires a running profile.");
                        }
                        else
                        {
                            actionState = MovementState.Paused;
                        }

                        break;
                    case ScenarioEventKind.ResumeMovement:
                        if (actionState != MovementState.Paused)
                        {
                            Add(issues, path, "scenario.event.action.invalidState", "ResumeMovement requires a paused profile.");
                        }
                        else
                        {
                            actionState = MovementState.Running;
                        }

                        break;
                    case ScenarioEventKind.CancelMovement:
                        if (actionState == MovementState.Cancelled)
                        {
                            break;
                        }

                        if (actionState != MovementState.Ready
                            && actionState != MovementState.Running
                            && actionState != MovementState.Paused)
                        {
                            Add(issues, path, "scenario.event.action.invalidState", "CancelMovement requires a non-terminal profile.");
                        }
                        else
                        {
                            actionState = MovementState.Cancelled;
                            if (movementStartTick > item.DueTick)
                            {
                                Add(issues, path + ".dueTick", "scenario.event.action.cancelBeforeStart", "A profile cannot be cancelled before its scheduled start.");
                            }
                        }

                        break;
                }

                actionStates[item.InstanceKey] = actionState;
            }

            if (definition.EndCondition == null)
            {
                Add(issues, "endCondition", "scenario.endCondition.missing", "A scenario end condition is required.");
                return;
            }

            switch (definition.EndCondition.Kind)
            {
                case ScenarioEndConditionKind.ExplicitEvent:
                    if (!hasEndEvent)
                    {
                        Add(issues, "endCondition", "scenario.endCondition.event.missing", "ExplicitEvent requires an EndScenario event.");
                    }

                    break;
                case ScenarioEndConditionKind.AtTick:
                    if (definition.EndCondition.DueTick < 1 || definition.EndCondition.DueTick > config.Scenario.MaximumDurationTicks)
                    {
                        Add(issues, "endCondition.dueTick", "scenario.endCondition.range", "AtTick must be within the configured scenario duration.");
                    }

                    break;
                case ScenarioEndConditionKind.AllMovementProfilesTerminal:
                    break;
                default:
                    Add(issues, "endCondition.kind", "scenario.endCondition.invalid", "The end condition kind is unsupported.");
                    break;
            }

            bool hasMovingInstance = false;
            foreach (ScenarioEntityInstance instance in instances.Values)
            {
                if (instance.MovementProfileId != null)
                {
                    hasMovingInstance = true;
                    break;
                }
            }

            if (!hasMovingInstance && !hasEndEvent && definition.EndCondition.Kind != ScenarioEndConditionKind.AtTick)
            {
                Add(issues, "endCondition", "scenario.endCondition.required", "A scenario without movement requires an explicit end event or an AtTick condition.");
            }
        }

        private static bool TryGetTerrainHeight(
            TerrainHeightProvider terrain,
            GeoCoordinate coordinate,
            string path,
            IList<ScenarioValidationIssue> issues,
            out double height)
        {
            height = 0.0;
            if (terrain == null)
            {
                Add(issues, path, "scenario.terrain.notReady", "Terrain coverage is required but no height provider is ready.");
                return false;
            }

            TerrainHeightResult result = terrain.TryGetHeight(coordinate);
            if (result.Status == TerrainHeightStatus.NotReady)
            {
                Add(issues, path, "scenario.terrain.notReady", "Terrain height data is not ready.");
                return false;
            }

            if (result.Status == TerrainHeightStatus.OutsideTerrain)
            {
                Add(issues, path, "scenario.terrain.outside", "The coordinate is outside ready terrain coverage.");
                return false;
            }

            height = result.EllipsoidalHeightMeters;
            return true;
        }

        private static bool IsFacilityKind(string kind)
        {
            return string.Equals(kind, "RadarFacility", StringComparison.Ordinal)
                || string.Equals(kind, "CommandCenterFacility", StringComparison.Ordinal)
                || string.Equals(kind, "LauncherFacility", StringComparison.Ordinal);
        }

        /// <summary>Checks the stable lowercase ASCII identifier grammar used by Scenario data.</summary>
        public static bool IsStableIdentifier(string value)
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

        private static bool IsDisplayText(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.Length <= 128;
        }

        private static bool IsLowerAsciiAlphaNumeric(char value)
        {
            return value >= 'a' && value <= 'z' || value >= '0' && value <= '9';
        }

        private static void Add(IList<ScenarioValidationIssue> issues, string path, string code, string message)
        {
            issues.Add(new ScenarioValidationIssue(path, code, message));
        }
    }
}

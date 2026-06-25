using System;
using System.Collections.Generic;
using System.IO;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Domain.Scenario;
using GeoSim.Geography;
using NUnit.Framework;

namespace GeoSim.Tests.EditMode
{
    public sealed class ScenarioDomainTests
    {
        [Test]
        public void WaypointProfilePreservesTravelHoldAndExactTerminalCoordinate()
        {
            var start = new GeoCoordinate(0.0, 0.0, 0.0);
            var destination = new GeoCoordinate(0.0, 1.0, 100.0);
            var definition = new MovementProfileDefinition(
                "path.demo",
                "WaypointPath",
                new[] { new WaypointDefinition(destination, 2, 2) });
            var profile = new WaypointPathProfile(
                new MovementProfileId("path.demo"),
                start,
                definition,
                new GeodesicCalculator());

            MovementEvaluation midway = profile.Evaluate(1.0);
            MovementEvaluation reached = profile.Evaluate(2.0);
            MovementEvaluation held = profile.Evaluate(3.0);
            MovementEvaluation completed = profile.Evaluate(4.0);

            Assert.That(midway.Position.LongitudeDegrees, Is.EqualTo(0.5).Within(1e-8));
            Assert.That(midway.Position.EllipsoidalHeightMeters, Is.EqualTo(50.0).Within(1e-8));
            Assert.That(reached.Position, Is.EqualTo(destination));
            Assert.That(reached.ReachedWaypointCount, Is.EqualTo(1));
            Assert.That(reached.IsCompleted, Is.False);
            Assert.That(held.Position, Is.EqualTo(destination));
            Assert.That(held.IsCompleted, Is.False);
            Assert.That(completed.Position, Is.EqualTo(destination));
            Assert.That(completed.IsCompleted, Is.True);
        }

        [Test]
        public void CoincidentHorizontalWaypointInterpolatesOnlyEllipsoidalHeight()
        {
            var start = new GeoCoordinate(10.0, 20.0, 100.0);
            var destination = new GeoCoordinate(10.0, 20.0, 300.0);
            var profile = new WaypointPathProfile(
                new MovementProfileId("path.vertical"),
                start,
                new MovementProfileDefinition(
                    "path.vertical",
                    "WaypointPath",
                    new[] { new WaypointDefinition(destination, 2, 0) }),
                new GeodesicCalculator());

            GeoCoordinate midpoint = profile.Evaluate(1.0).Position;

            Assert.That(midpoint.LatitudeDegrees, Is.EqualTo(start.LatitudeDegrees));
            Assert.That(midpoint.LongitudeDegrees, Is.EqualTo(start.LongitudeDegrees));
            Assert.That(midpoint.EllipsoidalHeightMeters, Is.EqualTo(200.0));
        }

        [Test]
        public void WaypointProfileRejectsInvalidDurationsAndUnsupportedGeodesicLegs()
        {
            var geodesic = new GeodesicCalculator();
            var start = new GeoCoordinate(0.0, 0.0, 0.0);
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaypointPathProfile(
                new MovementProfileId("path.invalid"),
                start,
                new MovementProfileDefinition(
                    "path.invalid",
                    "WaypointPath",
                    new[] { new WaypointDefinition(new GeoCoordinate(1.0, 1.0, 0.0), 0, 0) }),
                geodesic));
            Assert.Throws<ArithmeticException>(() => new WaypointPathProfile(
                new MovementProfileId("path.unsupported"),
                new GeoCoordinate(90.0, 0.0, 0.0),
                new MovementProfileDefinition(
                    "path.unsupported",
                    "WaypointPath",
                    new[] { new WaypointDefinition(new GeoCoordinate(0.0, 30.0, 0.0), 1, 0) }),
                geodesic));
        }

        [Test]
        public void ScenarioValidatorRejectsDuplicateKeysMissingReferencesAndUncoveredTerrain()
        {
            GeoSimConfig config = new GeoSimDefaultConfig().CreateDefaults();
            var validator = new ScenarioValidator(new GeodesicCalculator());
            ScenarioDefinition valid = CreateScenario(false);
            ScenarioValidationResult validResult = validator.Validate(valid, config, null);
            Assert.That(validResult.IsValid, Is.True, FormatIssues(validResult));
            Assert.That(validator.ValidateStatic(CreateScenario(true), config).IsValid, Is.True);

            var invalidAction = new ScenarioDefinition(
                1,
                "scenario.action",
                "Invalid action",
                valid.GeographicReferenceOrigin,
                false,
                valid.EntityDefinitions,
                valid.MovementProfiles,
                valid.EntityInstances,
                new[]
                {
                    new ScenarioEventDefinition("event.resume", 1, 0, ScenarioEventKind.ResumeMovement, "threat-a")
                },
                new ScenarioEndCondition(ScenarioEndConditionKind.AtTick, 10));
            ScenarioValidationResult invalidActionResult = validator.Validate(invalidAction, config, null);
            Assert.That(invalidActionResult.IsValid, Is.False);
            Assert.That(invalidActionResult.Issues, Has.Some.Matches<ScenarioValidationIssue>(issue => issue.Code == "scenario.event.action.invalidState"));

            var duplicate = new ScenarioDefinition(
                1,
                "scenario.demo",
                "Demo",
                valid.GeographicReferenceOrigin,
                false,
                valid.EntityDefinitions,
                valid.MovementProfiles,
                new[]
                {
                    valid.EntityInstances[0],
                    new ScenarioEntityInstance("threat-a", "threat.demo", new GeoCoordinate(1.0, 1.0, 0.0), false, 0, "path.demo")
                },
                valid.Events,
                valid.EndCondition);
            Assert.That(validator.Validate(duplicate, config, null).IsValid, Is.False);

            var missingReference = new ScenarioDefinition(
                1,
                "scenario.missing",
                "Missing reference",
                valid.GeographicReferenceOrigin,
                false,
                valid.EntityDefinitions,
                valid.MovementProfiles,
                new[] { new ScenarioEntityInstance("threat-b", "unknown.definition", new GeoCoordinate(0.0, 0.0, 0.0), false, 0) },
                Array.Empty<ScenarioEventDefinition>(),
                new ScenarioEndCondition(ScenarioEndConditionKind.AtTick, 1));
            Assert.That(validator.Validate(missingReference, config, null).IsValid, Is.False);

            ScenarioValidationResult uncovered = validator.Validate(CreateScenario(true), config, null);
            Assert.That(uncovered.IsValid, Is.False);
            Assert.That(uncovered.Issues, Has.Some.Matches<ScenarioValidationIssue>(issue => issue.Code == "scenario.terrain.notReady"));
        }

        [Test]
        public void ScenarioJsonCodecRejectsUnknownDuplicateAndUnsupportedSchema()
        {
            var codec = new ScenarioJsonCodec();
            const string json = "{\"schemaVersion\":1,\"scenarioId\":\"scenario.demo\",\"displayName\":\"Demo\","
                + "\"requiresTerrain\":false,\"geographicReferenceOrigin\":{\"latitudeDegrees\":0,\"longitudeDegrees\":0,\"ellipsoidalHeightMeters\":0},"
                + "\"entityDefinitions\":[{\"definitionId\":\"threat.demo\",\"kind\":\"BallisticThreatEntity\",\"displayName\":\"Threat\",\"displayKey\":\"entity.threat\"}],"
                + "\"movementProfiles\":[],\"entityInstances\":[],\"events\":[],\"endCondition\":{\"kind\":\"AtTick\",\"dueTick\":10}}";

            ScenarioDefinition decoded = codec.Deserialize(json);
            Assert.That(decoded.ScenarioId, Is.EqualTo("scenario.demo"));
            Assert.That(decoded.RequiresTerrain, Is.False);

            Assert.Throws<FormatException>(() => codec.Deserialize(json.Substring(0, json.Length - 1) + ",\"unexpected\":true}"));
            Assert.Throws<FormatException>(() => codec.Deserialize(json.Replace("\"displayName\":\"Demo\"", "\"displayName\":\"Demo\",\"displayName\":\"Again\"")));
            Assert.Throws<UnsupportedScenarioVersionException>(() => codec.Deserialize(json.Replace("\"schemaVersion\":1", "\"schemaVersion\":2")));
            Assert.Throws<FormatException>(() => codec.Deserialize(json.Replace("\"dueTick\":10", "\"dueTick\":0.5")));
        }

        [Test]
        public void ScenarioRepositoryReturnsTypedMissingAndDocumentErrors()
        {
            var codec = new ScenarioJsonCodec();
            var missingRepository = new ScenarioRepository(new MemoryScenarioStorage(null), codec);
            Assert.That(missingRepository.Load("../scenario.demo").Status, Is.EqualTo(ScenarioLoadStatus.InvalidIdentifier));
            Assert.That(missingRepository.Load("scenario.demo").Status, Is.EqualTo(ScenarioLoadStatus.Missing));

            const string mismatchedDocument = "{\"schemaVersion\":1,\"scenarioId\":\"scenario.other\",\"displayName\":\"Demo\","
                + "\"requiresTerrain\":false,\"geographicReferenceOrigin\":{\"latitudeDegrees\":0,\"longitudeDegrees\":0,\"ellipsoidalHeightMeters\":0},"
                + "\"entityDefinitions\":[],\"movementProfiles\":[],\"entityInstances\":[],\"events\":[],"
                + "\"endCondition\":{\"kind\":\"AtTick\",\"dueTick\":10}}";
            var mismatchRepository = new ScenarioRepository(new MemoryScenarioStorage(mismatchedDocument), codec);
            Assert.That(mismatchRepository.Load("scenario.demo").Status, Is.EqualTo(ScenarioLoadStatus.InvalidDocument));
        }

        [Test]
        public void ScenarioSampleLoadsAndValidatesAgainstConfiguredTerrain()
        {
            string scenarioPath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets",
                "GeoSim",
                "Config",
                "Scenarios",
                "scenario.fictional-demo-01.json");
            string configPath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets",
                "GeoSim",
                "Config",
                "geosim.config.sample.json");
            ScenarioDefinition scenario = new ScenarioJsonCodec().Deserialize(File.ReadAllText(scenarioPath));
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = new ConfigJsonCodec(defaults).Deserialize(
                File.ReadAllText(configPath),
                out IReadOnlyList<string> unknownKeys);
            Assert.That(unknownKeys, Is.Empty);
            ConfigValidationResult configValidation = new ConfigValidator(defaults).ValidateAndNormalize(config);
            Assert.That(configValidation.IsValid, Is.True);
            config = configValidation.NormalizedConfig;
            SimulationWorld world = CreateWorld(config);
            var terrain = new GeoSim.Environment.TerrainService(world, new GeodesicCalculator());

            Assert.That(terrain.BuildInitial(config.Terrain).Status, Is.EqualTo(GeoSim.Environment.TerrainBuildStatus.Built));
            ScenarioValidationResult validation = new ScenarioValidator(new GeodesicCalculator())
                .Validate(scenario, config, terrain.GetHeightProvider());

            Assert.That(validation.IsValid, Is.True, FormatIssues(validation));
            Assert.That(validation.Plan.Instances, Has.Count.EqualTo(3));
            world.Dispose();
        }

        [Test]
        public void MovementControllerAdvancesOnlyOnFixedTicksAndKeepsTruthCoordinate()
        {
            GeoSimConfig config = new GeoSimDefaultConfig().CreateDefaults();
            config.Simulation.StartPaused = true;
            var logSink = new MemoryLogSink();
            SimulationWorld world = CreateWorld(config, logSink);
            ScenarioValidationResult validation = new ScenarioValidator(new GeodesicCalculator())
                .Validate(CreateScenario(false), config, null);
            Assert.That(validation.IsValid, Is.True, FormatIssues(validation));

            var factory = new EntityFactory(world, config);
            EntityCreationResult created = factory.Create(
                validation.Plan.EntityDefinitions["threat.demo"],
                validation.Plan.Instances[0].InitialPosition);
            Assert.That(created.Succeeded, Is.True);
            var movement = new MovementController(world, validation.Plan, config.Movement, new GeodesicCalculator());
            Assert.That(movement.Attach(created.Entity, new MovementProfileId("path.demo")).Succeeded, Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => movement.SetPlaybackSpeedScale(created.Entity.Id, double.NaN));
            Assert.That(
                movement.SetPlaybackSpeedScale(created.Entity.Id, config.Movement.MaximumPlaybackSpeedScale + 0.01).Status,
                Is.EqualTo(MovementCommandStatus.InvalidPlaybackSpeedScale));
            Assert.That(movement.Pause(created.Entity.Id).Status, Is.EqualTo(MovementCommandStatus.InvalidState));
            Assert.That(movement.Start(created.Entity.Id, new MovementProfileId("path.demo")).Succeeded, Is.True);
            SimulationEventId? startedEventId = null;
            using (world.EventBus.Subscribe<MovementStartedEvent>(
                simulationEvent => startedEventId = simulationEvent.EventId))
            {
                world.Loop.RegisterSystem(movement);
                world.Start();

                Assert.That(world.StepOnce(), Is.True);
            }

            SimulationLogRecord startedLog = logSink.Records.Find(
                record => record.Code == "P3.Movement.Started");
            Assert.That(startedEventId.HasValue, Is.True);
            Assert.That(startedLog, Is.Not.Null);
            Assert.That(startedLog.EventId, Is.EqualTo(startedEventId));
            GeoCoordinate afterOneTick = created.Entity.Position;
            Assert.That(afterOneTick, Is.Not.EqualTo(validation.Plan.Instances[0].InitialPosition));
            Assert.That(created.Entity.UpdatedAtSeconds, Is.EqualTo(world.Clock.SimulationTimeSeconds));
            Assert.That(movement.Pause(created.Entity.Id).Succeeded, Is.True);
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(created.Entity.Position, Is.EqualTo(afterOneTick));
            Assert.That(movement.Resume(created.Entity.Id).Succeeded, Is.True);
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(created.Entity.Position, Is.EqualTo(new GeoCoordinate(0.0, 1.0, 100.0)));
            Assert.That(movement.Cancel(created.Entity.Id).Status, Is.EqualTo(MovementCommandStatus.InvalidState));
            world.Dispose();
        }

        [Test]
        public void ScenarioSchedulerOrdersSpawnActionsCompletionAndSameWorldReset()
        {
            GeoSimConfig config = new GeoSimDefaultConfig().CreateDefaults();
            config.Simulation.StartPaused = true;
            SimulationWorld world = CreateWorld(config);
            ScenarioDefinition definition = CreateScheduledScenario();
            ScenarioValidationResult validation = new ScenarioValidator(new GeodesicCalculator())
                .Validate(definition, config, null);
            Assert.That(validation.IsValid, Is.True, FormatIssues(validation));

            var factory = new EntityFactory(world, config);
            var movement = new MovementController(world, validation.Plan, config.Movement, new GeodesicCalculator());
            var spawner = new ScenarioSpawner(world, validation.Plan, factory, movement);
            Assert.That(spawner.SpawnInitial(), Is.True);
            var run = new ScenarioRunController(world, validation.Plan, spawner, movement);
            var scheduler = new ScenarioEventScheduler(validation.Plan, spawner, movement, run);
            Assert.That(run.Start(), Is.True);
            world.Loop.RegisterSystem(scheduler);
            world.Loop.RegisterSystem(movement);
            world.Loop.RegisterSystem(run);
            world.Start();

            Assert.That(world.StepOnce(), Is.True);
            SimEntity firstRunEntity;
            Assert.That(spawner.TryGetEntity("threat-later", out firstRunEntity), Is.True);
            EntityId firstRunId = firstRunEntity.Id;
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(movement.TryGetState(firstRunId, out MovementState paused), Is.True);
            Assert.That(paused, Is.EqualTo(MovementState.Paused));
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(firstRunEntity.Position, Is.EqualTo(new GeoCoordinate(0.0, 1.0, 100.0)));
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(run.State, Is.EqualTo(ScenarioRunState.Completed));

            Assert.That(run.Reset(), Is.True);
            Assert.That(run.Start(), Is.True);
            Assert.That(world.StepOnce(), Is.True);
            SimEntity resetEntity;
            Assert.That(spawner.TryGetEntity("threat-later", out resetEntity), Is.True);
            Assert.That(resetEntity.Id, Is.Not.EqualTo(firstRunId));
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(movement.TryGetState(resetEntity.Id, out MovementState resetPaused), Is.True);
            Assert.That(resetPaused, Is.EqualTo(MovementState.Paused));
            world.Dispose();
        }

        [Test]
        public void FreshWorldScenarioReplaysProduceSameIdentifiersAndTruthPosition()
        {
            ScenarioRunCapture first = RunScheduledScenario();
            ScenarioRunCapture second = RunScheduledScenario();

            Assert.That(first.State, Is.EqualTo(ScenarioRunState.Completed));
            Assert.That(second.State, Is.EqualTo(first.State));
            Assert.That(second.EntityId, Is.EqualTo(first.EntityId));
            Assert.That(second.Position, Is.EqualTo(first.Position));
            Assert.That(second.TriggeredEventIds, Is.EqualTo(first.TriggeredEventIds));
        }

        private static ScenarioDefinition CreateScenario(bool requiresTerrain)
        {
            var profile = new MovementProfileDefinition(
                "path.demo",
                "WaypointPath",
                new[] { new WaypointDefinition(new GeoCoordinate(0.0, 1.0, 100.0), 2, 0) });
            return new ScenarioDefinition(
                1,
                "scenario.demo",
                "Demo",
                new GeoCoordinate(0.0, 0.0, 0.0),
                requiresTerrain,
                new[]
                {
                    new ScenarioEntityDefinition("threat.demo", "BallisticThreatEntity", "Demo threat", "entity.threat.demo")
                },
                new[] { profile },
                new[]
                {
                    new ScenarioEntityInstance("threat-a", "threat.demo", new GeoCoordinate(0.0, 0.0, 0.0), false, 0, "path.demo")
                },
                Array.Empty<ScenarioEventDefinition>(),
                new ScenarioEndCondition(ScenarioEndConditionKind.AtTick, 100));
        }

        private static ScenarioDefinition CreateScheduledScenario()
        {
            return new ScenarioDefinition(
                1,
                "scenario.scheduled",
                "Scheduled scenario",
                new GeoCoordinate(0.0, 0.0, 0.0),
                false,
                new[]
                {
                    new ScenarioEntityDefinition("threat.scheduled", "BallisticThreatEntity", "Scheduled threat", "entity.threat.scheduled")
                },
                new[]
                {
                    new MovementProfileDefinition(
                        "path.scheduled",
                        "WaypointPath",
                        new[] { new WaypointDefinition(new GeoCoordinate(0.0, 1.0, 100.0), 2, 0) })
                },
                new[]
                {
                    new ScenarioEntityInstance("threat-later", "threat.scheduled", new GeoCoordinate(0.0, 0.0, 0.0), false, 1, "path.scheduled")
                },
                new[]
                {
                    new ScenarioEventDefinition("event.pause", 2, 0, ScenarioEventKind.PauseMovement, "threat-later"),
                    new ScenarioEventDefinition("event.resume", 3, 0, ScenarioEventKind.ResumeMovement, "threat-later"),
                    new ScenarioEventDefinition("event.end", 4, 0, ScenarioEventKind.EndScenario)
                },
                new ScenarioEndCondition(ScenarioEndConditionKind.ExplicitEvent));
        }

        private static ScenarioRunCapture RunScheduledScenario()
        {
            GeoSimConfig config = new GeoSimDefaultConfig().CreateDefaults();
            config.Simulation.StartPaused = true;
            SimulationWorld world = CreateWorld(config);
            ScenarioDefinition definition = CreateScheduledScenario();
            ScenarioValidationResult validation = new ScenarioValidator(new GeodesicCalculator())
                .Validate(definition, config, null);
            var factory = new EntityFactory(world, config);
            var movement = new MovementController(world, validation.Plan, config.Movement, new GeodesicCalculator());
            var spawner = new ScenarioSpawner(world, validation.Plan, factory, movement);
            spawner.SpawnInitial();
            var run = new ScenarioRunController(world, validation.Plan, spawner, movement);
            var scheduler = new ScenarioEventScheduler(validation.Plan, spawner, movement, run);
            var triggeredEventIds = new List<SimulationEventId>();
            SubscriptionToken subscription = world.EventBus.Subscribe<ScenarioEventTriggeredEvent>(
                simulationEvent => triggeredEventIds.Add(simulationEvent.EventId));
            run.Start();
            world.Loop.RegisterSystem(scheduler);
            world.Loop.RegisterSystem(movement);
            world.Loop.RegisterSystem(run);
            world.Start();
            for (int index = 0; index < 4; index++)
            {
                world.StepOnce();
            }

            SimEntity entity;
            spawner.TryGetEntity("threat-later", out entity);
            subscription.Dispose();
            var capture = new ScenarioRunCapture(
                entity.Id,
                entity.Position,
                run.State,
                triggeredEventIds.ToArray());
            world.Dispose();
            return capture;
        }

        private static SimulationWorld CreateWorld(GeoSimConfig config, ISimulationLogSink logSink = null)
        {
            var defaults = new GeoSimDefaultConfig();
            return new SimulationWorldFactory(logSink ?? new NullLogSink(), new ConfigValidator(defaults)).Create(config);
        }

        private static string FormatIssues(ScenarioValidationResult result)
        {
            var messages = new List<string>();
            foreach (ScenarioValidationIssue issue in result.Issues)
            {
                messages.Add(issue.Path + " [" + issue.Code + "]: " + issue.Message);
            }

            return string.Join(System.Environment.NewLine, messages);
        }

        private sealed class NullLogSink : ISimulationLogSink
        {
            public void Write(SimulationLogRecord record) { }
        }

        private sealed class MemoryLogSink : ISimulationLogSink
        {
            public List<SimulationLogRecord> Records { get; } = new List<SimulationLogRecord>();

            public void Write(SimulationLogRecord record)
            {
                Records.Add(record);
            }
        }

        private sealed class MemoryScenarioStorage : IScenarioStorage
        {
            private readonly string _contents;

            public MemoryScenarioStorage(string contents)
            {
                _contents = contents;
            }

            public string ReadAllText(string scenarioId)
            {
                if (_contents == null)
                {
                    throw new FileNotFoundException();
                }

                return _contents;
            }
        }

        private sealed class ScenarioRunCapture
        {
            public ScenarioRunCapture(
                EntityId entityId,
                GeoCoordinate position,
                ScenarioRunState state,
                SimulationEventId[] triggeredEventIds)
            {
                EntityId = entityId;
                Position = position;
                State = state;
                TriggeredEventIds = triggeredEventIds;
            }

            public EntityId EntityId { get; }
            public GeoCoordinate Position { get; }
            public ScenarioRunState State { get; }
            public SimulationEventId[] TriggeredEventIds { get; }
        }
    }
}

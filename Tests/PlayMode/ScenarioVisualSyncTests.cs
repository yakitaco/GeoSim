using System.Collections;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Domain.Scenario;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Rendering;
using GeoSim.UnityAdapters.Scenario;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GeoSim.Tests.PlayMode
{
    public sealed class ScenarioVisualSyncTests
    {
        private SimulationWorld _world;
        private EntityVisualAdapter _visualAdapter;
        private GameObject _root;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_visualAdapter != null)
            {
                _visualAdapter.Dispose();
                _visualAdapter = null;
            }

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }

            if (_root != null)
            {
                Object.Destroy(_root);
                _root = null;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator StageDSynchronizesViewsFromTruthWithoutWritingBackTransforms()
        {
            GeoSimConfig config = new GeoSimDefaultConfig().CreateDefaults();
            config.Simulation.StartPaused = true;
            _world = CreateWorld(config);
            var geodesic = new GeodesicCalculator();
            var definition = new ScenarioDefinition(
                1,
                "scenario.visual",
                "Visual sync",
                new GeoCoordinate(0.0, 0.0, 0.0),
                false,
                new[]
                {
                    new ScenarioEntityDefinition("threat.visual", "BallisticThreatEntity", "Visual threat", "entity.threat.visual")
                },
                new[]
                {
                    new MovementProfileDefinition(
                        "path.visual",
                        "WaypointPath",
                        new[] { new WaypointDefinition(new GeoCoordinate(0.0, 1.0, 100.0), 2, 0) })
                },
                new[]
                {
                    new ScenarioEntityInstance("threat-a", "threat.visual", new GeoCoordinate(0.0, 0.0, 0.0), false, 0, "path.visual")
                },
                new ScenarioEventDefinition[0],
                new ScenarioEndCondition(ScenarioEndConditionKind.AtTick, 100));
            ScenarioValidationResult validation = new ScenarioValidator(geodesic).Validate(definition, config, null);
            Assert.That(validation.IsValid, Is.True);

            var factory = new EntityFactory(_world, config);
            var movement = new MovementController(_world, validation.Plan, config.Movement, geodesic);
            var spawner = new ScenarioSpawner(_world, validation.Plan, factory, movement);
            Assert.That(spawner.SpawnInitial(), Is.True);
            var run = new ScenarioRunController(_world, validation.Plan, spawner, movement);
            var scheduler = new ScenarioEventScheduler(validation.Plan, spawner, movement, run);
            _root = new GameObject("GeoSim Scenario Visual Root");
            var logger = new SimulationLogger(_world.Clock, new TestLogSink(), SimulationLogLevel.Trace);
            _visualAdapter = new EntityVisualAdapter(
                new RenderCoordinateAdapter(new GeoReference(definition.GeographicReferenceOrigin), config.Rendering.MetersPerUnityUnit),
                _root.transform,
                logger,
                config.Terrain.ContactLayerName,
                config.Terrain.VisualOnlyLayerName);
            var visualSync = new ScenarioVisualSyncSystem(spawner, _visualAdapter);
            visualSync.SynchronizeCurrentEntities();
            Assert.That(run.Start(), Is.True);
            _world.Loop.RegisterSystem(scheduler);
            _world.Loop.RegisterSystem(movement);
            _world.Loop.RegisterSystem(visualSync);
            _world.Loop.RegisterSystem(run);
            _world.Start();

            SimEntity entity;
            Assert.That(spawner.TryGetEntity("threat-a", out entity), Is.True);
            GameObject view;
            Assert.That(_visualAdapter.TryGetRoot(entity.Id, out view), Is.True);
            Assert.That(_world.StepOnce(), Is.True);

            GeoCoordinate truthAfterTick = entity.Position;
            Assert.That(truthAfterTick, Is.Not.EqualTo(definition.EntityInstances[0].InitialPosition));
            Assert.That(view.transform.position.x, Is.GreaterThan(0.0f));
            Vector3 projected;
            Assert.That(new RenderCoordinateAdapter(new GeoReference(definition.GeographicReferenceOrigin), config.Rendering.MetersPerUnityUnit)
                .TryToUnityPosition(truthAfterTick, out projected), Is.True);
            Assert.That(view.transform.position, Is.EqualTo(projected));

            view.transform.position = Vector3.zero;
            Assert.That(entity.Position, Is.EqualTo(truthAfterTick));
            Assert.That(_world.StepOnce(), Is.True);
            Assert.That(entity.Position, Is.EqualTo(new GeoCoordinate(0.0, 1.0, 100.0)));
            Assert.That(view.transform.position, Is.Not.EqualTo(Vector3.zero));

            yield return null;
        }

        private static SimulationWorld CreateWorld(GeoSimConfig config)
        {
            var defaults = new GeoSimDefaultConfig();
            return new SimulationWorldFactory(new TestLogSink(), new ConfigValidator(defaults)).Create(config);
        }

        private sealed class TestLogSink : ISimulationLogSink
        {
            public void Write(SimulationLogRecord record) { }
        }
    }
}

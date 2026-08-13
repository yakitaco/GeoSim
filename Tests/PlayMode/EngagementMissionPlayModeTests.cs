using System.Collections;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Domain.Scenario;
using GeoSim.Environment.Command;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Engagement;
using GeoSim.UnityAdapters.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using EntityId = GeoSim.Core.EntityId;

namespace GeoSim.Tests.PlayMode
{
    public sealed class EngagementMissionPlayModeTests
    {
        private SimulationWorld _world;
        private EntityVisualAdapter _visualAdapter;
        private InterceptorMissionController _missions;
        private GameObject _root;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_missions != null)
            {
                _missions.Dispose();
                _missions = null;
            }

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
        public IEnumerator MissionUsesRegisteredStageCProfileAndCleanupRemovesItsEntity()
        {
            GeoSimConfig config = new GeoSimDefaultConfig().CreateDefaults();
            config.Simulation.StartPaused = true;
            _world = CreateWorld(config);
            var start = new GeoCoordinate(0.0, 0.0, 0.0);
            var destination = new GeoCoordinate(0.0, 0.001, 100.0);
            var definition = new ScenarioDefinition(
                1,
                "scenario.mission",
                "Mission presentation",
                start,
                false,
                new[]
                {
                    new ScenarioEntityDefinition(
                        "interceptor.default",
                        "InterceptorEntity",
                        "Interceptor",
                        "interceptor.cyan")
                },
                new[]
                {
                    new MovementProfileDefinition(
                        "profile.presentation",
                        "WaypointPath",
                        new[]
                        {
                            new WaypointDefinition(start, 1, 0),
                            new WaypointDefinition(destination, 4, 0)
                        })
                },
                new[]
                {
                    new ScenarioEntityInstance(
                        "mission-interceptor",
                        "interceptor.default",
                        start,
                        false,
                        0,
                        "profile.presentation")
                },
                new ScenarioEventDefinition[0],
                new ScenarioEndCondition(ScenarioEndConditionKind.AtTick, 100));
            var geodesic = new GeodesicCalculator();
            ScenarioValidationResult validation = new ScenarioValidator(geodesic).Validate(definition, config, null);
            Assert.That(validation.IsValid, Is.True);

            var factory = new EntityFactory(_world, config);
            _root = new GameObject("GeoSim Mission Visual Root");
            var logger = new SimulationLogger(_world.Clock, new TestLogSink(), SimulationLogLevel.Trace);
            _visualAdapter = new EntityVisualAdapter(
                new RenderCoordinateAdapter(new GeoReference(start), config.Rendering.MetersPerUnityUnit),
                _root.transform,
                logger,
                config.Terrain.ContactLayerName,
                config.Terrain.VisualOnlyLayerName);
            _missions = new InterceptorMissionController(
                _world,
                validation.Plan,
                factory,
                config.Movement,
                "interceptor.default",
                20,
                _visualAdapter,
                geodesic);
            _world.Loop.RegisterSystem(_missions.MovementSystem);
            _world.Loop.RegisterSystem(_missions);
            _world.Start();

            var orderId = new EngagementOrderId(1);
            InterceptorMissionStartResult started = _missions.TryStart(
                orderId,
                new LauncherFacilityPose(new EntityId(99), start, true),
                new MovementProfileId("profile.presentation"),
                _world.Clock.TickIndex);
            Assert.That(started.Succeeded, Is.True);
            Assert.That(_missions.MovementSystem.Stage, Is.EqualTo(GeoSim.Core.SimulationStage.GameMovement));

            IEntityIdentity interceptorIdentity;
            Assert.That(_world.EntityRegistry.TryGet(started.InterceptorId, out interceptorIdentity), Is.True);
            var interceptor = (SimEntity)interceptorIdentity;
            Assert.That(_world.StepOnce(), Is.True);
            Assert.That(interceptor.Position, Is.EqualTo(start));
            Assert.That(_world.StepOnce(), Is.True);
            Assert.That(interceptor.Position, Is.Not.EqualTo(start));

            _missions.Cleanup(orderId);
            Assert.That(_world.EntityRegistry.TryGet(started.InterceptorId, out _), Is.False);
            Assert.That(_visualAdapter.TryGetRoot(started.InterceptorId, out _), Is.False);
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

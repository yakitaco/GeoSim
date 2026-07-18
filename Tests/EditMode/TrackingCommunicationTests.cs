using System;
using System.Collections.Generic;
using System.Linq;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Domain.Sensors;
using GeoSim.Environment.Communication;
using GeoSim.Environment.Tracking;
using GeoSim.Geography;
using NUnit.Framework;

namespace GeoSim.Tests.EditMode
{
    public sealed class TrackingCommunicationTests
    {
        [Test]
        public void TrackManagerAssociatesDistinctObservationsAndIgnoresDuplicateAndStaleInputs()
        {
            GeoSimConfig config = CreateConfig();
            var world = CreateWorld(config);
            var capacity = new TrackCapacityBudget(
                config.Tracking.GlobalTrackCapacity,
                config.Tracking.TotalObservationBufferCapacity);
            var manager = new TrackManager(
                new EntityId(2UL),
                config.Tracking,
                new TrackIdGenerator(),
                capacity,
                world.EventBus,
                world.EventIdGenerator,
                world.Logger,
                new GeodesicCalculator(),
                0);
            world.Loop.RegisterSystem(manager);
            ObservationEnvelope first = CreateEnvelope("sensor.one", 0, 0.0, 0.0);
            Assert.That(manager.Enqueue(first).Status, Is.EqualTo(TrackOperationStatus.Accepted));
            world.Start();
            Assert.That(world.StepOnce(), Is.True);

            TrackSnapshot initial = manager.GetSnapshot().Single();
            Assert.That(initial.Status, Is.EqualTo(TrackStatus.Tentative));
            Assert.That(initial.ObservationReferences, Has.Count.EqualTo(1));
            Assert.That(initial.OwnerFacilityId, Is.EqualTo(new EntityId(2UL)));

            manager.Enqueue(first);
            Assert.That(world.StepOnce(), Is.True);
            TrackSnapshot duplicateResult = manager.GetSnapshot().Single();
            Assert.That(duplicateResult.Version, Is.EqualTo(initial.Version));

            manager.Enqueue(CreateEnvelope("sensor.two", 1, 0.1, 0.00001));
            Assert.That(world.StepOnce(), Is.True);
            TrackSnapshot associated = manager.GetSnapshot().Single();
            Assert.That(associated.TrackId, Is.EqualTo(initial.TrackId));
            Assert.That(associated.Status, Is.EqualTo(TrackStatus.Active));
            Assert.That(associated.ObservationReferences, Has.Count.EqualTo(2));
            Assert.That(associated.SourceSensorIds.Select(id => id.Value), Is.EquivalentTo(new[] { "sensor.one", "sensor.two" }));

            manager.Enqueue(CreateEnvelope("sensor.three", 2, 0.05, 0.00002));
            Assert.That(world.StepOnce(), Is.True);
            TrackSnapshot staleResult = manager.GetSnapshot().Single();
            Assert.That(staleResult.Version, Is.EqualTo(associated.Version));

            manager.Dispose();
            capacity.Dispose();
            world.Dispose();
        }

        [Test]
        public void TrackLifecycleExpiresArchivesAndAllocatesANewIdentity()
        {
            GeoSimConfig config = CreateConfig();
            config.Tracking.CoastAfterTicks = 2;
            config.Tracking.LostAfterTicks = 3;
            config.Tracking.ReacquireWindowTicks = 4;
            config.Tracking.ArchiveAfterTicks = 5;
            config.Tracking.ClosedRetentionTicks = 2;
            config = new ConfigValidator(new GeoSimDefaultConfig()).ValidateAndNormalize(config).NormalizedConfig;
            var world = CreateWorld(config);
            var capacity = new TrackCapacityBudget(
                config.Tracking.GlobalTrackCapacity,
                config.Tracking.TotalObservationBufferCapacity);
            var manager = new TrackManager(
                new EntityId(2UL),
                config.Tracking,
                new TrackIdGenerator(),
                capacity,
                world.EventBus,
                world.EventIdGenerator,
                world.Logger,
                new GeodesicCalculator(),
                0);
            world.Loop.RegisterSystem(manager);
            manager.Enqueue(CreateEnvelope("sensor.one", 0, 0.0, 0.0));
            world.Start();
            world.StepOnce();
            TrackId firstId = manager.GetSnapshot().Single().TrackId;

            manager.Enqueue(CreateEnvelope("sensor.one", 1, 0.1, 0.0));
            world.StepOnce();
            Assert.That(manager.GetSnapshot().Single().Status, Is.EqualTo(TrackStatus.Active));
            world.StepOnce();
            Assert.That(manager.GetSnapshot().Single().Status, Is.EqualTo(TrackStatus.Coasting));
            world.StepOnce();
            Assert.That(manager.GetSnapshot().Single().Status, Is.EqualTo(TrackStatus.Lost));
            world.StepOnce();
            world.StepOnce();
            Assert.That(manager.GetSnapshot().Single().Status, Is.EqualTo(TrackStatus.Closed));
            world.StepOnce();
            world.StepOnce();
            Assert.That(manager.GetSnapshot(), Is.Empty);

            manager.Enqueue(CreateEnvelope("sensor.one", 8, 0.8, 0.0));
            world.StepOnce();
            Assert.That(manager.GetSnapshot(), Has.Count.EqualTo(1));
            Assert.That(manager.GetSnapshot().Single().TrackId, Is.Not.EqualTo(firstId));

            manager.Dispose();
            capacity.Dispose();
            world.Dispose();
        }

        [Test]
        public void TrackingRuntimeDeliversEstimateOnlyReportsAfterConfiguredDelay()
        {
            GeoSimConfig config = CreateConfig();
            config.Communication.DefaultDelayTicks = 1;
            config.Communication.MaximumDelayTicks = 1;
            var world = CreateWorld(config);
            var runtime = CreateRuntime(world, config);
            runtime.TrackManagers[0].Enqueue(CreateEnvelope("sensor.one", 0, 0.0, 0.01));
            world.RegisterService(runtime);
            world.Start();

            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.FusionService.GetSnapshot(), Is.Empty);
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.FusionService.GetSnapshot(), Is.Empty);
            Assert.That(world.StepOnce(), Is.True);

            IReadOnlyList<CommandTrackView> feed = runtime.FusionService.GetSnapshot();
            Assert.That(feed, Has.Count.EqualTo(1));
            Assert.That(feed[0].EstimatedCoordinate.LongitudeDegrees, Is.EqualTo(0.01).Within(1e-12));
            Assert.That(feed[0].SourceFacilityIds, Does.Contain(new EntityId(2UL)));
            Assert.That(feed[0].IsStale, Is.False);
            Assert.That(typeof(TrackSnapshot).GetProperties().Any(property =>
                typeof(SimEntity).IsAssignableFrom(property.PropertyType)), Is.False);
            Assert.That(typeof(CommunicationMessage).GetProperties().Any(property =>
                typeof(SimEntity).IsAssignableFrom(property.PropertyType)), Is.False);

            world.Dispose();
        }

        [Test]
        public void ObservationEventRoutesThroughConfiguredSensorBinding()
        {
            GeoSimConfig config = CreateConfig();
            var world = CreateWorld(config);
            var runtime = CreateRuntime(world, config);
            world.RegisterService(runtime);
            world.EventBus.Publish(new ObservationProducedEvent(
                world.EventIdGenerator.NextId(),
                0,
                0.0,
                CreateObservation("sensor.one", 0, 0.0, 0.015)));
            world.Start();

            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.TrackManagers[0].TrackCount, Is.EqualTo(1));
            TrackSnapshot snapshot = runtime.TrackManagers[0].GetSnapshot().Single();
            Assert.That(snapshot.OwnerFacilityId, Is.EqualTo(new EntityId(2UL)));
            Assert.That(snapshot.EstimatedCoordinate.LongitudeDegrees, Is.EqualTo(0.015).Within(1e-12));

            world.Dispose();
        }

        [Test]
        public void CommunicationLossIsDeterministicAndDoesNotCreateCentralEstimate()
        {
            GeoSimConfig config = CreateConfig();
            config.Communication.LossProbability = 1.0;
            var world = CreateWorld(config);
            var runtime = CreateRuntime(world, config);
            runtime.TrackManagers[0].Enqueue(CreateEnvelope("sensor.one", 0, 0.0, 0.02));
            world.RegisterService(runtime);
            world.Start();

            for (int tick = 0; tick < 4; tick++)
            {
                Assert.That(world.StepOnce(), Is.True);
            }

            Assert.That(runtime.TrackManagers[0].TrackCount, Is.EqualTo(1));
            Assert.That(runtime.FusionService.GetSnapshot(), Is.Empty);
            world.Dispose();
        }

        [Test]
        public void CommunicationDuplicatesReuseMessageIdentityAndFuseOnce()
        {
            GeoSimConfig config = CreateConfig();
            config.Communication.DuplicateProbability = 1.0;
            var world = CreateWorld(config);
            var runtime = CreateRuntime(world, config);
            runtime.TrackManagers[0].Enqueue(CreateEnvelope("sensor.one", 0, 0.0, 0.03));
            world.RegisterService(runtime);
            world.Start();

            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.Network.PendingCount, Is.EqualTo(2));
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.FusionService.GetSnapshot(), Has.Count.EqualTo(1));

            world.Dispose();
        }

        [Test]
        public void DisconnectedLinkQueuesReportsUntilTheLinkReconnects()
        {
            GeoSimConfig config = CreateConfig();
            var world = CreateWorld(config);
            var runtime = CreateRuntime(world, config);
            runtime.TrackManagers[0].Enqueue(CreateEnvelope("sensor.one", 0, 0.0, 0.04));
            Assert.That(runtime.Network.SetLinkState(
                new EntityId(2UL),
                new EntityId(1UL),
                CommunicationLinkState.Disconnected), Is.True);
            world.RegisterService(runtime);
            world.Start();

            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.Network.GetLinkState(new EntityId(2UL), new EntityId(1UL)),
                Is.EqualTo(CommunicationLinkState.Disconnected));
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.FusionService.GetSnapshot(), Is.Empty);

            Assert.That(runtime.Network.SetLinkState(
                new EntityId(2UL),
                new EntityId(1UL),
                CommunicationLinkState.Connected), Is.True);
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.FusionService.GetSnapshot(), Is.Empty);
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(runtime.FusionService.GetSnapshot(), Has.Count.EqualTo(1));

            world.Dispose();
        }

        [Test]
        public void DifferentFacilityReportsMergeWithoutTruthIdentity()
        {
            GeoSimConfig config = CreateConfig();
            var world = CreateWorld(config);
            var runtime = new TrackingCommunicationRuntime(
                world,
                config,
                new EntityId(1UL),
                new[] { new EntityId(1UL), new EntityId(2UL), new EntityId(3UL) },
                new[]
                {
                    new CommunicationLinkBinding(new EntityId(2UL), new EntityId(1UL), CommunicationConnectionState.Connected),
                    new CommunicationLinkBinding(new EntityId(3UL), new EntityId(1UL), CommunicationConnectionState.Connected)
                },
                new[]
                {
                    new SensorTrackingBinding(new SensorId("sensor.one"), new EntityId(2UL), 0.0, 0.0, 0.0),
                    new SensorTrackingBinding(new SensorId("sensor.two"), new EntityId(3UL), 0.0, 0.0, 0.0)
                },
                new GeodesicCalculator());
            runtime.TrackManagers[0].Enqueue(CreateEnvelope("sensor.one", 0, 0.0, 0.05));
            runtime.TrackManagers[1].Enqueue(CreateEnvelope("sensor.two", 0, 0.0, 0.05001));
            world.RegisterService(runtime);
            world.Start();
            world.StepOnce();
            world.StepOnce();

            IReadOnlyList<CommandTrackView> feed = runtime.FusionService.GetSnapshot();
            Assert.That(feed, Has.Count.EqualTo(1));
            Assert.That(feed[0].SourceFacilityIds, Does.Contain(new EntityId(2UL)));
            Assert.That(feed[0].SourceFacilityIds, Does.Contain(new EntityId(3UL)));
            Assert.That(feed[0].SourceSensorIds.Select(id => id.Value),
                Is.EquivalentTo(new[] { "sensor.one", "sensor.two" }));

            world.Dispose();
        }

        [Test]
        public void CommunicationRandomStreamDoesNotAdvanceSensorStream()
        {
            GeoSimConfig config = CreateConfig();
            config.Communication.DelayMode = CommunicationDelayMode.UniformTicks;
            config.Communication.MinimumDelayTicks = 0;
            config.Communication.DefaultDelayTicks = 1;
            config.Communication.MaximumDelayTicks = 3;
            config = new ConfigValidator(new GeoSimDefaultConfig()).ValidateAndNormalize(config).NormalizedConfig;
            uint expectedSensorDraw = new SeededRandom(config.General.MasterSeed)
                .GetStream("sensor.observation-error.sensor.one")
                .NextUInt32();
            var world = CreateWorld(config);
            var runtime = CreateRuntime(world, config);
            runtime.TrackManagers[0].Enqueue(CreateEnvelope("sensor.one", 0, 0.0, 0.06));
            world.RegisterService(runtime);
            world.Start();
            for (int tick = 0; tick < 8; tick++)
            {
                world.StepOnce();
            }

            uint actualSensorDraw = world.Random
                .GetStream("sensor.observation-error.sensor.one")
                .NextUInt32();
            Assert.That(actualSensorDraw, Is.EqualTo(expectedSensorDraw));
            Assert.That(runtime.FusionService.GetSnapshot(), Has.Count.EqualTo(1));

            world.Dispose();
        }

        [Test]
        public void ObservationEnvelopeRejectsNonFiniteBoundsAndInvalidProvenance()
        {
            var observation = CreateObservation("sensor.one", 0, 0.0, 0.0);

            Assert.Throws<ArgumentOutOfRangeException>(() => new ObservationEnvelope(
                observation,
                new EntityId(2UL),
                double.NaN,
                0.0,
                0.0,
                0,
                0,
                0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ObservationEnvelope(
                observation,
                new EntityId(2UL),
                0.0,
                0.0,
                0.0,
                1,
                0,
                0.0));
        }

        private static GeoSimConfig CreateConfig()
        {
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            config.Simulation.StartPaused = true;
            config.Communication.DelayMode = CommunicationDelayMode.Fixed;
            config.Communication.DefaultDelayTicks = 0;
            config.Communication.MinimumDelayTicks = 0;
            config.Communication.MaximumDelayTicks = 0;
            config.Communication.LossProbability = 0.0;
            config.Communication.DuplicateProbability = 0.0;
            config.Communication.TrackReportPeriodTicks = 1;
            config.Communication.MessageTtlTicks = 20;
            config.Communication.MaxQueuedTicks = 10;
            config.Communication.DeduplicationWindowTicks = 20;
            return new ConfigValidator(defaults).ValidateAndNormalize(config).NormalizedConfig;
        }

        private static SimulationWorld CreateWorld(GeoSimConfig config)
        {
            var defaults = new GeoSimDefaultConfig();
            return new SimulationWorldFactory(
                new MemoryLogSink(),
                new ConfigValidator(defaults)).Create(config);
        }

        private static TrackingCommunicationRuntime CreateRuntime(SimulationWorld world, GeoSimConfig config)
        {
            var link = new CommunicationLinkBinding(
                new EntityId(2UL),
                new EntityId(1UL),
                CommunicationConnectionState.Connected);
            var binding = new SensorTrackingBinding(
                new SensorId("sensor.one"),
                new EntityId(2UL),
                0.0,
                0.0,
                0.0);
            return new TrackingCommunicationRuntime(
                world,
                config,
                new EntityId(1UL),
                new[] { new EntityId(1UL), new EntityId(2UL) },
                new[] { link },
                new[] { binding },
                new GeodesicCalculator());
        }

        private static ObservationEnvelope CreateEnvelope(
            string sensorId,
            long tickIndex,
            double timeSeconds,
            double longitudeDegrees)
        {
            return new ObservationEnvelope(
                CreateObservation(sensorId, tickIndex, timeSeconds, longitudeDegrees),
                new EntityId(2UL),
                0.0,
                0.0,
                0.0,
                tickIndex,
                tickIndex,
                timeSeconds);
        }

        private static RadarObservation CreateObservation(
            string sensorId,
            long tickIndex,
            double timeSeconds,
            double longitudeDegrees)
        {
            var id = new SensorId(sensorId);
            return new RadarObservation(
                new ObservationId(id, tickIndex, 0),
                timeSeconds,
                timeSeconds,
                new GeoCoordinate(0.0, longitudeDegrees, 100.0),
                1000.0,
                90.0,
                0.0,
                ObservationQuality.Nominal,
                0.8,
                ObservationContactCategory.FictionalThreat);
        }

        private sealed class MemoryLogSink : ISimulationLogSink
        {
            public void Write(SimulationLogRecord record)
            {
            }
        }
    }
}

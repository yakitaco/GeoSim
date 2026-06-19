using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;
using NUnit.Framework;

namespace GeoSim.Tests.EditMode
{
    /// <summary>
    /// Verifies value, configuration, determinism, and tick contracts.
    /// </summary>
    public sealed class RuntimeContractTests
    {
        [Test]
        public void GeoCoordinateNormalizesLongitudeAndRejectsInvalidInputs()
        {
            var coordinate = new GeoCoordinate(90.0, 180.0, -250.0);

            Assert.That(coordinate.LongitudeDegrees, Is.EqualTo(-180.0));
            Assert.That(coordinate.LatitudeDegrees, Is.EqualTo(90.0));
            Assert.That(coordinate.EllipsoidalHeightMeters, Is.EqualTo(-250.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(90.0001, 0.0, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(0.0, double.NaN, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(0.0, 0.0, double.PositiveInfinity));
        }

        [Test]
        public void GeoCoordinateUsesValueEquality()
        {
            var first = new GeoCoordinate(12.0, 181.0, 5.0);
            var second = new GeoCoordinate(12.0, -179.0, 5.0);

            Assert.That(first, Is.EqualTo(second));
            Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
        }

        [Test]
        public void GeoReferenceMapsOriginAndCardinalDirectionsToEnu()
        {
            var origin = new GeoCoordinate(0.0, 0.0, 0.0);
            var reference = new GeoReference(origin);
            EnuCoordinate atOrigin = reference.ToEnu(origin);
            EnuCoordinate east = reference.ToEnu(new GeoCoordinate(0.0, 0.001, 0.0));
            EnuCoordinate north = reference.ToEnu(new GeoCoordinate(0.001, 0.0, 0.0));

            Assert.That(atOrigin.EastMeters, Is.EqualTo(0.0));
            Assert.That(atOrigin.NorthMeters, Is.EqualTo(0.0));
            Assert.That(atOrigin.UpMeters, Is.EqualTo(0.0));
            Assert.That(east.EastMeters, Is.GreaterThan(100.0));
            Assert.That(Math.Abs(east.NorthMeters), Is.LessThan(1e-8));
            Assert.That(north.NorthMeters, Is.GreaterThan(100.0));
            Assert.That(Math.Abs(north.EastMeters), Is.LessThan(1e-8));

            EnuCoordinate acrossDateLine = reference.ToEnu(new GeoCoordinate(0.0, -179.999, 0.0));
            EnuCoordinate nearPole = new GeoReference(new GeoCoordinate(89.999, 179.0, 0.0))
                .ToEnu(new GeoCoordinate(89.998, -179.0, 0.0));
            Assert.That(IsFinite(acrossDateLine.EastMeters), Is.True);
            Assert.That(IsFinite(nearPole.NorthMeters), Is.True);
        }

        [Test]
        public void GeodesicInverseMatchesWgs84EquatorAndDateLineReferences()
        {
            var calculator = new GeodesicCalculator();
            GeodesicInverseResult equator = calculator.CalculateInverse(
                new GeoCoordinate(0.0, 0.0, 0.0),
                new GeoCoordinate(0.0, 1.0, 900.0));
            GeodesicInverseResult dateLine = calculator.CalculateInverse(
                new GeoCoordinate(0.0, 179.0, 0.0),
                new GeoCoordinate(0.0, -179.0, 0.0));

            Assert.That(equator.DistanceMeters, Is.EqualTo(111319.49079327357).Within(0.001));
            Assert.That(equator.InitialAzimuthDegrees, Is.EqualTo(90.0).Within(1e-12));
            Assert.That(equator.TerminalAzimuthDegrees, Is.EqualTo(90.0).Within(1e-12));
            Assert.That(dateLine.DistanceMeters, Is.EqualTo(222638.98158654713).Within(0.001));
            Assert.That(dateLine.InitialAzimuthDegrees, Is.EqualTo(90.0).Within(1e-12));
            Assert.That(dateLine.HasDefinedAzimuth, Is.True);
        }

        [Test]
        public void GeodesicDirectInverseRoundTripPreservesDistanceAndHeight()
        {
            var calculator = new GeodesicCalculator();
            var start = new GeoCoordinate(35.0, 179.75, 120.0);
            GeoCoordinate destination = calculator.CalculateDestination(
                start,
                73.2,
                1500000.0,
                450.0,
                out double terminalAzimuth);
            GeodesicInverseResult inverse = calculator.CalculateInverse(start, destination);

            Assert.That(destination.EllipsoidalHeightMeters, Is.EqualTo(450.0));
            Assert.That(destination.LongitudeDegrees, Is.InRange(-180.0, 180.0));
            Assert.That(terminalAzimuth, Is.InRange(0.0, 360.0));
            Assert.That(inverse.DistanceMeters, Is.EqualTo(1500000.0).Within(0.001));
            Assert.That(inverse.InitialAzimuthDegrees, Is.EqualTo(73.2).Within(1e-9));
        }

        [Test]
        public void GeodesicHandlesCoincidentPolarAndNearAntipodalInputs()
        {
            var calculator = new GeodesicCalculator();
            GeodesicInverseResult coincident = calculator.CalculateInverse(
                new GeoCoordinate(10.0, 20.0, 10.0),
                new GeoCoordinate(10.0, 20.0, 900.0));
            GeodesicInverseResult samePole = calculator.CalculateInverse(
                new GeoCoordinate(90.0, 0.0, 0.0),
                new GeoCoordinate(90.0, 140.0, 100.0));
            GeodesicInverseResult polePath = calculator.CalculateInverse(
                new GeoCoordinate(90.0, 0.0, 0.0),
                new GeoCoordinate(0.0, 30.0, 0.0));
            GeodesicInverseResult antipodal = calculator.CalculateInverse(
                new GeoCoordinate(0.0, 0.0, 0.0),
                new GeoCoordinate(0.0, 180.0, 0.0));
            GeodesicInverseResult nearAntipodal = calculator.CalculateInverse(
                new GeoCoordinate(0.0, 0.0, 0.0),
                new GeoCoordinate(0.5, 179.5, 0.0));

            Assert.That(coincident.DistanceMeters, Is.EqualTo(0.0));
            Assert.That(coincident.Status, Is.EqualTo(GeodesicCalculationStatus.CoincidentPoints));
            Assert.That(coincident.HasDefinedAzimuth, Is.False);
            Assert.That(samePole.DistanceMeters, Is.EqualTo(0.0));
            Assert.That(samePole.HasDefinedAzimuth, Is.False);
            Assert.That(polePath.Status, Is.EqualTo(GeodesicCalculationStatus.UndefinedAzimuth));
            Assert.That(antipodal.DistanceMeters, Is.EqualTo(20003931.458625447).Within(0.001));
            Assert.That(antipodal.HasDefinedAzimuth, Is.False);
            Assert.That(IsFinite(nearAntipodal.DistanceMeters), Is.True);
            Assert.That(nearAntipodal.Status, Is.EqualTo(GeodesicCalculationStatus.Success));
            Assert.That(nearAntipodal.DistanceMeters, Is.EqualTo(19936288.5789653).Within(0.001));
        }

        [Test]
        public void GeodesicRejectsInvalidDirectInputs()
        {
            var calculator = new GeodesicCalculator();
            var start = new GeoCoordinate(0.0, 0.0, 0.0);

            Assert.Throws<ArgumentOutOfRangeException>(() => calculator.CalculateDestination(
                start, double.NaN, 1.0, 0.0, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => calculator.CalculateDestination(
                start, 0.0, -1.0, 0.0, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => calculator.CalculateDestination(
                start, 0.0, 1.0, double.PositiveInfinity, out _));
            Assert.Throws<ArgumentNullException>(() => calculator.CalculateInverse(null, start));
        }

        [Test]
        public void ConfigurationCodecRoundTripsAndReportsUnknownKeys()
        {
            var defaults = new GeoSimDefaultConfig();
            var codec = new ConfigJsonCodec(defaults);
            GeoSimConfig source = defaults.CreateDefaults();
            source.General.MasterSeed = ulong.MaxValue;
            source.Geography.ReferenceOrigin = new GeoCoordinate(51.5, -0.1, 75.0);

            GeoSimConfig decoded = codec.Deserialize(codec.Serialize(source), out IReadOnlyList<string> unknownKeys);
            Assert.That(decoded.General.MasterSeed, Is.EqualTo(ulong.MaxValue));
            Assert.That(decoded.Geography.ReferenceOrigin, Is.EqualTo(source.Geography.ReferenceOrigin));
            Assert.That(unknownKeys, Is.Empty);

            GeoSimConfig partial = codec.Deserialize(
                "{\"schemaVersion\":1,\"futureSetting\":true}",
                out unknownKeys);
            Assert.That(partial.General.MasterSeed, Is.EqualTo(1UL));
            Assert.That(unknownKeys, Does.Contain("futureSetting"));
            Assert.Throws<FormatException>(() => codec.Deserialize("{", out _));
            Assert.Throws<ArgumentException>(() => codec.Serialize(new GeoSimConfig { SchemaVersion = 1 }));
        }

        [Test]
        public void ConfigurationRepositoryCreatesDefaultsAndKeepsCrossFieldValidationValid()
        {
            var defaults = new GeoSimDefaultConfig();
            var storage = new MemoryConfigStorage();
            var validator = new ConfigValidator(defaults);
            var repository = new ConfigRepository(
                storage,
                new ConfigJsonCodec(defaults),
                validator,
                defaults,
                new ConfigMigration());

            ConfigLoadResult loaded = repository.LoadOrCreate();
            Assert.That(loaded.CanStart, Is.True);
            Assert.That(loaded.Status, Is.EqualTo(ConfigLoadStatus.CreatedFromDefaults));
            Assert.That(loaded.SaveSucceeded, Is.True);
            Assert.That(storage.WriteCount, Is.EqualTo(1));

            GeoSimConfig constrained = defaults.CreateDefaults();
            constrained.Simulation.MinimumTimeScale = 3.0;
            constrained.Simulation.MaximumTimeScale = 3.0;
            constrained.Simulation.InitialTimeScale = double.NaN;
            ConfigValidationResult validation = validator.ValidateAndNormalize(constrained);

            Assert.That(validation.IsValid, Is.False);
            Assert.That(validation.NormalizedConfig.Simulation.InitialTimeScale, Is.EqualTo(1.0));
            Assert.That(validation.NormalizedConfig.Simulation.MinimumTimeScale, Is.EqualTo(0.25));
            Assert.That(validation.NormalizedConfig.Simulation.MaximumTimeScale, Is.EqualTo(4.0));
        }

        [Test]
        public void ConfigurationRepositoryRecoversMalformedJsonWithoutReplacingTheSource()
        {
            var defaults = new GeoSimDefaultConfig();
            var storage = new MemoryConfigStorage("{\"schemaVersion\":");
            var repository = new ConfigRepository(
                storage,
                new ConfigJsonCodec(defaults),
                new ConfigValidator(defaults),
                defaults,
                new ConfigMigration());

            ConfigLoadResult loaded = repository.LoadOrCreate();

            Assert.That(loaded.CanStart, Is.True);
            Assert.That(loaded.Status, Is.EqualTo(ConfigLoadStatus.RecoveredWithDefaults));
            Assert.That(loaded.Config.General.MasterSeed, Is.EqualTo(1UL));
            Assert.That(storage.Contents, Is.EqualTo("{\"schemaVersion\":"));
            Assert.That(storage.WriteCount, Is.Zero);
        }

        [Test]
        public void ConfigurationRepositoryRecoversInvalidTypesAndFutureVersionsWithoutSaving()
        {
            var defaults = new GeoSimDefaultConfig();
            var validator = new ConfigValidator(defaults);
            var codec = new ConfigJsonCodec(defaults);
            var invalidTypeStorage = new MemoryConfigStorage(
                "{\"schemaVersion\":1,\"simulation\":{\"fixedTickSeconds\":\"bad\"}}");
            var invalidTypeRepository = new ConfigRepository(
                invalidTypeStorage,
                codec,
                validator,
                defaults,
                new ConfigMigration());
            ConfigLoadResult invalidType = invalidTypeRepository.LoadOrCreate();

            var futureStorage = new MemoryConfigStorage("{\"schemaVersion\":2}");
            var futureRepository = new ConfigRepository(
                futureStorage,
                codec,
                validator,
                defaults,
                new ConfigMigration());
            ConfigLoadResult futureVersion = futureRepository.LoadOrCreate();

            Assert.That(invalidType.CanStart, Is.True);
            Assert.That(invalidType.Status, Is.EqualTo(ConfigLoadStatus.RecoveredWithDefaults));
            Assert.That(invalidType.Config.Simulation.FixedTickSeconds, Is.EqualTo(0.1));
            Assert.That(invalidType.Issues, Is.Not.Empty);
            Assert.That(invalidTypeStorage.Contents, Does.Contain("\"bad\""));
            Assert.That(invalidTypeStorage.WriteCount, Is.Zero);
            Assert.That(futureVersion.Status, Is.EqualTo(ConfigLoadStatus.UnsupportedVersion));
            Assert.That(futureVersion.CanStart, Is.True);
            Assert.That(futureStorage.Contents, Is.EqualTo("{\"schemaVersion\":2}"));
            Assert.That(futureStorage.WriteCount, Is.Zero);
        }

        [Test]
        public void ConfigurationRepositoryKeepsValidatedDefaultsWhenPersistenceFails()
        {
            var defaults = new GeoSimDefaultConfig();
            var storage = new MemoryConfigStorage { ThrowOnWrite = true };
            var repository = new ConfigRepository(
                storage,
                new ConfigJsonCodec(defaults),
                new ConfigValidator(defaults),
                defaults,
                new ConfigMigration());

            ConfigLoadResult loaded = repository.LoadOrCreate();

            Assert.That(loaded.CanStart, Is.True);
            Assert.That(loaded.Config.General.MasterSeed, Is.EqualTo(1UL));
            Assert.That(loaded.SaveAttempted, Is.True);
            Assert.That(loaded.SaveSucceeded, Is.False);
            Assert.That(loaded.Issues, Has.Count.EqualTo(1));
            Assert.That(loaded.Issues[0].Severity, Is.EqualTo(ConfigIssueSeverity.Error));
        }

        [Test]
        public void SeededRandomMatchesApprovedVectorAndKeepsStreamsIndependent()
        {
            var random = new SeededRandom(1UL);
            IRandomStream stream = random.GetStream("scenario.spawn");
            Assert.That(stream.NextUInt32(), Is.EqualTo(0xD2B4D566U));
            Assert.That(random.GetStream("scenario.spawn"), Is.SameAs(stream));

            var interleaved = new SeededRandom(123UL);
            IRandomStream consumedStream = interleaved.GetStream("terrain.noise");
            IRandomStream untouchedStream = interleaved.GetStream("scenario.spawn");
            for (int index = 0; index < 100; index++)
            {
                consumedStream.NextUInt32();
            }

            uint interleavedValue = untouchedStream.NextUInt32();
            uint isolatedValue = new SeededRandom(123UL).GetStream("scenario.spawn").NextUInt32();
            Assert.That(interleavedValue, Is.EqualTo(isolatedValue));
            Assert.Throws<ArgumentException>(() => random.GetStream("Scenario.Spawn"));

            for (int index = 0; index < 100; index++)
            {
                Assert.That(stream.NextInt(-3, 4), Is.InRange(-3, 3));
                Assert.That(stream.NextDouble(-2.0, 5.0), Is.InRange(-2.0, 5.0));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextInt(1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextDouble(1.0, 1.0));
        }

        [Test]
        public void SimulationClockEnforcesScaleAndFrameDeltaBoundaries()
        {
            var defaults = new GeoSimDefaultConfig();
            var clock = new SimulationClock(defaults.CreateDefaults().Simulation);

            clock.SetTimeScale(0.25);
            clock.SetTimeScale(4.0);
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetTimeScale(0.249));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetTimeScale(4.001));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetTimeScale(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.AccumulateRealTime(-0.1));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.AccumulateRealTime(double.PositiveInfinity));
        }

        [Test]
        public void WorldExecutesFixedTicksInStableOrderAndPauseStepContract()
        {
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            config.Simulation.MaximumTicksPerFrame = 2;
            var sink = new MemoryLogSink();
            var world = new SimulationWorldFactory(sink, new ConfigValidator(defaults)).Create(config);
            var calls = new List<string>();
            world.Loop.RegisterSystem(new RecordingSystem(SimulationStage.GameMovement, 20, calls));
            world.Loop.RegisterSystem(new RecordingSystem(SimulationStage.GameMovement, 10, calls));
            world.Start();

            Assert.That(world.AdvanceFrame(0.35), Is.EqualTo(2));
            Assert.That(world.Clock.TickIndex, Is.EqualTo(2));
            Assert.That(world.Clock.SimulationTimeSeconds, Is.EqualTo(0.2).Within(1e-12));
            Assert.That(calls, Is.EqualTo(new[] { "10:1", "20:1", "10:2", "20:2" }));

            world.Pause();
            Assert.That(world.AdvanceFrame(0.5), Is.EqualTo(0));
            Assert.That(world.StepOnce(), Is.True);
            Assert.That(world.Clock.TickIndex, Is.EqualTo(3));
            Assert.That(world.Clock.IsPaused, Is.True);
            world.Resume();
            Assert.That(world.AdvanceFrame(0.0), Is.EqualTo(1));
            Assert.That(world.Clock.TickIndex, Is.EqualTo(4));
            world.Dispose();
        }

        [Test]
        public void WorldTimeScaleChangesTickCadenceWithoutChangingTickDuration()
        {
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            var world = new SimulationWorldFactory(new MemoryLogSink(), new ConfigValidator(defaults)).Create(config);
            world.Clock.SetTimeScale(2.0);
            world.Start();

            Assert.That(world.AdvanceFrame(0.05), Is.EqualTo(1));
            Assert.That(world.Clock.SimulationTimeSeconds, Is.EqualTo(0.1).Within(1e-12));
            world.Dispose();
        }

        [Test]
        public void WorldFaultsAndStopsRemainingTickSystemsAfterSystemFailure()
        {
            var defaults = new GeoSimDefaultConfig();
            var sink = new MemoryLogSink();
            var world = new SimulationWorldFactory(sink, new ConfigValidator(defaults)).Create(defaults.CreateDefaults());
            var calls = new List<string>();
            world.Loop.RegisterSystem(new FailingSystem(calls));
            world.Loop.RegisterSystem(new RecordingSystem(SimulationStage.GameMovement, 20, calls));
            world.Start();

            Assert.That(world.AdvanceFrame(0.1), Is.EqualTo(1));
            Assert.That(world.State, Is.EqualTo(SimulationWorldState.Faulted));
            Assert.That(calls, Is.EqualTo(new[] { "failed" }));
            Assert.That(sink.Records, Has.Count.EqualTo(1));
            Assert.That(sink.Records[0].Code, Is.EqualTo("core.tick.failed"));
            world.Dispose();
        }

        [Test]
        public void WorldOwnsServicesByTypeAndDisposesThemInReverseRegistrationOrder()
        {
            var defaults = new GeoSimDefaultConfig();
            var sink = new MemoryLogSink();
            var world = new SimulationWorldFactory(sink, new ConfigValidator(defaults)).Create(defaults.CreateDefaults());
            var disposalOrder = new List<string>();
            var first = new RecordingWorldService("first", disposalOrder);
            var second = new AlternateRecordingWorldService("second", disposalOrder);

            world.RegisterService(first);
            world.RegisterService(second);

            Assert.That(world.TryGetService(out RecordingWorldService retrieved), Is.True);
            Assert.That(retrieved, Is.SameAs(first));
            Assert.Throws<InvalidOperationException>(() => world.RegisterService(new RecordingWorldService("duplicate", disposalOrder)));
            Assert.Throws<InvalidOperationException>(() => world.RegisterService<IWorldServiceContract>(first));

            world.Dispose();
            world.Dispose();

            Assert.That(disposalOrder, Is.EqualTo(new[] { "second", "first" }));
            Assert.Throws<InvalidOperationException>(() => world.TryGetService(out RecordingWorldService ignored));
        }

        [Test]
        public void WorldRejectsServiceRegistrationAfterStart()
        {
            var defaults = new GeoSimDefaultConfig();
            var world = new SimulationWorldFactory(new MemoryLogSink(), new ConfigValidator(defaults)).Create(defaults.CreateDefaults());
            world.Start();

            Assert.Throws<InvalidOperationException>(() => world.RegisterService(new RecordingWorldService("late", new List<string>())));

            world.Dispose();
        }

        [Test]
        public void EventBusDefersPublishedEventsAndSubscriptionChangesToNextBatch()
        {
            var defaults = new GeoSimDefaultConfig();
            var clock = new SimulationClock(defaults.CreateDefaults().Simulation);
            var logger = new SimulationLogger(clock, new MemoryLogSink(), SimulationLogLevel.Trace);
            var bus = new SimulationEventBus(logger);
            var received = new List<int>();
            var lateReceived = new List<int>();
            SubscriptionToken lateToken = null;
            bus.Subscribe<TestEvent>(simulationEvent =>
            {
                received.Add(simulationEvent.Value);
                if (simulationEvent.Value == 1)
                {
                    lateToken = bus.Subscribe<TestEvent>(nextEvent => lateReceived.Add(nextEvent.Value));
                    bus.Publish(new TestEvent(2));
                    Assert.That(bus.DispatchPending(), Is.EqualTo(0));
                }
            });
            bus.Publish(new TestEvent(1));

            Assert.That(bus.DispatchPending(), Is.EqualTo(1));
            Assert.That(received, Is.EqualTo(new[] { 1 }));
            Assert.That(lateReceived, Is.Empty);
            Assert.That(bus.DispatchPending(), Is.EqualTo(1));
            Assert.That(received, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(lateReceived, Is.EqualTo(new[] { 2 }));
            lateToken.Dispose();
        }

        [Test]
        public void EventBusDispatchesSubscribersInRegistrationOrder()
        {
            var defaults = new GeoSimDefaultConfig();
            var logger = new SimulationLogger(
                new SimulationClock(defaults.CreateDefaults().Simulation),
                new MemoryLogSink(),
                SimulationLogLevel.Trace);
            var bus = new SimulationEventBus(logger);
            var received = new List<int>();
            bus.Subscribe<TestEvent>(_ => received.Add(1));
            bus.Subscribe<TestEvent>(_ => received.Add(2));
            bus.Publish(new TestEvent(0));

            bus.DispatchPending();

            Assert.That(received, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void EventBusLogsSubscriberFailureAndContinuesDispatch()
        {
            var defaults = new GeoSimDefaultConfig();
            var sink = new MemoryLogSink();
            var logger = new SimulationLogger(
                new SimulationClock(defaults.CreateDefaults().Simulation),
                sink,
                SimulationLogLevel.Trace);
            var bus = new SimulationEventBus(logger);
            var received = new List<int>();
            bus.Subscribe<TestEvent>(_ => throw new InvalidOperationException("test failure"));
            bus.Subscribe<TestEvent>(simulationEvent => received.Add(simulationEvent.Value));
            bus.Publish(new TestEvent(7));

            Assert.That(bus.DispatchPending(), Is.EqualTo(1));
            Assert.That(received, Is.EqualTo(new[] { 7 }));
            Assert.That(sink.Records, Has.Count.EqualTo(1));
            Assert.That(sink.Records[0].Code, Is.EqualTo("event.subscriber.failed"));
        }

        [Test]
        public void EntityIdsAndRegistryPreserveStableIdentityContracts()
        {
            var generator = new EntityIdGenerator();
            EntityId first = generator.NextId();
            EntityId second = generator.NextId();
            var registry = new EntityRegistry();
            var identity = new TestIdentity(first);

            Assert.That(first.Value, Is.EqualTo(1UL));
            Assert.That(second.Value, Is.EqualTo(2UL));
            Assert.That(first.ToHexString(), Is.EqualTo("0000000000000001"));
            Assert.That(registry.Register(identity), Is.True);
            Assert.That(registry.Register(new TestIdentity(first)), Is.False);
            Assert.That(registry.Register(new AlternativeIdentity(second)), Is.True);
            Assert.That(registry.TryGet(first, out IEntityIdentity found), Is.True);
            Assert.That(found, Is.SameAs(identity));
            Assert.That(registry.TryGet(second, out found), Is.True);
            Assert.That(found, Is.TypeOf<AlternativeIdentity>());
            Assert.That(registry.Unregister(new EntityId(99UL)), Is.False);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private sealed class MemoryConfigStorage : IConfigStorage
        {
            public MemoryConfigStorage(string contents = null)
            {
                Contents = contents;
                FileExists = contents != null;
            }

            public bool FileExists { get; private set; }
            public string Contents { get; private set; }
            public int WriteCount { get; private set; }
            public bool ThrowOnWrite { get; set; }

            public bool Exists()
            {
                return FileExists;
            }

            public string ReadAllText()
            {
                return Contents;
            }

            public void WriteAtomically(string jsonText)
            {
                if (ThrowOnWrite)
                {
                    throw new InvalidOperationException("test write failure");
                }

                Contents = jsonText;
                FileExists = true;
                WriteCount++;
            }
        }

        private sealed class MemoryLogSink : ISimulationLogSink
        {
            public List<SimulationLogRecord> Records { get; } = new List<SimulationLogRecord>();

            public void Write(SimulationLogRecord record)
            {
                Records.Add(record);
            }
        }

        private sealed class RecordingSystem : ISimulationTickSystem
        {
            private readonly IList<string> _calls;

            public RecordingSystem(SimulationStage stage, int executionOrder, IList<string> calls)
            {
                Stage = stage;
                ExecutionOrder = executionOrder;
                _calls = calls;
            }

            public SimulationStage Stage { get; }
            public int ExecutionOrder { get; }

            public void Tick(SimulationTickContext context)
            {
                _calls.Add(ExecutionOrder + ":" + context.TickIndex);
            }
        }

        private sealed class FailingSystem : ISimulationTickSystem
        {
            private readonly IList<string> _calls;

            public FailingSystem(IList<string> calls)
            {
                _calls = calls;
            }

            public SimulationStage Stage
            {
                get { return SimulationStage.GameMovement; }
            }

            public int ExecutionOrder
            {
                get { return 10; }
            }

            public void Tick(SimulationTickContext context)
            {
                _calls.Add("failed");
                throw new InvalidOperationException("test tick failure");
            }
        }

        private sealed class TestEvent : ISimulationEvent
        {
            public TestEvent(int value)
            {
                Value = value;
            }

            public int Value { get; }
            public SimulationEventId EventId { get; } = new SimulationEventId(1UL);
            public long TickIndex { get; } = 0L;
            public double OccurredAtSeconds { get; } = 0.0;
            public EntityId? PublisherId { get; } = null;
        }

        private sealed class TestIdentity : IEntityIdentity
        {
            public TestIdentity(EntityId id)
            {
                Id = id;
            }

            public EntityId Id { get; }
        }

        private sealed class AlternativeIdentity : IEntityIdentity
        {
            public AlternativeIdentity(EntityId id)
            {
                Id = id;
            }

            public EntityId Id { get; }
        }

        private interface IWorldServiceContract : IDisposable
        {
        }

        private sealed class RecordingWorldService : IDisposable, IWorldServiceContract
        {
            private readonly string _name;
            private readonly IList<string> _disposalOrder;

            public RecordingWorldService(string name, IList<string> disposalOrder)
            {
                _name = name;
                _disposalOrder = disposalOrder;
            }

            public void Dispose()
            {
                _disposalOrder.Add(_name);
            }
        }

        private sealed class AlternateRecordingWorldService : IDisposable
        {
            private readonly string _name;
            private readonly IList<string> _disposalOrder;

            public AlternateRecordingWorldService(string name, IList<string> disposalOrder)
            {
                _name = name;
                _disposalOrder = disposalOrder;
            }

            public void Dispose()
            {
                _disposalOrder.Add(_name);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Environment;
using GeoSim.Geography;
using NUnit.Framework;

namespace GeoSim.Tests.EditMode
{
    public sealed class TerrainEntityDomainTests
    {
        [Test]
        public void TerrainBuildIsReproducibleAndIndependentFromOtherStreams()
        {
            GeoSimConfig firstConfig = CreateConfig();
            GeoSimConfig secondConfig = firstConfig.Copy();
            SimulationWorld firstWorld = CreateWorld(firstConfig);
            SimulationWorld secondWorld = CreateWorld(secondConfig);
            firstWorld.Random.GetStream("scenario.spawn").NextUInt32();
            var firstService = new TerrainService(firstWorld, new GeodesicCalculator());
            var secondService = new TerrainService(secondWorld, new GeodesicCalculator());

            TerrainBuildResult first = firstService.BuildInitial(firstConfig.Terrain);
            TerrainBuildResult second = secondService.BuildInitial(secondConfig.Terrain);

            Assert.That(first.Status, Is.EqualTo(TerrainBuildStatus.Built));
            Assert.That(second.Status, Is.EqualTo(TerrainBuildStatus.Built));
            Assert.That(first.Field.HeightsEllipsoidalMeters.Count, Is.EqualTo(17 * 17));
            for (int index = 0; index < first.Field.HeightsEllipsoidalMeters.Count; index++)
            {
                Assert.That(first.Field.HeightsEllipsoidalMeters[index], Is.EqualTo(second.Field.HeightsEllipsoidalMeters[index]));
            }

            IRandomStream expectedStream = new SeededRandom(secondConfig.General.MasterSeed).GetStream("terrain.height");
            for (int index = 0; index < secondConfig.Terrain.GeneratedFeatureCount * 6; index++)
            {
                expectedStream.NextUnitDouble();
            }

            Assert.That(secondWorld.Random.GetStream("terrain.height").NextUInt32(), Is.EqualTo(expectedStream.NextUInt32()));
            firstWorld.Dispose();
            secondWorld.Dispose();
        }

        [Test]
        public void TerrainProviderMatchesGridSamplesAndRejectsOutsideCoordinates()
        {
            GeoSimConfig config = CreateConfig();
            SimulationWorld world = CreateWorld(config);
            var service = new TerrainService(world, new GeodesicCalculator());
            TerrainHeightProvider provider = service.GetHeightProvider();
            Assert.That(provider.TryGetHeight(config.Terrain.Center).Status, Is.EqualTo(TerrainHeightStatus.NotReady));
            TerrainBuildResult build = service.BuildInitial(config.Terrain);
            Assert.That(build.Status, Is.EqualTo(TerrainBuildStatus.Built));

            for (int north = 0; north < build.Field.Grid.SamplesNorth; north++)
            {
                for (int east = 0; east < build.Field.Grid.SamplesEast; east++)
                {
                    GeoCoordinate point = build.Field.Grid.GetCoordinate(
                        east,
                        north,
                        build.Field.GetHeight(east, north));
                    TerrainHeightResult result = provider.TryGetHeight(point);
                    Assert.That(
                        result.Status,
                        Is.EqualTo(TerrainHeightStatus.Success),
                        "Grid sample query failed at east=" + east + ", north=" + north + ".");
                    Assert.That(result.EllipsoidalHeightMeters, Is.EqualTo(build.Field.GetHeight(east, north)).Within(1e-6));
                    Assert.That(result.Revision, Is.EqualTo(build.Field.Revision));
                }
            }

            TerrainGridSpec grid = build.Field.Grid;
            double eastSpacing = grid.EastSpacingMeters;
            double northSpacing = grid.NorthSpacingMeters;
            foreach (double[] point in new[]
            {
                new[] { -grid.WidthMeters * 0.5 + 7.25 * eastSpacing, -grid.DepthMeters * 0.5 + 7.75 * northSpacing },
                new[] { -grid.WidthMeters * 0.5 + 7.75 * eastSpacing, -grid.DepthMeters * 0.5 + 7.25 * northSpacing },
                new[] { -grid.WidthMeters * 0.5 + 7.5 * eastSpacing, -grid.DepthMeters * 0.5 + 7.5 * northSpacing }
            })
            {
                GeoCoordinate query = grid.GetCoordinateAtOffset(point[0], point[1], config.Terrain.Center.EllipsoidalHeightMeters);
                TerrainHeightResult actual = provider.TryGetHeight(query);
                Assert.That(actual.Status, Is.EqualTo(TerrainHeightStatus.Success));
                Assert.That(actual.EllipsoidalHeightMeters, Is.EqualTo(Interpolate(build.Field, point[0], point[1])).Within(1e-5));
            }

            foreach (double[] offset in new[]
            {
                new[] { grid.WidthMeters * 0.5 + 0.2, 0.0 },
                new[] { -grid.WidthMeters * 0.5 - 0.2, 0.0 },
                new[] { 0.0, grid.DepthMeters * 0.5 + 0.2 },
                new[] { 0.0, -grid.DepthMeters * 0.5 - 0.2 }
            })
            {
                GeoCoordinate outside = grid.GetCoordinateAtOffset(offset[0], offset[1], config.Terrain.Center.EllipsoidalHeightMeters);
                Assert.That(provider.TryGetHeight(outside).Status, Is.EqualTo(TerrainHeightStatus.OutsideTerrain));
            }

            Assert.Throws<ArgumentNullException>(() => provider.TryGetHeight(null));
            world.Dispose();
        }

        [Test]
        public void ExplicitTerrainFeaturesDoNotConsumeTerrainRandomStream()
        {
            GeoSimConfig config = CreateConfig();
            config.Terrain.GeneratedFeatureCount = 0;
            config.Terrain.Features = new List<TerrainFeatureDefinition>
            {
                new TerrainFeatureDefinition
                {
                    Kind = TerrainFeatureKind.Mountain,
                    EastMeters = 0.0,
                    NorthMeters = 0.0,
                    RadiusMeters = 900.0,
                    AmplitudeMeters = 250.0,
                    ShapeExponent = 2.0
                }
            };
            SimulationWorld world = CreateWorld(config);
            SimulationWorld expectedWorld = CreateWorld(config.Copy());
            var service = new TerrainService(world, new GeodesicCalculator());
            Assert.That(service.BuildInitial(config.Terrain).Status, Is.EqualTo(TerrainBuildStatus.Built));
            uint actualNext = world.Random.GetStream("terrain.height").NextUInt32();
            uint expectedNext = expectedWorld.Random.GetStream("terrain.height").NextUInt32();
            Assert.That(actualNext, Is.EqualTo(expectedNext));
            Assert.That(service.BuildInitial(config.Terrain).Status, Is.EqualTo(TerrainBuildStatus.AlreadyBuilt));
            world.Dispose();
            expectedWorld.Dispose();
        }

        [Test]
        public void TerrainFeatureKindsProduceConfiguredHeightChanges()
        {
            GeoSimConfig baseline = CreateConfig();
            baseline.Terrain.GeneratedFeatureCount = 0;
            baseline.Terrain.Features.Clear();
            var builder = new ProceduralTerrainBuilder(new GeodesicCalculator());
            var expectedHeights = new Dictionary<TerrainFeatureKind, double>
            {
                { TerrainFeatureKind.Mountain, 250.0 },
                { TerrainFeatureKind.Valley, -250.0 },
                { TerrainFeatureKind.Rolling, 100.0 }
            };

            foreach (KeyValuePair<TerrainFeatureKind, double> item in expectedHeights)
            {
                GeoSimConfig config = baseline.Copy();
                config.Terrain.Features.Add(new TerrainFeatureDefinition
                {
                    Kind = item.Key,
                    EastMeters = 0.0,
                    NorthMeters = 0.0,
                    RadiusMeters = 900.0,
                    AmplitudeMeters = item.Value,
                    ShapeExponent = 2.0
                });

                TerrainHeightField field = builder.Build(
                    config.Terrain,
                    null,
                    new TerrainRevision((ulong)item.Key + 1UL));

                Assert.That(field.GetHeight(8, 8), Is.EqualTo(item.Value).Within(1e-10));
            }
        }

        [Test]
        public void InvalidTerrainConfigurationDoesNotConsumeRandomValues()
        {
            GeoSimConfig config = CreateConfig();
            config.Terrain.MinimumFeatureRadiusMeters = 2000.0;
            config.Terrain.MaximumFeatureRadiusMeters = 1000.0;
            SimulationWorld world = CreateWorld(CreateConfig());
            SimulationWorld expectedWorld = CreateWorld(CreateConfig());
            var service = new TerrainService(world, new GeodesicCalculator());

            Assert.That(service.BuildInitial(config.Terrain).Status, Is.EqualTo(TerrainBuildStatus.InvalidConfiguration));
            Assert.That(
                world.Random.GetStream("terrain.height").NextUInt32(),
                Is.EqualTo(expectedWorld.Random.GetStream("terrain.height").NextUInt32()));
            world.Dispose();
            expectedWorld.Dispose();
        }

        [Test]
        public void ConfigurationCodecPreservesOrderedFeaturesAndOptionalSectionDefaults()
        {
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            config.Terrain.Features = new List<TerrainFeatureDefinition>
            {
                new TerrainFeatureDefinition
                {
                    Kind = TerrainFeatureKind.Mountain,
                    EastMeters = -100.0,
                    NorthMeters = 200.0,
                    RadiusMeters = 1200.0,
                    AmplitudeMeters = 400.0,
                    ShapeExponent = 1.5
                },
                new TerrainFeatureDefinition
                {
                    Kind = TerrainFeatureKind.Valley,
                    EastMeters = 300.0,
                    NorthMeters = -400.0,
                    RadiusMeters = 2000.0,
                    AmplitudeMeters = -250.0,
                    ShapeExponent = 2.0
                }
            };
            config.Terrain.GeneratedFeatureCount = 0;
            var validator = new ConfigValidator(defaults);
            ConfigValidationResult validation = validator.ValidateAndNormalize(config);
            Assert.That(validation.IsValid, Is.True);
            var codec = new ConfigJsonCodec(defaults);
            string json = codec.Serialize(validation.NormalizedConfig);
            GeoSimConfig roundTrip = codec.Deserialize(json, out IReadOnlyList<string> unknownKeys);

            Assert.That(unknownKeys, Is.Empty);
            Assert.That(roundTrip.Terrain.Features, Has.Count.EqualTo(2));
            Assert.That(roundTrip.Terrain.Features[0].Kind, Is.EqualTo(TerrainFeatureKind.Mountain));
            Assert.That(roundTrip.Terrain.Features[1].Kind, Is.EqualTo(TerrainFeatureKind.Valley));
            Assert.That(roundTrip.Terrain.GeneratedFeatureCount, Is.Zero);
            Assert.That(roundTrip.EntityDefaults.MaximumEntities, Is.EqualTo(config.EntityDefaults.MaximumEntities));

            int terrainSection = json.IndexOf(",\"terrain\":", StringComparison.Ordinal);
            Assert.That(terrainSection, Is.GreaterThan(0));
            string phaseOneOnlyJson = json.Substring(0, terrainSection) + "}";
            GeoSimConfig phaseOneOnly = codec.Deserialize(phaseOneOnlyJson, out unknownKeys);
            Assert.That(phaseOneOnly.General.MasterSeed, Is.EqualTo(config.General.MasterSeed));
            Assert.That(phaseOneOnly.Terrain.Center, Is.EqualTo(config.Geography.ReferenceOrigin));
            Assert.That(phaseOneOnly.EntityDefaults.MaximumEntities, Is.EqualTo(defaults.CreateDefaults().EntityDefaults.MaximumEntities));
        }

        [Test]
        public void EntityFactoryCreatesTypedEntitiesAndRemovesIdentityOnce()
        {
            GeoSimConfig config = CreateConfig();
            config.EntityDefaults.MaximumEntities = 2;
            SimulationWorld world = CreateWorld(config);
            var factory = new EntityFactory(world, config);
            var position = new GeoCoordinate(10.0, 20.0, 125.0);
            EntityCreationResult threatResult = factory.Create(
                new ThreatDefinition(new EntityDefinitionId("threat.default"), ThreatKind.Ballistic, "threat.red"),
                position);
            EntityCreationResult facilityResult = factory.Create(
                new FacilityDefinition(
                    new EntityDefinitionId("facility.radar"),
                    FacilityKind.Radar,
                    "facility.amber",
                    true,
                    720.0),
                position);

            Assert.That(threatResult.Status, Is.EqualTo(EntityCreationStatus.Success));
            Assert.That(threatResult.Entity, Is.TypeOf<BallisticThreatEntity>());
            Assert.That(threatResult.Entity.Position, Is.SameAs(position));
            Assert.That(threatResult.Entity.LifecycleState, Is.EqualTo(EntityLifecycleState.Active));
            Assert.That(facilityResult.Entity, Is.TypeOf<RadarFacility>());
            Assert.That(((FacilityEntity)facilityResult.Entity).HeadingDegrees, Is.EqualTo(0.0));
            Assert.That(facilityResult.Entity.Id, Is.Not.EqualTo(threatResult.Entity.Id));
            Assert.That(factory.Create(new InterceptorDefinition(new EntityDefinitionId("interceptor.default"), "interceptor.cyan"), position).Status,
                Is.EqualTo(EntityCreationStatus.CapacityReached));

            Assert.That(world.EventBus.DispatchPending(), Is.EqualTo(4));
            Assert.That(factory.Remove(threatResult.Entity.Id), Is.True);
            Assert.That(factory.Remove(threatResult.Entity.Id), Is.False);
            Assert.That(threatResult.Entity.LifecycleState, Is.EqualTo(EntityLifecycleState.Removed));
            Assert.That(world.EntityRegistry.Contains(threatResult.Entity.Id), Is.False);
            Assert.That(world.EventBus.DispatchPending(), Is.EqualTo(1));
            EntityCreationResult interceptorResult = factory.Create(
                new InterceptorDefinition(new EntityDefinitionId("interceptor.default"), "interceptor.cyan"),
                position);
            Assert.That(interceptorResult.Status, Is.EqualTo(EntityCreationStatus.Success));
            Assert.That(interceptorResult.Entity, Is.TypeOf<InterceptorEntity>());
            world.Dispose();
        }

        [Test]
        public void EntityDefinitionsValidateHeadingAndLifecycleTransitions()
        {
            Assert.That(
                new FacilityDefinition(new EntityDefinitionId("facility.launcher"), FacilityKind.Launcher, "facility.green", true, -360.0).DefaultHeadingDegrees,
                Is.EqualTo(0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new FacilityDefinition(new EntityDefinitionId("facility.invalid"), FacilityKind.Radar, "facility.amber", true, double.NaN));

            GeoSimConfig config = CreateConfig();
            config.EntityDefaults.DefaultLifecycleState = "Disabled";
            SimulationWorld world = CreateWorld(config);
            var factory = new EntityFactory(world, config);
            GeoCoordinate position = new GeoCoordinate(0.0, 0.0, 0.0);
            EntityCreationResult created = factory.Create(
                new InterceptorDefinition(new EntityDefinitionId("interceptor.disabled"), "interceptor.cyan"),
                position);
            Assert.That(created.Entity.LifecycleState, Is.EqualTo(EntityLifecycleState.Disabled));
            Assert.That(factory.Activate(created.Entity.Id), Is.True);
            Assert.That(created.Entity.LifecycleState, Is.EqualTo(EntityLifecycleState.Active));
            Assert.That(factory.Disable(created.Entity.Id), Is.True);
            Assert.That(factory.Remove(created.Entity.Id), Is.True);
            Assert.That(factory.Activate(created.Entity.Id), Is.False);
            world.Dispose();
        }

        private static GeoSimConfig CreateConfig()
        {
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            config.Terrain.WidthMeters = 4000.0;
            config.Terrain.DepthMeters = 4000.0;
            config.Terrain.SamplesEast = 17;
            config.Terrain.SamplesNorth = 17;
            config.Terrain.MinimumFeatureRadiusMeters = 500.0;
            config.Terrain.MaximumFeatureRadiusMeters = 1500.0;
            config.Terrain.GeneratedFeatureCount = 3;
            ConfigValidationResult result = new ConfigValidator(defaults).ValidateAndNormalize(config);
            Assert.That(result.IsValid, Is.True, string.Join("; ", result.Issues));
            return result.NormalizedConfig;
        }

        private static double Interpolate(TerrainHeightField field, double eastMeters, double northMeters)
        {
            TerrainGridSpec grid = field.Grid;
            double gridEast = (eastMeters + grid.WidthMeters * 0.5) / grid.EastSpacingMeters;
            double gridNorth = (northMeters + grid.DepthMeters * 0.5) / grid.NorthSpacingMeters;
            int eastCell = (int)Math.Floor(gridEast);
            int northCell = (int)Math.Floor(gridNorth);
            double u = gridEast - eastCell;
            double v = gridNorth - northCell;
            double southwest = field.GetHeight(eastCell, northCell);
            double southeast = field.GetHeight(eastCell + 1, northCell);
            double northwest = field.GetHeight(eastCell, northCell + 1);
            double northeast = field.GetHeight(eastCell + 1, northCell + 1);
            return v >= u
                ? (southwest * (1.0 - v)) + (northwest * (v - u)) + (northeast * u)
                : (southwest * (1.0 - u)) + (northeast * v) + (southeast * (u - v));
        }

        private static SimulationWorld CreateWorld(GeoSimConfig config)
        {
            var defaults = new GeoSimDefaultConfig();
            return new SimulationWorldFactory(new NullLogSink(), new ConfigValidator(defaults)).Create(config);
        }

        private sealed class NullLogSink : ISimulationLogSink
        {
            public void Write(SimulationLogRecord record) { }
        }
    }
}

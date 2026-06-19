using System.Collections;
using System.Reflection;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Environment;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GeoSim.Tests.PlayMode
{
    public sealed class TerrainEntityVisualTests
    {
        private GameObject _root;
        private TerrainVisualAdapter _terrainAdapter;
        private EntityVisualAdapter _entityAdapter;
        private SimulationWorld _world;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_entityAdapter != null)
            {
                _entityAdapter.Dispose();
                _entityAdapter = null;
            }

            if (_terrainAdapter != null)
            {
                _terrainAdapter.Dispose();
                _terrainAdapter = null;
            }

            if (_root != null)
            {
                Object.Destroy(_root);
                _root = null;
            }

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator TerrainMeshColliderAndTriangleWindingUseTheSameHeightField()
        {
            GeoSimConfig config = CreateConfig();
            _world = CreateWorld(config);
            var service = new TerrainService(_world, new GeodesicCalculator());
            TerrainBuildResult build = service.BuildInitial(config.Terrain);
            Assert.That(build.Status, Is.EqualTo(TerrainBuildStatus.Built));

            var coordinates = new RenderCoordinateAdapter(
                new GeoReference(config.Geography.ReferenceOrigin),
                config.Rendering.MetersPerUnityUnit);
            _root = new GameObject("Terrain Visual Test Root");
            _terrainAdapter = new TerrainVisualAdapter(_world.Logger);
            Assert.That(
                _terrainAdapter.Create(build.Field, coordinates, _root.transform, config.Terrain.ColliderLayerName),
                Is.True);

            Mesh mesh = _terrainAdapter.Mesh;
            Assert.That(_terrainAdapter.Root.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            Assert.That(_terrainAdapter.Root.GetComponent<MeshCollider>().sharedMesh, Is.SameAs(mesh));
            Assert.That(_terrainAdapter.Root.layer, Is.EqualTo(LayerMask.NameToLayer(config.Terrain.ColliderLayerName)));
            Vector3[] vertices = mesh.vertices;
            for (int north = 0; north < build.Field.Grid.SamplesNorth; north++)
            {
                for (int east = 0; east < build.Field.Grid.SamplesEast; east++)
                {
                    int index = north * build.Field.Grid.SamplesEast + east;
                    GeoCoordinate coordinate = build.Field.Grid.GetCoordinate(
                        east,
                        north,
                        build.Field.GetHeight(east, north));
                    Assert.That(coordinates.TryToUnityPosition(coordinate, out Vector3 projected), Is.True);
                    Assert.That(vertices[index], Is.EqualTo(projected));
                }
            }

            int[] triangles = mesh.triangles;
            Vector3 cross = Vector3.Cross(
                vertices[triangles[1]] - vertices[triangles[0]],
                vertices[triangles[2]] - vertices[triangles[0]]);
            Assert.That(cross.y, Is.GreaterThan(0.0f));
            Assert.That(mesh.normals[0].y, Is.GreaterThan(0.0f));
            _terrainAdapter.Dispose();
            _terrainAdapter.Dispose();
            Assert.That(_terrainAdapter.Root, Is.Null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EntityViewNeverWritesTransformPositionBackAndTagContainsOnlyCategory()
        {
            GeoSimConfig config = CreateConfig();
            _world = CreateWorld(config);
            var factory = new EntityFactory(_world, config);
            var position = new GeoCoordinate(0.01, 0.02, 75.0);
            EntityCreationResult created = factory.Create(
                new ThreatDefinition(new EntityDefinitionId("visual.threat"), ThreatKind.Ballistic, "threat.red"),
                position);
            var coordinates = new RenderCoordinateAdapter(
                new GeoReference(config.Geography.ReferenceOrigin),
                config.Rendering.MetersPerUnityUnit);
            _root = new GameObject("Entity Visual Test Root");
            _entityAdapter = new EntityVisualAdapter(
                coordinates,
                _root.transform,
                _world.Logger,
                config.Terrain.ContactLayerName,
                config.Terrain.VisualOnlyLayerName);

            Assert.That(_entityAdapter.Create(created.Entity), Is.True);
            Assert.That(_entityAdapter.TryGetRoot(created.Entity.Id, out GameObject view), Is.True);
            view.transform.position = new Vector3(100.0f, 200.0f, 300.0f);
            Assert.That(_entityAdapter.Synchronize(created.Entity), Is.True);
            Assert.That(_entityAdapter.TryGetRoot(created.Entity.Id, out view), Is.True);
            Assert.That(coordinates.TryToUnityPosition(position, out Vector3 expected), Is.True);
            Assert.That(view.transform.position, Is.EqualTo(expected));
            Assert.That(created.Entity.Position, Is.SameAs(position));

            SensorContactTag tag = view.GetComponent<SensorContactTag>();
            Assert.That(tag, Is.Not.Null);
            Assert.That(tag.Category, Is.EqualTo(ContactCategory.FictionalThreat));
            FieldInfo[] fields = typeof(SensorContactTag).GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            Assert.That(fields, Has.Length.EqualTo(1));
            Assert.That(fields[0].FieldType, Is.EqualTo(typeof(ContactCategory)));
            Assert.That(view.layer, Is.EqualTo(LayerMask.NameToLayer(config.Terrain.ContactLayerName)));
            foreach (Collider collider in view.GetComponentsInChildren<Collider>(true))
            {
                if (collider.gameObject != view)
                {
                    Assert.That(collider.enabled, Is.False);
                    Assert.That(collider.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer(config.Terrain.VisualOnlyLayerName)));
                }
            }

            EntityCreationResult interceptor = factory.Create(
                new InterceptorDefinition(new EntityDefinitionId("visual.interceptor"), "interceptor.cyan"),
                new GeoCoordinate(0.03, 0.04, 90.0));
            Assert.That(interceptor.Status, Is.EqualTo(EntityCreationStatus.Success));
            Assert.That(_entityAdapter.Create(interceptor.Entity), Is.True);
            Assert.That(_entityAdapter.TryGetRoot(interceptor.Entity.Id, out GameObject interceptorView), Is.True);
            Assert.That(view.transform.childCount, Is.EqualTo(1));
            Assert.That(interceptorView.transform.childCount, Is.EqualTo(2));
            Color threatColor = view.transform.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial.color;
            Color interceptorBodyColor = interceptorView.transform.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial.color;
            Color interceptorNoseColor = interceptorView.transform.GetChild(1).GetComponent<MeshRenderer>().sharedMaterial.color;
            Assert.That(threatColor, Is.Not.EqualTo(interceptorNoseColor));
            Assert.That(interceptorBodyColor, Is.Not.EqualTo(interceptorNoseColor));

            Assert.That(_entityAdapter.SetVisible(created.Entity.Id, false), Is.True);
            Assert.That(created.Entity.LifecycleState, Is.EqualTo(EntityLifecycleState.Active));
            Assert.That(_world.EntityRegistry.Contains(created.Entity.Id), Is.True);
            Assert.That(_entityAdapter.ReplacePresentation(created.Entity), Is.True);
            Assert.That(_entityAdapter.TryGetRoot(created.Entity.Id, out GameObject replacement), Is.True);
            Assert.That(replacement, Is.Not.SameAs(view));
            Assert.That(replacement.GetComponent<SphereCollider>().enabled, Is.False);
            Assert.That(_entityAdapter.SetVisible(created.Entity.Id, true), Is.True);
            Assert.That(_entityAdapter.Destroy(created.Entity.Id), Is.True);
            Assert.That(_entityAdapter.Destroy(created.Entity.Id), Is.False);
            Assert.That(created.Entity.LifecycleState, Is.EqualTo(EntityLifecycleState.Active));
            Assert.That(_world.EntityRegistry.Contains(created.Entity.Id), Is.True);

            _entityAdapter.Dispose();
            _entityAdapter.Dispose();
            _entityAdapter = new EntityVisualAdapter(
                coordinates,
                _root.transform,
                _world.Logger,
                config.Terrain.ContactLayerName,
                config.Terrain.VisualOnlyLayerName);
            Assert.That(_entityAdapter.Create(created.Entity), Is.True);
            Assert.That(created.Entity.Position, Is.SameAs(position));
            Assert.That(_world.EntityRegistry.Contains(created.Entity.Id), Is.True);
            yield return null;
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
            config.Terrain.GeneratedFeatureCount = 2;
            return new ConfigValidator(defaults).ValidateAndNormalize(config).NormalizedConfig;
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

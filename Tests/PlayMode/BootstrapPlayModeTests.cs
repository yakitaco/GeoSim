using System.Collections;
using System;
using System.IO;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Configuration;
using GeoSim.UnityAdapters.Bootstrap;
using GeoSim.UnityAdapters.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GeoSim.Tests.PlayMode
{
    /// <summary>
    /// Verifies Unity rendering projection and ownership cleanup.
    /// </summary>
    public sealed class BootstrapPlayModeTests
    {
        private GameObject _root;
        private GameObject _duplicateRoot;
        private GameObject _unrelatedObject;
        private GameObject _externalCameraObject;
        private GameObject _externalLightObject;
        private BootstrapSceneBuilder _sceneBuilder;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_sceneBuilder != null)
            {
                _sceneBuilder.Dispose();
                _sceneBuilder = null;
            }

            if (_root != null)
            {
                Object.Destroy(_root);
            }

            if (_duplicateRoot != null)
            {
                Object.Destroy(_duplicateRoot);
            }

            if (_unrelatedObject != null)
            {
                Object.Destroy(_unrelatedObject);
            }

            if (_externalCameraObject != null)
            {
                Object.Destroy(_externalCameraObject);
            }

            if (_externalLightObject != null)
            {
                Object.Destroy(_externalLightObject);
            }

            yield return null;
        }

        [Test]
        public void RenderAdapterUsesEastUpNorthAxesAndRejectsFloatOverflow()
        {
            var origin = new GeoCoordinate(0.0, 0.0, 0.0);
            var adapter = new RenderCoordinateAdapter(new GeoReference(origin), 1000.0);
            Assert.That(adapter.TryToUnityPosition(origin, out Vector3 unityOrigin), Is.True);
            Assert.That(unityOrigin, Is.EqualTo(Vector3.zero));

            var eastCoordinate = new GeoCoordinate(0.0, 0.001, 0.0);
            Assert.That(adapter.TryToUnityPosition(eastCoordinate, out Vector3 eastPosition), Is.True);
            Assert.That(eastPosition.x, Is.GreaterThan(0.1f));
            Assert.That(Mathf.Abs(eastPosition.z), Is.LessThan(1e-6f));

            var tooHigh = new GeoCoordinate(0.0, 0.0, 1e42);
            Assert.That(adapter.TryToUnityPosition(tooHigh, out Vector3 rejected), Is.False);
            Assert.That(rejected, Is.EqualTo(Vector3.zero));

            var displayObject = new GameObject("GeoSim Display Test");
            displayObject.transform.position = eastPosition;
            Assert.That(eastCoordinate.LongitudeDegrees, Is.EqualTo(0.001));
            Object.Destroy(displayObject);
        }

        [UnityTest]
        public IEnumerator SceneBuilderDestroysOwnedFloorButPreservesUnrelatedObjects()
        {
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            config.Rendering.CreateCameraIfMissing = false;
            config.Rendering.CreateDirectionalLightIfMissing = false;
            var logger = new SimulationLogger(
                new SimulationClock(config.Simulation),
                new TestLogSink(),
                SimulationLogLevel.Trace);
            _root = new GameObject("GeoSim Scene Builder Test Root");
            _unrelatedObject = new GameObject("Unrelated Scene Object");
            _externalCameraObject = new GameObject("Existing Scene Camera");
            _externalCameraObject.AddComponent<Camera>();
            _externalLightObject = new GameObject("Existing Scene Directional Light");
            _externalLightObject.AddComponent<Light>().type = LightType.Directional;
            int cameraCount = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Length;
            int directionalLightCount = CountDirectionalLights();
            _sceneBuilder = new BootstrapSceneBuilder(logger, config.Rendering);

            _sceneBuilder.Build(_root.transform);
            Assert.That(_root.GetComponentInChildren<MeshFilter>(true), Is.Not.Null);
            Assert.That(_unrelatedObject, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<Camera>(FindObjectsSortMode.None), Has.Length.EqualTo(cameraCount));
            Assert.That(CountDirectionalLights(), Is.EqualTo(directionalLightCount));
            Assert.That(_externalCameraObject.transform.parent, Is.Null);
            Assert.That(_externalLightObject.transform.parent, Is.Null);

            _sceneBuilder.Dispose();
            _sceneBuilder = null;
            yield return null;

            Assert.That(_root.GetComponentInChildren<MeshFilter>(true), Is.Null);
            Assert.That(_unrelatedObject, Is.Not.Null);
            Assert.That(_externalCameraObject, Is.Not.Null);
            Assert.That(_externalLightObject, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator SceneBuilderFailureCanBeRolledBackWithoutRemovingTheRoot()
        {
            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            config.Rendering.CreateCameraIfMissing = false;
            config.Rendering.CreateDirectionalLightIfMissing = false;
            config.Rendering.BootstrapFloorSizeMeters = double.MaxValue;
            var logger = new SimulationLogger(
                new SimulationClock(config.Simulation),
                new TestLogSink(),
                SimulationLogLevel.Trace);
            _root = new GameObject("GeoSim Rollback Test Root");
            _sceneBuilder = new BootstrapSceneBuilder(logger, config.Rendering);

            Assert.Throws<System.ArgumentOutOfRangeException>(() => _sceneBuilder.Build(_root.transform));
            _sceneBuilder.Dispose();
            _sceneBuilder = null;
            yield return null;

            Assert.That(_root, Is.Not.Null);
            Assert.That(_root.transform.childCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RuntimeInitializerStartsBootstrapAndDuplicateIsDisabled()
        {
            GeoSimBootstrap bootstrap = GeoSimBootstrap.ActiveInstance;
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.World, Is.Not.Null);
            Assert.That(bootstrap.World.State, Is.EqualTo(SimulationWorldState.Running));

            _duplicateRoot = new GameObject("GeoSim Duplicate Bootstrap Test");
            GeoSimBootstrap duplicate = _duplicateRoot.AddComponent<GeoSimBootstrap>();
            Assert.That(duplicate.enabled, Is.False);
            Assert.That(duplicate.World, Is.Null);
            Assert.That(GeoSimBootstrap.ActiveInstance, Is.SameAs(bootstrap));

            SimulationWorld world = bootstrap.World;
            Object.Destroy(_duplicateRoot);
            _duplicateRoot = null;
            _root = bootstrap.gameObject;
            Object.Destroy(_root);
            _root = null;
            yield return null;

            Assert.That(world.State, Is.EqualTo(SimulationWorldState.Disposed));
            Assert.That(GeoSimBootstrap.ActiveInstance, Is.Null);
        }

        [UnityTest]
        public IEnumerator PersistentConfigStorageAtomicallyReplacesAndCleansTemporaryFile()
        {
            string relativeDirectory = "GeoSim-Test-" + Guid.NewGuid().ToString("N");
            string absoluteDirectory = Path.Combine(Application.persistentDataPath, relativeDirectory);
            var storage = new UnityPersistentConfigStorage(relativeDirectory, "config.json");

            try
            {
                storage.WriteAtomically("{\"schemaVersion\":1}");
                Assert.That(storage.Exists(), Is.True);
                Assert.That(storage.ReadAllText(), Is.EqualTo("{\"schemaVersion\":1}"));
                Assert.That(File.Exists(Path.Combine(absoluteDirectory, "config.json.tmp")), Is.False);

                storage.WriteAtomically("{\"schemaVersion\":1,\"revision\":2}");
                Assert.That(storage.ReadAllText(), Is.EqualTo("{\"schemaVersion\":1,\"revision\":2}"));
                Assert.That(File.Exists(Path.Combine(absoluteDirectory, "config.json.tmp")), Is.False);
            }
            finally
            {
                if (Directory.Exists(absoluteDirectory))
                {
                    Directory.Delete(absoluteDirectory, true);
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator ConfigRepositoryCreatesAndReloadsPersistentDefaults()
        {
            string relativeDirectory = "GeoSim-Repository-Test-" + Guid.NewGuid().ToString("N");
            string absoluteDirectory = Path.Combine(Application.persistentDataPath, relativeDirectory);
            var defaults = new GeoSimDefaultConfig();
            var storage = new UnityPersistentConfigStorage(relativeDirectory, "config.json");
            var repository = new ConfigRepository(
                storage,
                new ConfigJsonCodec(defaults),
                new ConfigValidator(defaults),
                defaults,
                new ConfigMigration());

            try
            {
                ConfigLoadResult created = repository.LoadOrCreate();
                ConfigLoadResult reloaded = repository.LoadOrCreate();

                Assert.That(created.Status, Is.EqualTo(ConfigLoadStatus.CreatedFromDefaults));
                Assert.That(created.SaveSucceeded, Is.True);
                Assert.That(reloaded.Status, Is.EqualTo(ConfigLoadStatus.Loaded));
                Assert.That(reloaded.Config.General.MasterSeed, Is.EqualTo(created.Config.General.MasterSeed));
                Assert.That(reloaded.Config.Geography.ReferenceOrigin, Is.EqualTo(created.Config.Geography.ReferenceOrigin));
            }
            finally
            {
                if (Directory.Exists(absoluteDirectory))
                {
                    Directory.Delete(absoluteDirectory, true);
                }
            }

            yield return null;
        }

        private static int CountDirectionalLights()
        {
            int count = 0;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional)
                {
                    count++;
                }
            }

            return count;
        }

        private sealed class TestLogSink : ISimulationLogSink
        {
            public void Write(SimulationLogRecord record)
            {
            }
        }
    }
}

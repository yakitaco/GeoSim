using System.Collections;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Rendering;
using GeoSim.UnityAdapters.Sensors;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GeoSim.Tests.PlayMode
{
    public sealed class VirtualSensorPhysicsTests
    {
        private GameObject _root;
        private UnityPhysicsQueryAdapter _queryAdapter;
        private PhysicsQuerySettings _querySettings;
        private SensorId _sensorId;
        private SphereCollider _ownCollider;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GeoSimConfig config = new GeoSimDefaultConfig().CreateDefaults();
            config.Rendering.MetersPerUnityUnit = 1.0;
            _querySettings = new PhysicsQuerySettings(config.Terrain, config.Rendering);
            _sensorId = new SensorId("radar.test");
            _root = new GameObject("Sensor Physics Fixture");
            _ownCollider = CreateContact(
                "Own Facility",
                Vector3.zero,
                ContactCategory.Facility,
                false);
            var logger = new SimulationLogger(
                new SimulationClock(config.Simulation),
                new TestLogSink(),
                SimulationLogLevel.Trace);
            _queryAdapter = new UnityPhysicsQueryAdapter(
                new RenderCoordinateAdapter(new GeoReference(new GeoCoordinate(0.0, 0.0, 0.0)), 1.0),
                _querySettings,
                new[] { _ownCollider },
                logger,
                _sensorId);
            Physics.SyncTransforms();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_queryAdapter != null)
            {
                _queryAdapter.Dispose();
                _queryAdapter = null;
            }

            if (_root != null)
            {
                Object.Destroy(_root);
                _root = null;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator ContactQueryExcludesOwnColliderAndReturnsOnlyCoarseValues()
        {
            _ownCollider.transform.position = new Vector3(0.0f, 0.0f, 3.0f);
            CreateContact(
                "Fictional Contact",
                new Vector3(0.0f, 0.0f, 10.0f),
                ContactCategory.FictionalThreat,
                false);
            Physics.SyncTransforms();

            SensorQueryResult result = _queryAdapter.Query(CreateQuery());

            Assert.That(result.Status, Is.EqualTo(SensorQueryStatus.Contact));
            Assert.That(result.RawReturn.ContactCategory, Is.EqualTo(ObservationContactCategory.FictionalThreat));
            Assert.That(result.RawReturn.MeasuredRangeMeters, Is.EqualTo(9.5).Within(0.01));
            Assert.That(typeof(RawSensorReturn).GetProperties().Length, Is.EqualTo(6));
            yield return null;
        }

        [UnityTest]
        public IEnumerator TerrainFirstHitOccludesAndVisualLayerIsNotQueried()
        {
            GameObject terrain = new GameObject("Terrain Occluder");
            terrain.transform.SetParent(_root.transform);
            terrain.layer = _querySettings.TerrainLayer;
            BoxCollider terrainCollider = terrain.AddComponent<BoxCollider>();
            terrainCollider.size = new Vector3(4.0f, 4.0f, 1.0f);
            terrain.transform.position = new Vector3(0.0f, 0.0f, 5.0f);
            CreateContact(
                "Contact Behind Terrain",
                new Vector3(0.0f, 0.0f, 10.0f),
                ContactCategory.FictionalThreat,
                false);
            Physics.SyncTransforms();

            SensorQueryResult occluded = _queryAdapter.Query(CreateQuery());
            Assert.That(occluded.Status, Is.EqualTo(SensorQueryStatus.OccludedByTerrain));

            Object.Destroy(terrain);
            yield return null;
            GameObject visual = new GameObject("Visual Only");
            visual.transform.SetParent(_root.transform);
            visual.layer = _querySettings.VisualOnlyLayer;
            SphereCollider visualCollider = visual.AddComponent<SphereCollider>();
            visualCollider.radius = 1.0f;
            visual.transform.position = new Vector3(0.0f, 0.0f, 6.0f);
            Physics.SyncTransforms();

            SensorQueryResult noContact = _queryAdapter.Query(CreateQuery());
            Assert.That(noContact.Status, Is.EqualTo(SensorQueryStatus.Contact));
            Assert.That(noContact.RawReturn.ContactCategory, Is.EqualTo(ObservationContactCategory.FictionalThreat));
            Assert.That(_querySettings.LayerMask & (1 << _querySettings.VisualOnlyLayer), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TriggerContactsAreIgnoredAndTerrainMountBoundaryIsRejected()
        {
            CreateContact(
                "Trigger Contact",
                new Vector3(0.0f, 0.0f, 10.0f),
                ContactCategory.FictionalThreat,
                true);
            Physics.SyncTransforms();
            Assert.That(_queryAdapter.Query(CreateQuery()).Status, Is.EqualTo(SensorQueryStatus.NoContact));

            GameObject terrain = new GameObject("Terrain Boundary");
            terrain.transform.SetParent(_root.transform);
            terrain.layer = _querySettings.TerrainLayer;
            BoxCollider terrainCollider = terrain.AddComponent<BoxCollider>();
            terrainCollider.size = Vector3.one;
            Physics.SyncTransforms();
            Assert.Throws<System.InvalidOperationException>(
                () => _queryAdapter.ValidateMountOutsideTerrain(new GeoCoordinate(0.0, 0.0, 0.0)));
            yield return null;
        }

        private SphereCollider CreateContact(
            string objectName,
            Vector3 position,
            ContactCategory category,
            bool isTrigger)
        {
            var gameObject = new GameObject(objectName);
            gameObject.transform.SetParent(_root.transform);
            gameObject.layer = _querySettings.ContactLayer;
            gameObject.transform.position = position;
            SphereCollider collider = gameObject.AddComponent<SphereCollider>();
            collider.radius = 0.5f;
            collider.isTrigger = isTrigger;
            gameObject.AddComponent<SensorContactTag>().Category = category;
            return collider;
        }

        private SensorRayQuery CreateQuery()
        {
            return new SensorRayQuery(
                _sensorId,
                1,
                0,
                new GeoCoordinate(0.0, 0.0, 0.0),
                new SensorVector3(0.0, 0.0, 1.0),
                0.0,
                0.0,
                100.0);
        }

        private sealed class TestLogSink : ISimulationLogSink
        {
            public void Write(SimulationLogRecord record)
            {
            }
        }
    }
}

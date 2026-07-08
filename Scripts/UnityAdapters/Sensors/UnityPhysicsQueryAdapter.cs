using System;
using System.Collections.Generic;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Rendering;
using UnityEngine;

namespace GeoSim.UnityAdapters.Sensors
{
    /// <summary>Implements the scalar sensor query port at the Unity Physics boundary.</summary>
    public sealed class UnityPhysicsQueryAdapter : IPhysicsQueryPort, IDisposable
    {
        private readonly RenderCoordinateAdapter _coordinates;
        private readonly PhysicsQuerySettings _settings;
        private readonly HashSet<Collider> _excludedColliders;
        private readonly SimulationLogger _logger;
        private readonly SensorId _sensorId;
        private bool _disposed;

        /// <summary>Initializes a query adapter with only the owning Facility colliders excluded.</summary>
        public UnityPhysicsQueryAdapter(
            RenderCoordinateAdapter coordinates,
            PhysicsQuerySettings settings,
            IEnumerable<Collider> excludedColliders,
            SimulationLogger logger,
            SensorId sensorId)
        {
            _coordinates = coordinates ?? throw new ArgumentNullException(nameof(coordinates));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (excludedColliders == null)
            {
                throw new ArgumentNullException(nameof(excludedColliders));
            }

            _excludedColliders = new HashSet<Collider>();
            foreach (Collider collider in excludedColliders)
            {
                if (collider == null)
                {
                    throw new ArgumentException("The excluded collider set cannot contain null entries.", nameof(excludedColliders));
                }

                _excludedColliders.Add(collider);
            }

            if (_excludedColliders.Count == 0)
            {
                throw new ArgumentException("At least one owning Facility collider is required.", nameof(excludedColliders));
            }

            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            if (!sensorId.IsValid)
            {
                throw new ArgumentException("A valid sensor identifier is required.", nameof(sensorId));
            }

            _sensorId = sensorId;
        }

        /// <inheritdoc />
        public SensorQueryResult Query(SensorRayQuery query)
        {
            EnsureNotDisposed();
            if (query == null)
            {
                throw new ArgumentNullException(nameof(query));
            }

            if (query.SensorId != _sensorId)
            {
                throw new ArgumentException("The query belongs to another sensor.", nameof(query));
            }

            Vector3 origin;
            if (!_coordinates.TryToUnityPosition(query.Origin, out origin))
            {
                return SensorQueryResult.InvalidPose();
            }

            Vector3 direction = new Vector3(
                (float)query.DirectionEnu.X,
                (float)query.DirectionEnu.Y,
                (float)query.DirectionEnu.Z);
            if (!IsFinite(origin) || !IsFinite(direction) || direction.sqrMagnitude <= 0.0f)
            {
                return SensorQueryResult.InvalidPose();
            }

            direction.Normalize();
            double maxDistanceUnits = GeoUnitConverter.MetersToUnityUnits(
                query.MaxRangeMeters,
                _settings.MetersPerUnityUnit);
            if (double.IsNaN(maxDistanceUnits)
                || double.IsInfinity(maxDistanceUnits)
                || maxDistanceUnits <= 0.0
                || maxDistanceUnits > float.MaxValue)
            {
                return SensorQueryResult.InvalidPose();
            }

            try
            {
                RaycastHit[] hits = Physics.RaycastAll(
                    origin,
                    direction,
                    (float)maxDistanceUnits,
                    _settings.LayerMask,
                    QueryTriggerInteraction.Ignore);
                Array.Sort(hits, CompareHits);
                foreach (RaycastHit hit in hits)
                {
                    Collider collider = hit.collider;
                    if (collider == null || _excludedColliders.Contains(collider))
                    {
                        continue;
                    }

                    int hitLayer = collider.gameObject.layer;
                    if (hitLayer == _settings.TerrainLayer)
                    {
                        return SensorQueryResult.OccludedByTerrain();
                    }

                    if (hitLayer != _settings.ContactLayer)
                    {
                        continue;
                    }

                    SensorContactTag tag = collider.GetComponent<SensorContactTag>();
                    if (tag == null || !TryMapCategory(tag.Category, out ObservationContactCategory category))
                    {
                        _logger.Log(
                            SimulationLogLevel.Warning,
                            SimulationLogCategory.SensorError,
                            nameof(UnityPhysicsQueryAdapter),
                            "sensor.contact.unclassified",
                            "Sensor " + _sensorId + " ignored an unclassified contact collider.");
                        return SensorQueryResult.UnclassifiedContact();
                    }

                    double rangeMeters = GeoUnitConverter.UnityUnitsToMeters(
                        Vector3.Distance(origin, hit.point),
                        _settings.MetersPerUnityUnit);
                    if (double.IsNaN(rangeMeters)
                        || double.IsInfinity(rangeMeters)
                        || rangeMeters <= 0.0
                        || rangeMeters > query.MaxRangeMeters)
                    {
                        return SensorQueryResult.Faulted("InvalidMeasurement");
                    }

                    return SensorQueryResult.Contact(new RawSensorReturn(
                        query.SensorId,
                        query.TickIndex,
                        query.RayIndex,
                        rangeMeters,
                        category));
                }

                return SensorQueryResult.NoContact();
            }
            catch (Exception exception)
            {
                string errorCode = exception.GetType().Name;
                _logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.SensorError,
                    nameof(UnityPhysicsQueryAdapter),
                    "sensor.physics.query.failed",
                    "Sensor " + _sensorId + " Physics query failed with code " + errorCode + ".");
                return SensorQueryResult.Faulted(errorCode);
            }
        }

        /// <summary>Rejects an origin on or inside a Terrain collider before the world starts.</summary>
        /// <param name="origin">The configured Facility origin.</param>
        public void ValidateMountOutsideTerrain(GeoCoordinate origin)
        {
            EnsureNotDisposed();
            if (origin == null)
            {
                throw new ArgumentNullException(nameof(origin));
            }

            Vector3 position;
            if (!_coordinates.TryToUnityPosition(origin, out position))
            {
                throw new InvalidOperationException("The sensor origin cannot be represented in Unity coordinates.");
            }

            float toleranceUnits = (float)Math.Max(1e-6, 1e-5 / _settings.MetersPerUnityUnit);
            Collider[] overlaps = Physics.OverlapSphere(
                position,
                toleranceUnits,
                1 << _settings.TerrainLayer,
                QueryTriggerInteraction.Ignore);
            if (overlaps.Length > 0)
            {
                throw new InvalidOperationException("The sensor origin intersects or touches Terrain.");
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _excludedColliders.Clear();
            _disposed = true;
        }

        private int CompareHits(RaycastHit left, RaycastHit right)
        {
            int comparison = left.distance.CompareTo(right.distance);
            if (comparison != 0)
            {
                return comparison;
            }

            int leftLayer = GetLayerPriority(left.collider);
            int rightLayer = GetLayerPriority(right.collider);
            comparison = leftLayer.CompareTo(rightLayer);
            if (comparison != 0 || leftLayer != 1)
            {
                return comparison;
            }

            return GetCategoryPriority(left.collider).CompareTo(GetCategoryPriority(right.collider));
        }

        private static bool TryMapCategory(ContactCategory source, out ObservationContactCategory destination)
        {
            switch (source)
            {
                case ContactCategory.FictionalThreat:
                    destination = ObservationContactCategory.FictionalThreat;
                    return true;
                case ContactCategory.Facility:
                    destination = ObservationContactCategory.Facility;
                    return true;
                case ContactCategory.Other:
                    destination = ObservationContactCategory.Other;
                    return true;
                default:
                    destination = default(ObservationContactCategory);
                    return false;
            }
        }

        private int GetLayerPriority(Collider collider)
        {
            if (collider == null)
            {
                return int.MaxValue;
            }

            int layer = collider.gameObject.layer;
            return layer == _settings.TerrainLayer ? 0 : layer == _settings.ContactLayer ? 1 : 2;
        }

        private static int GetCategoryPriority(Collider collider)
        {
            SensorContactTag tag = collider == null ? null : collider.GetComponent<SensorContactTag>();
            if (tag == null)
            {
                return int.MaxValue;
            }

            return Enum.IsDefined(typeof(ContactCategory), tag.Category)
                ? (int)tag.Category
                : int.MaxValue;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityPhysicsQueryAdapter));
            }
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}

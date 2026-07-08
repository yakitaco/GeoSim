using System;
using System.Collections.Generic;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Geography;
using GeoSim.Visualization;
using UnityEngine;
using EntityId = GeoSim.Core.EntityId;

namespace GeoSim.UnityAdapters.Rendering
{
    /// <summary>Owns entity presentation roots and projects domain positions in one direction.</summary>
    public sealed class EntityVisualAdapter : IDisposable
    {
        private readonly RenderCoordinateAdapter _coordinates;
        private readonly Transform _visualRoot;
        private readonly SimulationLogger _logger;
        private readonly PrimitiveVisualFactory _factory;
        private readonly int _contactLayer;
        private readonly int _visualOnlyLayer;
        private readonly Dictionary<EntityId, VisualEntry> _entries = new Dictionary<EntityId, VisualEntry>();
        private bool _disposed;

        /// <summary>Creates an entity view owner with configured layer boundaries.</summary>
        public EntityVisualAdapter(
            RenderCoordinateAdapter coordinates,
            Transform visualRoot,
            SimulationLogger logger,
            string contactLayerName,
            string visualOnlyLayerName)
        {
            _coordinates = coordinates ?? throw new ArgumentNullException(nameof(coordinates));
            _visualRoot = visualRoot != null ? visualRoot : throw new ArgumentNullException(nameof(visualRoot));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _contactLayer = ResolveLayer(contactLayerName);
            _visualOnlyLayer = ResolveLayer(visualOnlyLayerName);
            _factory = new PrimitiveVisualFactory();
        }

        /// <summary>Gets the number of active entity view mappings.</summary>
        public int Count { get { return _entries.Count; } }

        /// <summary>Creates a presentation root for a domain entity without changing its state.</summary>
        /// <param name="entity">Domain entity to present.</param>
        /// <returns>True when a view was created.</returns>
        public bool Create(SimEntity entity)
        {
            EnsureNotDisposed();
            if (entity == null)
            {
                throw new ArgumentNullException(nameof(entity));
            }

            if (_entries.ContainsKey(entity.Id))
            {
                return false;
            }

            VisualEntry entry;
            if (!TryCreateEntry(entity, out entry))
            {
                return false;
            }

            _entries.Add(entity.Id, entry);
            return true;
        }

        /// <summary>Projects the latest domain position and lifecycle state onto an existing view.</summary>
        /// <param name="entity">Domain entity to synchronize.</param>
        /// <returns>True when a view exists or was removed for a terminal entity.</returns>
        public bool Synchronize(SimEntity entity)
        {
            EnsureNotDisposed();
            if (entity == null)
            {
                throw new ArgumentNullException(nameof(entity));
            }

            if (entity.LifecycleState == EntityLifecycleState.Removed)
            {
                return Destroy(entity.Id);
            }

            VisualEntry entry;
            if (!_entries.TryGetValue(entity.Id, out entry))
            {
                return false;
            }

            Vector3 position;
            if (!_coordinates.TryToUnityPosition(entity.Position, out position))
            {
                _logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.VisualizationError,
                    nameof(EntityVisualAdapter),
                    "P2.Visual.ProjectionFailed",
                    "Entity position cannot be represented in Unity coordinates for " + entity.Id + ".",
                    entity.Id);
                return false;
            }

            entry.Root.transform.position = position;
            entry.IsActive = entity.LifecycleState == EntityLifecycleState.Active;
            ApplyVisibility(entry, entry.RequestedVisible && entry.IsActive);
            return true;
        }

        /// <summary>Sets view visibility while retaining the domain entity and view mapping.</summary>
        /// <param name="entityId">Entity identifier whose view should be changed.</param>
        /// <param name="visible">Whether the presentation should be visible.</param>
        /// <returns>True when a view mapping exists.</returns>
        public bool SetVisible(EntityId entityId, bool visible)
        {
            EnsureNotDisposed();
            VisualEntry entry;
            if (!_entries.TryGetValue(entityId, out entry))
            {
                return false;
            }

            entry.RequestedVisible = visible;
            ApplyVisibility(entry, visible && entry.IsActive);
            return true;
        }

        /// <summary>Attempts to retrieve the presentation root for one entity identifier.</summary>
        /// <param name="entityId">Entity identifier to look up.</param>
        /// <param name="root">Receives the root GameObject when found; otherwise null.</param>
        /// <returns>True when the view mapping exists.</returns>
        public bool TryGetRoot(EntityId entityId, out GameObject root)
        {
            EnsureNotDisposed();
            VisualEntry entry;
            if (_entries.TryGetValue(entityId, out entry))
            {
                root = entry.Root;
                return true;
            }

            root = null;
            return false;
        }

        /// <summary>Attempts to retrieve the contact collider owned by one entity presentation.</summary>
        /// <param name="entityId">Entity identifier whose collider should be retrieved.</param>
        /// <param name="collider">Receives the contact collider when found; otherwise null.</param>
        /// <returns>True when the presentation has a contact collider.</returns>
        public bool TryGetContactCollider(EntityId entityId, out Collider collider)
        {
            EnsureNotDisposed();
            VisualEntry entry;
            if (_entries.TryGetValue(entityId, out entry))
            {
                collider = entry.ContactCollider;
                return collider != null;
            }

            collider = null;
            return false;
        }

        /// <summary>Replaces a view only after a complete replacement has been created successfully.</summary>
        public bool ReplacePresentation(SimEntity entity)
        {
            EnsureNotDisposed();
            if (entity == null)
            {
                throw new ArgumentNullException(nameof(entity));
            }

            VisualEntry oldEntry;
            if (!_entries.TryGetValue(entity.Id, out oldEntry))
            {
                return Create(entity);
            }

            VisualEntry replacement;
            if (!TryCreateEntry(entity, out replacement))
            {
                return false;
            }

            replacement.RequestedVisible = oldEntry.RequestedVisible;
            replacement.IsActive = entity.LifecycleState == EntityLifecycleState.Active;
            ApplyVisibility(replacement, replacement.RequestedVisible && replacement.IsActive);
            _entries[entity.Id] = replacement;
            UnityEngine.Object.Destroy(oldEntry.Root);
            _logger.Log(
                SimulationLogLevel.Information,
                SimulationLogCategory.VisualizationError,
                nameof(EntityVisualAdapter),
                "P2.Visual.Replaced",
                "Entity view replaced for " + entity.Id + ".");
            return true;
        }

        /// <summary>Destroys one owned view; repeated calls are safe.</summary>
        public bool Destroy(EntityId entityId)
        {
            EnsureNotDisposed();
            VisualEntry entry;
            if (!_entries.TryGetValue(entityId, out entry))
            {
                return false;
            }

            _entries.Remove(entityId);
            UnityEngine.Object.Destroy(entry.Root);
            _logger.Log(
                SimulationLogLevel.Information,
                SimulationLogCategory.VisualizationError,
                nameof(EntityVisualAdapter),
                "P2.Visual.Destroyed",
                "Entity view destroyed for " + entityId + ".");
            return true;
        }

        /// <summary>Destroys all owned views and shared materials.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            foreach (VisualEntry entry in _entries.Values)
            {
                if (entry.Root != null)
                {
                    UnityEngine.Object.Destroy(entry.Root);
                }
            }

            _entries.Clear();
            _factory.Dispose();
            _disposed = true;
        }

        private bool TryCreateEntry(SimEntity entity, out VisualEntry entry)
        {
            entry = null;
            Vector3 position;
            if (!_coordinates.TryToUnityPosition(entity.Position, out position))
            {
                LogCreateFailure(entity.Id, null);
                return false;
            }

            GameObject root = null;
            try
            {
                var snapshot = new EntityVisualSnapshot(
                    entity.Id,
                    entity.Kind,
                    entity.Position,
                    entity.LifecycleState,
                    entity.DisplayKey,
                    entity.DisplayScale,
                    entity is FacilityEntity ? ((FacilityEntity)entity).HeadingDegrees : 0.0);
                root = _factory.Create(snapshot, _visualRoot);
                root.transform.position = position;
                root.transform.rotation = Quaternion.Euler(0.0f, (float)snapshot.HeadingDegrees, 0.0f);
                root.layer = _contactLayer;
                SphereCollider contactCollider = root.AddComponent<SphereCollider>();
                contactCollider.radius = (float)(entity.DisplayScale * 0.75);
                SensorContactTag contactTag = root.AddComponent<SensorContactTag>();
                contactTag.Category = entity is ThreatEntity
                    ? ContactCategory.FictionalThreat
                    : entity is FacilityEntity ? ContactCategory.Facility : ContactCategory.Other;
                SetChildLayers(root.transform, _visualOnlyLayer);
                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                entry = new VisualEntry(root, contactCollider, renderers);
                entry.IsActive = entity.LifecycleState == EntityLifecycleState.Active;
                ApplyVisibility(entry, entry.IsActive);
                _logger.Log(
                    SimulationLogLevel.Information,
                    SimulationLogCategory.VisualizationError,
                    nameof(EntityVisualAdapter),
                    "P2.Visual.Created",
                    "Entity view created for " + entity.Id + ".");
                return true;
            }
            catch (Exception exception)
            {
                if (root != null)
                {
                    UnityEngine.Object.Destroy(root);
                }

                LogCreateFailure(entity.Id, exception);
                return false;
            }
        }

        private void LogCreateFailure(EntityId entityId, Exception exception)
        {
            _logger.Log(
                SimulationLogLevel.Error,
                SimulationLogCategory.VisualizationError,
                nameof(EntityVisualAdapter),
                "P2.Visual.CreateFailed",
                "Entity view creation failed for " + entityId + ".",
                entityId,
                exception: exception);
        }

        private static void SetChildLayers(Transform root, int layer)
        {
            for (int index = 0; index < root.childCount; index++)
            {
                Transform child = root.GetChild(index);
                child.gameObject.layer = layer;
                SetChildLayers(child, layer);
            }
        }

        private static void ApplyVisibility(VisualEntry entry, bool visible)
        {
            entry.ContactCollider.enabled = visible;
            for (int index = 0; index < entry.Renderers.Length; index++)
            {
                entry.Renderers[index].enabled = visible;
            }
        }

        private static int ResolveLayer(string layerName)
        {
            if (string.IsNullOrWhiteSpace(layerName))
            {
                throw new ArgumentException("A layer name is required.", nameof(layerName));
            }

            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                throw new InvalidOperationException("The configured Unity layer does not exist: " + layerName);
            }

            return layer;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(EntityVisualAdapter));
            }
        }

        private sealed class VisualEntry
        {
            public VisualEntry(GameObject root, SphereCollider contactCollider, Renderer[] renderers)
            {
                Root = root;
                ContactCollider = contactCollider;
                Renderers = renderers;
                RequestedVisible = true;
            }

            public GameObject Root { get; }
            public SphereCollider ContactCollider { get; }
            public Renderer[] Renderers { get; }
            public bool RequestedVisible { get; set; }
            public bool IsActive { get; set; }
        }
    }
}

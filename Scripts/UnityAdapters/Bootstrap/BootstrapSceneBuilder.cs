using System;
using GeoSim.Configuration;
using GeoSim.Core;
using UnityEngine;

namespace GeoSim.UnityAdapters.Bootstrap
{
    /// <summary>
    /// Reuses eligible scene objects and owns only generated display resources.
    /// </summary>
    internal sealed class BootstrapSceneBuilder : IDisposable
    {
        private readonly SimulationLogger _logger;
        private readonly RenderingConfig _config;
        private GameObject _ownedRoot;
        private BootstrapFloorBuilder _floorBuilder;
        private bool _disposed;

        public BootstrapSceneBuilder(SimulationLogger logger, RenderingConfig config)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public Transform VisualRoot
        {
            get { return _ownedRoot != null ? _ownedRoot.transform : null; }
        }

        public void Build(Transform bootstrapRoot)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(BootstrapSceneBuilder));
            }

            if (bootstrapRoot == null)
            {
                throw new ArgumentNullException(nameof(bootstrapRoot));
            }

            EnsureOwnedRoot(bootstrapRoot);
            CameraBootstrap.EnsureCamera(_config.CreateCameraIfMissing, _logger, _ownedRoot.transform);
            LightingBootstrap.EnsureDirectionalLight(_config.CreateDirectionalLightIfMissing, _logger, _ownedRoot.transform);

            if (_config.CreateBootstrapFloor)
            {
                _floorBuilder = new BootstrapFloorBuilder(_config);
                _floorBuilder.Create(_ownedRoot.transform);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_floorBuilder != null)
            {
                _floorBuilder.Dispose();
                _floorBuilder = null;
            }

            if (_ownedRoot != null)
            {
                UnityEngine.Object.Destroy(_ownedRoot);
                _ownedRoot = null;
            }
        }

        private void EnsureOwnedRoot(Transform bootstrapRoot)
        {
            for (int index = 0; index < bootstrapRoot.childCount; index++)
            {
                Transform child = bootstrapRoot.GetChild(index);
                if (child.GetComponent<GeoSimVisualOwnershipMarker>() != null)
                {
                    _ownedRoot = child.gameObject;
                    return;
                }
            }

            _ownedRoot = new GameObject("GeoSim Bootstrap Visuals");
            _ownedRoot.transform.SetParent(bootstrapRoot, false);
            _ownedRoot.AddComponent<GeoSimVisualOwnershipMarker>();
        }
    }

    internal sealed class GeoSimVisualOwnershipMarker : MonoBehaviour
    {
    }
}

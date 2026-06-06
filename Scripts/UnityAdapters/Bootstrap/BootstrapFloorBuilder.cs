using System;
using GeoSim.Configuration;
using GeoSim.Geography;
using UnityEngine;

namespace GeoSim.UnityAdapters.Bootstrap
{
    /// <summary>
    /// Creates and releases a non-authoritative bootstrap-only floor mesh.
    /// </summary>
    internal sealed class BootstrapFloorBuilder : IDisposable
    {
        private readonly RenderingConfig _config;
        private GameObject _floorObject;
        private Mesh _mesh;
        private Material _material;

        public BootstrapFloorBuilder(RenderingConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public void Create(Transform parent)
        {
            if (parent == null)
            {
                throw new ArgumentNullException(nameof(parent));
            }

            double sizeInUnityUnits = GeoUnitConverter.MetersToUnityUnits(
                _config.BootstrapFloorSizeMeters,
                _config.MetersPerUnityUnit);
            if (sizeInUnityUnits > float.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(_config), "Bootstrap floor is outside the Unity float range.");
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new InvalidOperationException("The configured URP floor shader could not be found.");
            }

            _floorObject = new GameObject("GeoSim Bootstrap Floor");
            _floorObject.transform.SetParent(parent, false);
            _mesh = CreateMesh((float)sizeInUnityUnits);
            var filter = _floorObject.AddComponent<MeshFilter>();
            filter.sharedMesh = _mesh;
            var renderer = _floorObject.AddComponent<MeshRenderer>();
            _material = new Material(shader);
            renderer.sharedMaterial = _material;
        }

        public void Dispose()
        {
            if (_floorObject != null)
            {
                UnityEngine.Object.Destroy(_floorObject);
                _floorObject = null;
            }

            if (_mesh != null)
            {
                UnityEngine.Object.Destroy(_mesh);
                _mesh = null;
            }

            if (_material != null)
            {
                UnityEngine.Object.Destroy(_material);
                _material = null;
            }
        }

        private static Mesh CreateMesh(float size)
        {
            float halfSize = size * 0.5f;
            var mesh = new Mesh
            {
                name = "GeoSim Bootstrap Floor Mesh",
                vertices = new[]
                {
                    new Vector3(-halfSize, 0f, -halfSize),
                    new Vector3(-halfSize, 0f, halfSize),
                    new Vector3(halfSize, 0f, halfSize),
                    new Vector3(halfSize, 0f, -halfSize)
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}

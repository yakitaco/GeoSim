using System;
using System.Collections.Generic;
using GeoSim.Domain.Entities;
using UnityEngine;

namespace GeoSim.Visualization
{
    /// <summary>Creates fictional built-in primitive silhouettes with shared palette materials.</summary>
    public sealed class PrimitiveVisualFactory : IDisposable
    {
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
        private readonly Shader _shader;
        private bool _disposed;

        /// <summary>Initializes a primitive factory using the built-in render pipeline shader.</summary>
        public PrimitiveVisualFactory()
        {
            _shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (_shader == null)
            {
                throw new InvalidOperationException("A supported Unity lit shader is unavailable.");
            }
        }

        /// <summary>Creates one entity root and its type-specific primitive children.</summary>
        /// <param name="snapshot">Read-only presentation snapshot.</param>
        /// <param name="parent">Visualization root.</param>
        /// <returns>The owned root GameObject.</returns>
        public GameObject Create(EntityVisualSnapshot snapshot, Transform parent)
        {
            EnsureNotDisposed();
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (parent == null)
            {
                throw new ArgumentNullException(nameof(parent));
            }

            var root = new GameObject("GeoSim Entity " + snapshot.Id);
            root.transform.SetParent(parent, false);
            root.transform.localRotation = Quaternion.Euler(0.0f, (float)snapshot.HeadingDegrees, 0.0f);
            float scale = (float)snapshot.DisplayScale;
            try
            {
                AddSilhouette(root.transform, snapshot.Kind, scale);
                return root;
            }
            catch
            {
                UnityEngine.Object.Destroy(root);
                throw;
            }
        }

        /// <summary>Gets the palette color associated with an entity category.</summary>
        /// <param name="kind">Entity category.</param>
        /// <returns>Fictional display color.</returns>
        public Color GetColor(EntityKind kind)
        {
            return VisualStyleConfig.GetEntityColor(kind);
        }

        /// <summary>Destroys materials owned by this factory.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (Material material in _materials.Values)
            {
                if (material != null)
                {
                    UnityEngine.Object.Destroy(material);
                }
            }

            _materials.Clear();
        }

        private void AddSilhouette(Transform root, EntityKind kind, float scale)
        {
            switch (kind)
            {
                case EntityKind.BallisticThreat:
                    AddPrimitive(PrimitiveType.Capsule, root, Vector3.zero, new Vector3(scale * 0.28f, scale * 0.32f, scale), GetColor(kind));
                    break;
                case EntityKind.Interceptor:
                    AddPrimitive(PrimitiveType.Cylinder, root, new Vector3(0.0f, -scale * 0.08f, 0.0f), new Vector3(scale * 0.24f, scale * 0.34f, scale * 0.24f), VisualStyleConfig.InterceptorBodyColor);
                    AddPrimitive(PrimitiveType.Sphere, root, new Vector3(0.0f, scale * 0.36f, 0.0f), new Vector3(scale * 0.22f, scale * 0.24f, scale * 0.22f), GetColor(kind));
                    break;
                case EntityKind.RadarFacility:
                    AddPrimitive(PrimitiveType.Cube, root, new Vector3(0.0f, scale * 0.18f, 0.0f), new Vector3(scale * 1.4f, scale * 0.36f, scale * 1.1f), GetColor(kind));
                    AddPrimitive(PrimitiveType.Cylinder, root, new Vector3(0.0f, scale * 0.53f, 0.0f), new Vector3(scale * 0.07f, scale * 0.33f, scale * 0.07f), GetColor(kind));
                    AddRing(root, scale, GetColor(kind));
                    break;
                case EntityKind.CommandCenterFacility:
                    AddPrimitive(PrimitiveType.Cube, root, new Vector3(0.0f, scale * 0.24f, 0.0f), new Vector3(scale * 1.7f, scale * 0.48f, scale * 1.35f), GetColor(kind));
                    AddPrimitive(PrimitiveType.Cylinder, root, new Vector3(0.0f, scale * 0.72f, 0.0f), new Vector3(scale * 0.16f, scale * 0.48f, scale * 0.16f), GetColor(kind));
                    break;
                case EntityKind.LauncherFacility:
                    AddPrimitive(PrimitiveType.Cube, root, new Vector3(0.0f, scale * 0.2f, 0.0f), new Vector3(scale * 1.3f, scale * 0.4f, scale * 1.0f), GetColor(kind));
                    AddTube(root, new Vector3(-scale * 0.28f, scale * 0.72f, 0.0f), scale, GetColor(kind));
                    AddTube(root, new Vector3(0.0f, scale * 0.72f, 0.0f), scale, GetColor(kind));
                    AddTube(root, new Vector3(scale * 0.28f, scale * 0.72f, 0.0f), scale, GetColor(kind));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private GameObject AddPrimitive(
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            GameObject primitive = GameObject.CreatePrimitive(primitiveType);
            primitive.name = "GeoSim Primitive Visual";
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = localPosition;
            primitive.transform.localScale = localScale;
            Collider collider = primitive.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                UnityEngine.Object.Destroy(collider);
            }

            MeshRenderer renderer = primitive.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(color);
            return primitive;
        }

        private void AddRing(Transform root, float scale, Color color)
        {
            const int segments = 8;
            float radius = scale * 0.36f;
            float segmentLength = 2.0f * Mathf.PI * radius / segments * 0.78f;
            for (int index = 0; index < segments; index++)
            {
                float angle = 2.0f * Mathf.PI * index / segments;
                var radial = new Vector3(Mathf.Sin(angle), 0.0f, Mathf.Cos(angle));
                var tangent = new Vector3(Mathf.Cos(angle), 0.0f, -Mathf.Sin(angle));
                GameObject segment = AddPrimitive(
                    PrimitiveType.Cylinder,
                    root,
                    new Vector3(radial.x * radius, scale * 0.88f, radial.z * radius),
                    new Vector3(scale * 0.045f, segmentLength * 0.5f, scale * 0.045f),
                    color);
                segment.transform.localRotation = Quaternion.FromToRotation(Vector3.up, tangent);
            }
        }

        private void AddTube(Transform root, Vector3 position, float scale, Color color)
        {
            GameObject tube = AddPrimitive(
                PrimitiveType.Cylinder,
                root,
                position,
                new Vector3(scale * 0.12f, scale * 0.48f, scale * 0.12f),
                color);
            tube.transform.localRotation = Quaternion.Euler(12.0f, 0.0f, 0.0f);
        }

        private Material GetMaterial(Color color)
        {
            Material material;
            if (_materials.TryGetValue(color, out material))
            {
                return material;
            }

            material = new Material(_shader)
            {
                name = "GeoSim Palette Material " + _materials.Count,
                color = color
            };
            _materials.Add(color, material);
            return material;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(PrimitiveVisualFactory));
            }
        }
    }
}

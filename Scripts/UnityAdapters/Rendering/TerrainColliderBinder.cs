using System;
using UnityEngine;

namespace GeoSim.UnityAdapters.Rendering
{
    /// <summary>Binds the terrain mesh to a collider on its configured physics layer.</summary>
    public sealed class TerrainColliderBinder
    {
        /// <summary>Creates a MeshCollider that references the renderer's exact mesh.</summary>
        /// <param name="terrainRoot">Terrain GameObject owning the renderer and collider.</param>
        /// <param name="mesh">Mesh assigned to the renderer.</param>
        /// <param name="layerName">Configured terrain collision layer.</param>
        /// <returns>The configured MeshCollider.</returns>
        public MeshCollider Bind(GameObject terrainRoot, Mesh mesh, string layerName)
        {
            if (terrainRoot == null)
            {
                throw new ArgumentNullException(nameof(terrainRoot));
            }

            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            if (string.IsNullOrWhiteSpace(layerName))
            {
                throw new ArgumentException("A terrain layer name is required.", nameof(layerName));
            }

            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                throw new InvalidOperationException("The configured terrain layer does not exist: " + layerName);
            }

            MeshFilter filter = terrainRoot.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh != mesh)
            {
                throw new InvalidOperationException("The terrain renderer and collider must use the same mesh.");
            }

            terrainRoot.layer = layer;
            MeshCollider collider = terrainRoot.GetComponent<MeshCollider>();
            if (collider == null)
            {
                collider = terrainRoot.AddComponent<MeshCollider>();
            }

            collider.sharedMesh = null;
            collider.sharedMesh = mesh;
            return collider;
        }
    }
}

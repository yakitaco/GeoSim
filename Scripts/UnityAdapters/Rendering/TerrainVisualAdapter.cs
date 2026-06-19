using System;
using GeoSim.Core;
using GeoSim.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace GeoSim.UnityAdapters.Rendering
{
    /// <summary>Builds and owns the terrain render mesh for one immutable height field.</summary>
    public sealed class TerrainVisualAdapter : IDisposable
    {
        private readonly SimulationLogger _logger;
        private GameObject _root;
        private Mesh _mesh;
        private Material _material;
        private bool _disposed;

        /// <summary>Initializes an adapter with its diagnostic logger.</summary>
        public TerrainVisualAdapter(SimulationLogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>Gets the generated terrain root, or null before a successful build.</summary>
        public GameObject Root { get { return _root; } }
        /// <summary>Gets the mesh shared by the terrain renderer and collider.</summary>
        public Mesh Mesh { get { return _mesh; } }

        /// <summary>Creates a mesh from field samples using the shared SW-to-NE triangle convention.</summary>
        public bool Create(
            TerrainHeightField field,
            RenderCoordinateAdapter coordinates,
            Transform parent,
            string colliderLayerName)
        {
            EnsureNotDisposed();
            if (field == null)
            {
                throw new ArgumentNullException(nameof(field));
            }

            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates));
            }

            if (parent == null)
            {
                throw new ArgumentNullException(nameof(parent));
            }

            if (_root != null)
            {
                throw new InvalidOperationException("A terrain view already exists.");
            }

            GameObject root = null;
            Mesh mesh = null;
            Material material = null;
            try
            {
                mesh = BuildMesh(field, coordinates, parent);
                root = new GameObject("GeoSim Terrain " + field.Revision);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = root.AddComponent<MeshRenderer>();
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null)
                {
                    throw new InvalidOperationException("A supported Unity lit shader is unavailable.");
                }

                material = new Material(shader)
                {
                    name = "GeoSim Terrain Material",
                    color = new Color(0.30f, 0.43f, 0.27f)
                };
                renderer.sharedMaterial = material;
                if (!string.IsNullOrWhiteSpace(colliderLayerName))
                {
                    new TerrainColliderBinder().Bind(root, mesh, colliderLayerName);
                }

                _root = root;
                _mesh = mesh;
                _material = material;
                _logger.Log(
                    SimulationLogLevel.Information,
                    SimulationLogCategory.InitializationError,
                    nameof(TerrainVisualAdapter),
                    "P2.Terrain.MeshBuilt",
                    "Terrain mesh built for revision " + field.Revision + ".");
                return true;
            }
            catch (Exception exception)
            {
                if (root != null)
                {
                    UnityEngine.Object.Destroy(root);
                }

                if (mesh != null)
                {
                    UnityEngine.Object.Destroy(mesh);
                }

                if (material != null)
                {
                    UnityEngine.Object.Destroy(material);
                }

                _logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.VisualizationError,
                    nameof(TerrainVisualAdapter),
                    "P2.Terrain.MeshBuildFailed",
                    "Terrain visual creation failed.",
                    exception: exception);
                return false;
            }
        }

        /// <summary>Destroys the terrain root, mesh, and material owned by this adapter.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
                _root = null;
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

        private static Mesh BuildMesh(TerrainHeightField field, RenderCoordinateAdapter coordinates, Transform parent)
        {
            TerrainGridSpec grid = field.Grid;
            int vertexCount = checked(grid.SamplesEast * grid.SamplesNorth);
            var vertices = new Vector3[vertexCount];
            for (int north = 0; north < grid.SamplesNorth; north++)
            {
                for (int east = 0; east < grid.SamplesEast; east++)
                {
                    int index = north * grid.SamplesEast + east;
                    var coordinate = grid.GetCoordinate(east, north, field.GetHeight(east, north));
                    if (!coordinates.TryToUnityPosition(coordinate, out Vector3 worldPosition))
                    {
                        throw new ArithmeticException("A terrain vertex cannot be represented in Unity coordinates.");
                    }

                    vertices[index] = parent.InverseTransformPoint(worldPosition);
                }
            }

            int cellCount = checked((grid.SamplesEast - 1) * (grid.SamplesNorth - 1));
            var triangles = new int[checked(cellCount * 6)];
            int triangleIndex = 0;
            for (int north = 0; north < grid.SamplesNorth - 1; north++)
            {
                for (int east = 0; east < grid.SamplesEast - 1; east++)
                {
                    int southwest = north * grid.SamplesEast + east;
                    int southeast = southwest + 1;
                    int northwest = southwest + grid.SamplesEast;
                    int northeast = northwest + 1;
                    triangles[triangleIndex++] = southwest;
                    triangles[triangleIndex++] = northwest;
                    triangles[triangleIndex++] = northeast;
                    triangles[triangleIndex++] = southwest;
                    triangles[triangleIndex++] = northeast;
                    triangles[triangleIndex++] = southeast;
                }
            }

            var mesh = new Mesh
            {
                name = "GeoSim Terrain HeightField Mesh",
                indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = vertices,
                triangles = triangles
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TerrainVisualAdapter));
            }
        }
    }
}

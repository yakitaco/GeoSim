using System;
using GeoSim.Configuration;
using UnityEngine;

namespace GeoSim.UnityAdapters.Sensors
{
    /// <summary>Resolves the explicit Physics layers and unit scale used by sensor queries.</summary>
    public sealed class PhysicsQuerySettings
    {
        /// <summary>Initializes the approved terrain/contact query mask.</summary>
        public PhysicsQuerySettings(TerrainConfig terrain, RenderingConfig rendering)
        {
            if (terrain == null)
            {
                throw new ArgumentNullException(nameof(terrain));
            }

            if (rendering == null)
            {
                throw new ArgumentNullException(nameof(rendering));
            }

            TerrainLayer = ResolveLayer(terrain.ColliderLayerName);
            ContactLayer = ResolveLayer(terrain.ContactLayerName);
            VisualOnlyLayer = ResolveLayer(terrain.VisualOnlyLayerName);
            if (TerrainLayer == ContactLayer
                || TerrainLayer == VisualOnlyLayer
                || ContactLayer == VisualOnlyLayer)
            {
                throw new InvalidOperationException("Sensor Physics layers must be distinct.");
            }

            if (double.IsNaN(rendering.MetersPerUnityUnit)
                || double.IsInfinity(rendering.MetersPerUnityUnit)
                || rendering.MetersPerUnityUnit <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(rendering));
            }

            MetersPerUnityUnit = rendering.MetersPerUnityUnit;
            LayerMask = (1 << TerrainLayer) | (1 << ContactLayer);
        }

        /// <summary>Gets the Terrain layer index.</summary>
        public int TerrainLayer { get; }
        /// <summary>Gets the eligible contact layer index.</summary>
        public int ContactLayer { get; }
        /// <summary>Gets the visual-only layer index excluded from queries.</summary>
        public int VisualOnlyLayer { get; }
        /// <summary>Gets the explicitly selected query mask.</summary>
        public int LayerMask { get; }
        /// <summary>Gets meters represented by one Unity unit.</summary>
        public double MetersPerUnityUnit { get; }

        private static int ResolveLayer(string layerName)
        {
            if (string.IsNullOrWhiteSpace(layerName))
            {
                throw new ArgumentException("A Physics layer name is required.", nameof(layerName));
            }

            int layer = UnityEngine.LayerMask.NameToLayer(layerName);
            if (layer < 0 || layer > 31)
            {
                throw new InvalidOperationException("Required Physics layer is unavailable: " + layerName + ".");
            }

            return layer;
        }
    }
}

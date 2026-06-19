using System.Collections.Generic;
using GeoSim.Geography;

namespace GeoSim.Configuration
{
    /// <summary>Contains deterministic terrain generation and collider settings.</summary>
    public sealed class TerrainConfig
    {
        /// <summary>Gets or sets whether terrain generation is enabled.</summary>
        public bool Enabled { get; set; }

        /// <summary>Gets or sets the WGS84 center and base ellipsoidal height.</summary>
        public GeoCoordinate Center { get; set; }

        /// <summary>Gets or sets the east-west terrain width in meters.</summary>
        public double WidthMeters { get; set; }

        /// <summary>Gets or sets the north-south terrain depth in meters.</summary>
        public double DepthMeters { get; set; }

        /// <summary>Gets or sets the east-west sample count.</summary>
        public int SamplesEast { get; set; }

        /// <summary>Gets or sets the north-south sample count.</summary>
        public int SamplesNorth { get; set; }

        /// <summary>Gets or sets the offset from the center ellipsoidal height in meters.</summary>
        public double BaseHeightOffsetMeters { get; set; }

        /// <summary>Gets or sets explicitly ordered height features.</summary>
        public List<TerrainFeatureDefinition> Features { get; set; }

        /// <summary>Gets or sets the number of generated features when no explicit features are supplied.</summary>
        public int GeneratedFeatureCount { get; set; }

        /// <summary>Gets or sets the minimum generated feature radius in meters.</summary>
        public double MinimumFeatureRadiusMeters { get; set; }

        /// <summary>Gets or sets the maximum generated feature radius in meters.</summary>
        public double MaximumFeatureRadiusMeters { get; set; }

        /// <summary>Gets or sets the minimum generated feature amplitude in meters.</summary>
        public double MinimumFeatureAmplitudeMeters { get; set; }

        /// <summary>Gets or sets the maximum generated feature amplitude in meters.</summary>
        public double MaximumFeatureAmplitudeMeters { get; set; }

        /// <summary>Gets or sets the minimum generated feature shape exponent.</summary>
        public double MinimumShapeExponent { get; set; }

        /// <summary>Gets or sets the maximum generated feature shape exponent.</summary>
        public double MaximumShapeExponent { get; set; }

        /// <summary>Gets or sets whether a terrain MeshCollider is created.</summary>
        public bool ColliderEnabled { get; set; }

        /// <summary>Gets or sets the Unity layer name for terrain colliders.</summary>
        public string ColliderLayerName { get; set; }

        /// <summary>Gets or sets the Unity layer name for entity contact colliders.</summary>
        public string ContactLayerName { get; set; }

        /// <summary>Gets or sets the Unity layer name for visual-only objects.</summary>
        public string VisualOnlyLayerName { get; set; }

        internal TerrainConfig Copy()
        {
            var features = new List<TerrainFeatureDefinition>();
            if (Features != null)
            {
                foreach (TerrainFeatureDefinition feature in Features)
                {
                    features.Add(feature == null ? null : feature.Copy());
                }
            }

            return new TerrainConfig
            {
                Enabled = Enabled,
                Center = Center,
                WidthMeters = WidthMeters,
                DepthMeters = DepthMeters,
                SamplesEast = SamplesEast,
                SamplesNorth = SamplesNorth,
                BaseHeightOffsetMeters = BaseHeightOffsetMeters,
                Features = features,
                GeneratedFeatureCount = GeneratedFeatureCount,
                MinimumFeatureRadiusMeters = MinimumFeatureRadiusMeters,
                MaximumFeatureRadiusMeters = MaximumFeatureRadiusMeters,
                MinimumFeatureAmplitudeMeters = MinimumFeatureAmplitudeMeters,
                MaximumFeatureAmplitudeMeters = MaximumFeatureAmplitudeMeters,
                MinimumShapeExponent = MinimumShapeExponent,
                MaximumShapeExponent = MaximumShapeExponent,
                ColliderEnabled = ColliderEnabled,
                ColliderLayerName = ColliderLayerName,
                ContactLayerName = ContactLayerName,
                VisualOnlyLayerName = VisualOnlyLayerName
            };
        }
    }
}

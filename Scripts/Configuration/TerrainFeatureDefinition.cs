namespace GeoSim.Configuration
{
    /// <summary>Defines one ordered, local terrain height feature.</summary>
    public sealed class TerrainFeatureDefinition
    {
        /// <summary>Gets or sets the feature classification.</summary>
        public TerrainFeatureKind Kind { get; set; }

        /// <summary>Gets or sets the local east offset from terrain center in meters.</summary>
        public double EastMeters { get; set; }

        /// <summary>Gets or sets the local north offset from terrain center in meters.</summary>
        public double NorthMeters { get; set; }

        /// <summary>Gets or sets the radial influence distance in meters.</summary>
        public double RadiusMeters { get; set; }

        /// <summary>Gets or sets the signed height contribution in meters.</summary>
        public double AmplitudeMeters { get; set; }

        /// <summary>Gets or sets the positive shape exponent.</summary>
        public double ShapeExponent { get; set; }

        internal TerrainFeatureDefinition Copy()
        {
            return new TerrainFeatureDefinition
            {
                Kind = Kind,
                EastMeters = EastMeters,
                NorthMeters = NorthMeters,
                RadiusMeters = RadiusMeters,
                AmplitudeMeters = AmplitudeMeters,
                ShapeExponent = ShapeExponent
            };
        }
    }
}

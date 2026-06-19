using System;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Environment
{
    /// <summary>Builds deterministic immutable terrain height fields.</summary>
    public sealed class ProceduralTerrainBuilder
    {
        private readonly GeodesicCalculator _geodesicCalculator;

        /// <summary>Initializes the terrain builder.</summary>
        /// <param name="geodesicCalculator">Approved WGS84 geodesic calculator.</param>
        public ProceduralTerrainBuilder(GeodesicCalculator geodesicCalculator)
        {
            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
        }

        /// <summary>Builds a height field using explicit features or the terrain random stream.</summary>
        /// <param name="config">Validated terrain configuration.</param>
        /// <param name="randomStream">World-owned terrain stream; unused for explicit features.</param>
        /// <param name="revision">World-local revision to assign.</param>
        /// <returns>An immutable height field.</returns>
        public TerrainHeightField Build(TerrainConfig config, IRandomStream randomStream, TerrainRevision revision)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (randomStream == null && (config.Features == null || config.Features.Count == 0) && config.GeneratedFeatureCount > 0)
            {
                throw new ArgumentNullException(nameof(randomStream));
            }

            GeoCoordinate center = config.Center ?? throw new ArgumentException("Terrain center is required.", nameof(config));
            var grid = new TerrainGridSpec(
                center,
                config.WidthMeters,
                config.DepthMeters,
                config.SamplesEast,
                config.SamplesNorth,
                _geodesicCalculator);
            TerrainFeatureDefinition[] features = ResolveFeatures(config, randomStream);
            int sampleCount = checked(grid.SamplesEast * grid.SamplesNorth);
            var heights = new double[sampleCount];
            double baseHeight = center.EllipsoidalHeightMeters + config.BaseHeightOffsetMeters;
            if (!IsFinite(baseHeight))
            {
                throw new ArithmeticException("Terrain base ellipsoidal height is non-finite.");
            }

            ulong fingerprint = 14695981039346656037UL;
            for (int north = 0; north < grid.SamplesNorth; north++)
            {
                double northMeters = -grid.DepthMeters * 0.5 + north * grid.NorthSpacingMeters;
                for (int east = 0; east < grid.SamplesEast; east++)
                {
                    double eastMeters = -grid.WidthMeters * 0.5 + east * grid.EastSpacingMeters;
                    double height = baseHeight;
                    for (int featureIndex = 0; featureIndex < features.Length; featureIndex++)
                    {
                        TerrainFeatureDefinition feature = features[featureIndex];
                        double eastDelta = (eastMeters - feature.EastMeters) / feature.RadiusMeters;
                        double northDelta = (northMeters - feature.NorthMeters) / feature.RadiusMeters;
                        double radius = Math.Sqrt((eastDelta * eastDelta) + (northDelta * northDelta));
                        if (radius < 1.0)
                        {
                            height += feature.AmplitudeMeters * Math.Pow(1.0 - (radius * radius), feature.ShapeExponent);
                        }
                    }

                    if (!IsFinite(height))
                    {
                        throw new ArithmeticException("Terrain generation produced a non-finite sample.");
                    }

                    heights[north * grid.SamplesEast + east] = height;
                    fingerprint = Mix(fingerprint, BitConverter.DoubleToInt64Bits(height));
                }
            }

            return new TerrainHeightField(grid, heights, revision, ComputeConfigFingerprint(config), fingerprint);
        }

        private static TerrainFeatureDefinition[] ResolveFeatures(TerrainConfig config, IRandomStream randomStream)
        {
            if (config.Features != null && config.Features.Count > 0)
            {
                return config.Features.ToArray();
            }

            var features = new TerrainFeatureDefinition[config.GeneratedFeatureCount];
            for (int index = 0; index < features.Length; index++)
            {
                int kindIndex = (int)Math.Floor(randomStream.NextDouble(0.0, 3.0));
                TerrainFeatureKind kind = (TerrainFeatureKind)kindIndex;
                double east = randomStream.NextDouble(-config.WidthMeters * 0.5, config.WidthMeters * 0.5);
                double north = randomStream.NextDouble(-config.DepthMeters * 0.5, config.DepthMeters * 0.5);
                double radius = NextRange(randomStream, config.MinimumFeatureRadiusMeters, config.MaximumFeatureRadiusMeters);
                double minimumAmplitude = kind == TerrainFeatureKind.Mountain ? 0.0
                    : kind == TerrainFeatureKind.Valley ? config.MinimumFeatureAmplitudeMeters : -250.0;
                double maximumAmplitude = kind == TerrainFeatureKind.Mountain ? config.MaximumFeatureAmplitudeMeters
                    : kind == TerrainFeatureKind.Valley ? 0.0 : 250.0;
                double amplitude = NextRange(randomStream, minimumAmplitude, maximumAmplitude);
                double shape = NextRange(randomStream, config.MinimumShapeExponent, config.MaximumShapeExponent);
                features[index] = new TerrainFeatureDefinition
                {
                    Kind = kind,
                    EastMeters = east,
                    NorthMeters = north,
                    RadiusMeters = radius,
                    AmplitudeMeters = amplitude,
                    ShapeExponent = shape
                };
            }

            return features;
        }

        private static double NextRange(IRandomStream randomStream, double minimum, double maximum)
        {
            return minimum == maximum ? (randomStream.NextUnitDouble() * 0.0) + minimum : randomStream.NextDouble(minimum, maximum);
        }

        private static ulong Mix(ulong hash, long value)
        {
            unchecked
            {
                ulong bits = (ulong)value;
                for (int index = 0; index < sizeof(long); index++)
                {
                    hash ^= (byte)(bits >> (index * 8));
                    hash *= 1099511628211UL;
                }

                return hash;
            }
        }

        private static ulong ComputeConfigFingerprint(TerrainConfig config)
        {
            ulong hash = 14695981039346656037UL;
            hash = Mix(hash, config.Enabled ? 1L : 0L);
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.Center.LatitudeDegrees));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.Center.LongitudeDegrees));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.Center.EllipsoidalHeightMeters));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.WidthMeters));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.DepthMeters));
            hash = Mix(hash, config.SamplesEast);
            hash = Mix(hash, config.SamplesNorth);
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.BaseHeightOffsetMeters));
            hash = Mix(hash, config.GeneratedFeatureCount);
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.MinimumFeatureRadiusMeters));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.MaximumFeatureRadiusMeters));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.MinimumFeatureAmplitudeMeters));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.MaximumFeatureAmplitudeMeters));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.MinimumShapeExponent));
            hash = Mix(hash, BitConverter.DoubleToInt64Bits(config.MaximumShapeExponent));
            hash = Mix(hash, config.ColliderEnabled ? 1L : 0L);
            hash = MixString(hash, config.ColliderLayerName);
            hash = MixString(hash, config.ContactLayerName);
            hash = MixString(hash, config.VisualOnlyLayerName);
            int featureCount = config.Features == null ? 0 : config.Features.Count;
            hash = Mix(hash, featureCount);
            for (int index = 0; index < featureCount; index++)
            {
                TerrainFeatureDefinition feature = config.Features[index];
                hash = Mix(hash, (long)feature.Kind);
                hash = Mix(hash, BitConverter.DoubleToInt64Bits(feature.EastMeters));
                hash = Mix(hash, BitConverter.DoubleToInt64Bits(feature.NorthMeters));
                hash = Mix(hash, BitConverter.DoubleToInt64Bits(feature.RadiusMeters));
                hash = Mix(hash, BitConverter.DoubleToInt64Bits(feature.AmplitudeMeters));
                hash = Mix(hash, BitConverter.DoubleToInt64Bits(feature.ShapeExponent));
            }

            return hash;
        }

        private static ulong MixString(ulong hash, string value)
        {
            if (value == null)
            {
                return Mix(hash, -1L);
            }

            hash = Mix(hash, value.Length);
            for (int index = 0; index < value.Length; index++)
            {
                hash = Mix(hash, value[index]);
            }

            return hash;
        }

        private static bool IsFinite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
    }
}

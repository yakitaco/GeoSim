using System;
using System.Collections.Generic;

namespace GeoSim.Environment
{
    /// <summary>Owns immutable North-major, East-minor ellipsoidal height samples.</summary>
    public sealed class TerrainHeightField
    {
        private readonly double[] _heights;

        internal TerrainHeightField(
            TerrainGridSpec grid,
            double[] heights,
            TerrainRevision revision,
            ulong configFingerprint,
            ulong fingerprint)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (heights == null)
            {
                throw new ArgumentNullException(nameof(heights));
            }

            int expectedCount = checked(grid.SamplesEast * grid.SamplesNorth);
            if (heights.Length != expectedCount)
            {
                throw new ArgumentException("The sample count must match the grid dimensions.", nameof(heights));
            }

            _heights = (double[])heights.Clone();
            Revision = revision;
            ConfigFingerprint = configFingerprint;
            Fingerprint = fingerprint;
            HeightsEllipsoidalMeters = Array.AsReadOnly(_heights);
        }

        /// <summary>Gets the immutable grid definition.</summary>
        public TerrainGridSpec Grid { get; }
        /// <summary>Gets samples ordered by north row and east column.</summary>
        public IReadOnlyList<double> HeightsEllipsoidalMeters { get; }
        /// <summary>Gets the world-local snapshot revision.</summary>
        public TerrainRevision Revision { get; }
        internal ulong ConfigFingerprint { get; }
        internal ulong Fingerprint { get; }

        /// <summary>Gets the ellipsoidal height at a grid sample.</summary>
        /// <param name="eastIndex">East sample index.</param>
        /// <param name="northIndex">North sample index.</param>
        /// <returns>Height in meters.</returns>
        public double GetHeight(int eastIndex, int northIndex)
        {
            if (eastIndex < 0 || eastIndex >= Grid.SamplesEast)
            {
                throw new ArgumentOutOfRangeException(nameof(eastIndex));
            }

            if (northIndex < 0 || northIndex >= Grid.SamplesNorth)
            {
                throw new ArgumentOutOfRangeException(nameof(northIndex));
            }

            return _heights[northIndex * Grid.SamplesEast + eastIndex];
        }

        internal TerrainHeightResult Query(double eastMeters, double northMeters)
        {
            double eastMin = -Grid.WidthMeters * 0.5;
            double northMin = -Grid.DepthMeters * 0.5;
            double uMeters = eastMeters - eastMin;
            double vMeters = northMeters - northMin;
            double eastTolerance = Grid.WidthMeters * 1.0e-10;
            double northTolerance = Grid.DepthMeters * 1.0e-10;
            if (uMeters < -eastTolerance || uMeters > Grid.WidthMeters + eastTolerance
                || vMeters < -northTolerance || vMeters > Grid.DepthMeters + northTolerance)
            {
                return new TerrainHeightResult(TerrainHeightStatus.OutsideTerrain, 0.0, Revision);
            }

            uMeters = ClampEndpoint(uMeters, Grid.WidthMeters);
            vMeters = ClampEndpoint(vMeters, Grid.DepthMeters);
            double gridEast = uMeters / Grid.EastSpacingMeters;
            double gridNorth = vMeters / Grid.NorthSpacingMeters;
            int eastCell = Math.Min((int)Math.Floor(gridEast), Grid.SamplesEast - 2);
            int northCell = Math.Min((int)Math.Floor(gridNorth), Grid.SamplesNorth - 2);
            double u = gridEast - eastCell;
            double v = gridNorth - northCell;
            double southwest = GetHeight(eastCell, northCell);
            double southeast = GetHeight(eastCell + 1, northCell);
            double northwest = GetHeight(eastCell, northCell + 1);
            double northeast = GetHeight(eastCell + 1, northCell + 1);
            double height = v >= u
                ? (southwest * (1.0 - v)) + (northwest * (v - u)) + (northeast * u)
                : (southwest * (1.0 - u)) + (northeast * v) + (southeast * (u - v));
            if (double.IsNaN(height) || double.IsInfinity(height))
            {
                throw new ArithmeticException("Terrain interpolation produced a non-finite height.");
            }

            return new TerrainHeightResult(TerrainHeightStatus.Success, height, Revision);
        }

        private static double ClampEndpoint(double value, double maximum)
        {
            if (value < 0.0)
            {
                return 0.0;
            }

            return value > maximum ? maximum : value;
        }
    }
}

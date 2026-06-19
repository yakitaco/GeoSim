using System;
using GeoSim.Geography;

namespace GeoSim.Environment
{
    /// <summary>Queries the active immutable terrain height field.</summary>
    public sealed class TerrainHeightProvider
    {
        private readonly TerrainService _service;

        internal TerrainHeightProvider(TerrainService service)
        {
            _service = service ?? throw new System.ArgumentNullException(nameof(service));
        }

        /// <summary>Gets the ellipsoidal height at a WGS84 coordinate.</summary>
        /// <param name="coordinate">Coordinate to query.</param>
        /// <returns>Query status, height, and terrain revision.</returns>
        /// <exception cref="ArgumentNullException">The coordinate is null.</exception>
        public TerrainHeightResult TryGetHeight(GeoCoordinate coordinate)
        {
            if (coordinate == null)
            {
                throw new ArgumentNullException(nameof(coordinate));
            }

            TerrainHeightField field = _service.ActiveField;
            if (field == null)
            {
                return new TerrainHeightResult(TerrainHeightStatus.NotReady, 0.0, default(TerrainRevision));
            }

            if (!field.Grid.TryGetGridPosition(coordinate, out double east, out double north))
            {
                return new TerrainHeightResult(TerrainHeightStatus.OutsideTerrain, 0.0, field.Revision);
            }

            return field.Query(east, north);
        }
    }
}

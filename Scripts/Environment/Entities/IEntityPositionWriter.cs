using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Domain.Entities
{
    internal interface IEntityPositionWriter
    {
        void SetPositionFromMovement(GeoCoordinate coordinate, SimulationTickContext context);
    }
}

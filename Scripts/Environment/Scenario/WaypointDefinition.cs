using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Defines a geographic route target and integer travel/hold duration.</summary>
    public sealed class WaypointDefinition
    {
        /// <summary>Initializes one waypoint.</summary>
        public WaypointDefinition(GeoCoordinate position, long travelTicks, long holdTicks)
        {
            Position = position;
            TravelTicks = travelTicks;
            HoldTicks = holdTicks;
        }

        /// <summary>Gets the WGS84 target coordinate.</summary>
        public GeoCoordinate Position { get; }

        /// <summary>Gets the required travel duration in simulation ticks.</summary>
        public long TravelTicks { get; }

        /// <summary>Gets the optional hold duration in simulation ticks.</summary>
        public long HoldTicks { get; }
    }
}

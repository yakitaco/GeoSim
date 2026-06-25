using System;
using System.Collections.Generic;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Defines one reusable immutable waypoint path.</summary>
    public sealed class MovementProfileDefinition
    {
        /// <summary>Initializes a movement profile definition.</summary>
        public MovementProfileDefinition(string profileId, string kind, IEnumerable<WaypointDefinition> waypoints)
        {
            if (waypoints == null)
            {
                throw new ArgumentNullException(nameof(waypoints));
            }

            ProfileId = profileId;
            Kind = kind;
            Waypoints = new List<WaypointDefinition>(waypoints).AsReadOnly();
        }

        /// <summary>Gets the stable profile identifier.</summary>
        public string ProfileId { get; }

        /// <summary>Gets the movement profile kind.</summary>
        public string Kind { get; }

        /// <summary>Gets the ordered immutable waypoint list.</summary>
        public IReadOnlyList<WaypointDefinition> Waypoints { get; }
    }
}

using System;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Environment.Launcher
{
    /// <summary>Contains only the authorized identity and own-Facility pose of one Launcher.</summary>
    public sealed class LauncherFacilityPose
    {
        /// <summary>Initializes an immutable own-Facility pose.</summary>
        public LauncherFacilityPose(EntityId facilityId, GeoCoordinate position, bool operational)
        {
            if (!facilityId.IsValid)
            {
                throw new ArgumentException("A valid Facility identifier is required.", nameof(facilityId));
            }

            FacilityId = facilityId;
            Position = position ?? throw new ArgumentNullException(nameof(position));
            IsOperational = operational;
        }

        /// <summary>Gets the bound Launcher Facility identifier.</summary>
        public EntityId FacilityId { get; }
        /// <summary>Gets the bound Launcher Facility geographic position.</summary>
        public GeoCoordinate Position { get; }
        /// <summary>Gets whether the bound Facility is operational.</summary>
        public bool IsOperational { get; }
    }
}

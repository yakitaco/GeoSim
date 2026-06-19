using System;
using GeoSim.Domain.Entities;
using UnityEngine;

namespace GeoSim.Visualization
{
    /// <summary>Defines the fixed fictional palette used for primitive presentation.</summary>
    public static class VisualStyleConfig
    {
        /// <summary>Gets the display color for an entity kind.</summary>
        public static Color GetEntityColor(EntityKind kind)
        {
            switch (kind)
            {
                case EntityKind.BallisticThreat: return new Color(0.62f, 0.12f, 0.16f);
                case EntityKind.Interceptor: return new Color(0.10f, 0.88f, 0.93f);
                case EntityKind.RadarFacility: return new Color(0.96f, 0.62f, 0.12f);
                case EntityKind.CommandCenterFacility: return new Color(0.16f, 0.34f, 0.88f);
                case EntityKind.LauncherFacility: return new Color(0.12f, 0.70f, 0.30f);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>Gets the darker interceptor body color.</summary>
        public static Color InterceptorBodyColor { get { return new Color(0.04f, 0.45f, 0.56f); } }
    }
}

namespace GeoSim.Domain.Entities
{
    /// <summary>Classifies initial simulation entity behavior and presentation.</summary>
    public enum EntityKind
    {
        BallisticThreat,
        Interceptor,
        RadarFacility,
        CommandCenterFacility,
        LauncherFacility
    }

    /// <summary>Classifies facility presentation roles.</summary>
    public enum FacilityKind
    {
        Radar,
        CommandCenter,
        Launcher
    }

    /// <summary>Classifies the fictional threat category.</summary>
    public enum ThreatKind
    {
        Ballistic
    }
}

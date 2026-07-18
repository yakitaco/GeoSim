namespace GeoSim.Environment.Tracking
{
    /// <summary>Describes the lifecycle state of an estimated Track.</summary>
    public enum TrackStatus
    {
        Tentative,
        Active,
        Coasting,
        Lost,
        Closed
    }

    /// <summary>Describes a coarse, non-identifying game contact class.</summary>
    public enum DetectionClass
    {
        FictionalThreat,
        Facility,
        Other
    }

    /// <summary>Describes qualitative estimate change without a motion vector.</summary>
    public enum MotionStateEstimate
    {
        Unknown,
        NoChangeObserved,
        PositionChanged
    }

    /// <summary>Describes a Track operation outcome.</summary>
    public enum TrackOperationStatus
    {
        Accepted,
        Duplicate,
        Stale,
        InvalidObservation,
        CapacityExceeded,
        EstimateRejected,
        InvalidState
    }
}

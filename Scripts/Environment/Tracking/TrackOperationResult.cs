namespace GeoSim.Environment.Tracking
{
    /// <summary>Stores the typed outcome of one Track processing operation.</summary>
    public readonly struct TrackOperationResult
    {
        /// <summary>Initializes an operation status and its associated estimate identifier.</summary>
        public TrackOperationResult(TrackOperationStatus status, TrackId trackId)
        {
            Status = status;
            TrackId = trackId;
        }

        /// <summary>Gets the operation status.</summary>
        public TrackOperationStatus Status { get; }

        /// <summary>Gets the matched or newly allocated Track identifier, if any.</summary>
        public TrackId TrackId { get; }

        /// <summary>Gets whether the operation accepted an Observation.</summary>
        public bool IsAccepted { get { return Status == TrackOperationStatus.Accepted; } }
    }
}

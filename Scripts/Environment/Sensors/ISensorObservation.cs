using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Exposes an immutable estimate produced by a virtual sensor.</summary>
    public interface ISensorObservation
    {
        /// <summary>Gets the stable observation identifier.</summary>
        ObservationId Id { get; }
        /// <summary>Gets the sensor that produced the observation.</summary>
        SensorId SensorId { get; }
        /// <summary>Gets the tick when the query occurred.</summary>
        long ObservationTickIndex { get; }
        /// <summary>Gets the query time in simulation seconds.</summary>
        double ObservedAtSeconds { get; }
        /// <summary>Gets the publication time in simulation seconds.</summary>
        double ProcessedAtSeconds { get; }
        /// <summary>Gets the estimated geographic position.</summary>
        GeoCoordinate EstimatedPosition { get; }
        /// <summary>Gets the measured slant range in meters.</summary>
        double MeasuredRangeMeters { get; }
        /// <summary>Gets the measured bearing clockwise from geodetic north in degrees.</summary>
        double MeasuredBearingDegrees { get; }
        /// <summary>Gets the measured elevation above the local horizontal in degrees.</summary>
        double MeasuredElevationDegrees { get; }
        /// <summary>Gets the abstract observation quality tier.</summary>
        ObservationQuality Quality { get; }
        /// <summary>Gets generic game metadata in the range [0, 1].</summary>
        double Confidence { get; }
        /// <summary>Gets a coarse non-identifying contact category.</summary>
        ObservationContactCategory ContactCategory { get; }
    }
}

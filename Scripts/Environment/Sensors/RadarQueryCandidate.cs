using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Pairs an approved scalar Physics result with the sensor's own query snapshot.</summary>
    internal sealed class RadarQueryCandidate
    {
        public RadarQueryCandidate(
            RawSensorReturn rawReturn,
            SensorPose sensorPose,
            double bearingDegrees,
            double elevationDegrees,
            double observedAtSeconds)
        {
            RawReturn = rawReturn;
            SensorPose = sensorPose;
            BearingDegrees = bearingDegrees;
            ElevationDegrees = elevationDegrees;
            ObservedAtSeconds = observedAtSeconds;
        }

        public RawSensorReturn RawReturn { get; }
        public SensorPose SensorPose { get; }
        public double BearingDegrees { get; }
        public double ElevationDegrees { get; }
        public double ObservedAtSeconds { get; }
    }
}

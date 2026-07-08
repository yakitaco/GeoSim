namespace GeoSim.Domain.Sensors
{
    /// <summary>Provides one-way virtual ray queries without exposing Physics objects.</summary>
    public interface IPhysicsQueryPort
    {
        /// <summary>Queries one normalized virtual ray.</summary>
        /// <param name="query">Scalar request originating from the sensor's own pose.</param>
        /// <returns>A scalar-only query result.</returns>
        SensorQueryResult Query(SensorRayQuery query);
    }
}

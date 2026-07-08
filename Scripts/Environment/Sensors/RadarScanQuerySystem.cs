using System;
using System.Collections.Generic;
using GeoSim.Core;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Runs due radar queries in stable sensor identifier order.</summary>
    public sealed class RadarScanQuerySystem : ISimulationTickSystem
    {
        private readonly IReadOnlyList<RadarSensor> _sensors;

        /// <summary>Initializes a deterministic sensor query system.</summary>
        /// <param name="sensors">Configured sensors in any order.</param>
        public RadarScanQuerySystem(IEnumerable<RadarSensor> sensors)
        {
            if (sensors == null)
            {
                throw new ArgumentNullException(nameof(sensors));
            }

            var ordered = new List<RadarSensor>();
            foreach (RadarSensor sensor in sensors)
            {
                if (sensor == null)
                {
                    throw new ArgumentException("Sensor collections cannot contain null entries.", nameof(sensors));
                }

                ordered.Add(sensor);
            }

            ordered.Sort((left, right) => left.Id.CompareTo(right.Id));
            for (int index = 1; index < ordered.Count; index++)
            {
                if (ordered[index - 1].Id == ordered[index].Id)
                {
                    throw new ArgumentException("Sensor identifiers must be unique.", nameof(sensors));
                }
            }

            _sensors = ordered.AsReadOnly();
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.SensorQuery; } }
        /// <inheritdoc />
        public int ExecutionOrder { get { return 0; } }
        /// <summary>Gets the sensors in canonical identifier order.</summary>
        public IReadOnlyList<RadarSensor> Sensors { get { return _sensors; } }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            foreach (RadarSensor sensor in _sensors)
            {
                if (sensor.Status == SensorStatus.Disposed)
                {
                    continue;
                }

                sensor.CollectQueryResults(context);
            }
        }
    }
}

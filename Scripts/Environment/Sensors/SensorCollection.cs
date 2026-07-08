using System;
using System.Collections.Generic;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Owns the configured sensor instances for one simulation world.</summary>
    public sealed class SensorCollection : IDisposable
    {
        private readonly IReadOnlyList<RadarSensor> _sensors;
        private bool _disposed;

        /// <summary>Initializes a deterministic sensor collection.</summary>
        /// <param name="sensors">Sensor instances in any order.</param>
        public SensorCollection(IEnumerable<RadarSensor> sensors)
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

        /// <summary>Gets the sensors in canonical identifier order.</summary>
        public IReadOnlyList<RadarSensor> Sensors { get { return _sensors; } }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            var failures = new List<Exception>();
            for (int index = _sensors.Count - 1; index >= 0; index--)
            {
                try
                {
                    _sensors[index].Dispose();
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }

            if (failures.Count > 0)
            {
                throw new AggregateException("One or more sensors failed to dispose.", failures);
            }
        }
    }
}

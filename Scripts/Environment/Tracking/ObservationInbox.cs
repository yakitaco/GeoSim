using System;
using System.Collections.Generic;
using GeoSim.Configuration;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Owns a bounded FIFO of sanitized Observation envelopes awaiting Track processing.</summary>
    public sealed class ObservationInbox : IDisposable
    {
        private readonly Queue<ObservationEnvelope> _pending = new Queue<ObservationEnvelope>();
        private readonly int _capacity;
        private bool _disposed;

        /// <summary>Initializes a bounded inbox using validated tracking settings.</summary>
        public ObservationInbox(TrackingConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (config.ObservationInboxCapacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(config));
            }

            _capacity = config.ObservationInboxCapacity;
        }

        /// <summary>Gets the current queued Observation count.</summary>
        public int Count { get { EnsureActive(); return _pending.Count; } }

        /// <summary>Queues an immutable envelope unless the configured bound is full.</summary>
        /// <param name="envelope">Sanitized Observation envelope.</param>
        /// <returns>A typed result indicating acceptance or capacity rejection.</returns>
        public TrackOperationStatus Enqueue(ObservationEnvelope envelope)
        {
            EnsureActive();
            if (envelope == null)
            {
                throw new ArgumentNullException(nameof(envelope));
            }

            if (_pending.Count >= _capacity)
            {
                return TrackOperationStatus.CapacityExceeded;
            }

            _pending.Enqueue(envelope);
            return TrackOperationStatus.Accepted;
        }

        /// <summary>Removes all queued envelopes and returns them in FIFO order.</summary>
        public IReadOnlyList<ObservationEnvelope> Drain()
        {
            EnsureActive();
            var values = new List<ObservationEnvelope>(_pending.Count);
            while (_pending.Count > 0)
            {
                values.Add(_pending.Dequeue());
            }

            return values.AsReadOnly();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _disposed = true;
            _pending.Clear();
        }

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ObservationInbox));
            }
        }
    }
}

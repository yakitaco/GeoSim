using System;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Enforces World-wide Track and Observation reference capacities.</summary>
    public sealed class TrackCapacityBudget : IDisposable
    {
        private readonly int _maximumTracks;
        private readonly int _maximumObservationReferences;
        private int _trackCount;
        private int _observationReferenceCount;
        private bool _disposed;

        /// <summary>Initializes a World-scoped Track and history capacity budget.</summary>
        public TrackCapacityBudget(int maximumTracks, int maximumObservationReferences)
        {
            if (maximumTracks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumTracks));
            }

            if (maximumObservationReferences < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumObservationReferences));
            }

            _maximumTracks = maximumTracks;
            _maximumObservationReferences = maximumObservationReferences;
        }

        /// <summary>Gets the currently reserved Track count.</summary>
        public int TrackCount { get { EnsureActive(); return _trackCount; } }

        /// <summary>Gets the currently retained Observation reference count.</summary>
        public int ObservationReferenceCount { get { EnsureActive(); return _observationReferenceCount; } }

        /// <summary>Reserves one Track slot when the World capacity permits it.</summary>
        public bool TryReserveTrack()
        {
            EnsureActive();
            if (_trackCount >= _maximumTracks)
            {
                return false;
            }

            _trackCount++;
            return true;
        }

        /// <summary>Releases one previously reserved Track slot.</summary>
        public void ReleaseTrack()
        {
            EnsureActive();
            if (_trackCount <= 0)
            {
                throw new InvalidOperationException("No Track capacity is reserved.");
            }

            _trackCount--;
        }

        /// <summary>Reserves one history reference when the World capacity permits it.</summary>
        public bool TryReserveObservationReference()
        {
            return TryReserveObservationReferences(1);
        }

        /// <summary>Reserves a bounded number of history references atomically.</summary>
        public bool TryReserveObservationReferences(int count)
        {
            EnsureActive();
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (count > _maximumObservationReferences - _observationReferenceCount)
            {
                return false;
            }

            _observationReferenceCount += count;
            return true;
        }

        /// <summary>Releases a number of previously reserved history references.</summary>
        public void ReleaseObservationReferences(int count)
        {
            EnsureActive();
            if (count < 0 || count > _observationReferenceCount)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            _observationReferenceCount -= count;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _disposed = true;
            _trackCount = 0;
            _observationReferenceCount = 0;
        }

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TrackCapacityBudget));
            }
        }
    }
}

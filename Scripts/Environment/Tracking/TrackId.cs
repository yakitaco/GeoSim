using System;
using System.Globalization;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Identifies one estimate record within a simulation World.</summary>
    public readonly struct TrackId : IEquatable<TrackId>, IComparable<TrackId>
    {
        /// <summary>Initializes a Track identifier from its unsigned value.</summary>
        /// <param name="value">Zero represents an invalid identifier.</param>
        public TrackId(ulong value)
        {
            Value = value;
        }

        /// <summary>Gets the unsigned identifier value.</summary>
        public ulong Value { get; }

        /// <summary>Gets whether the identifier is valid.</summary>
        public bool IsValid { get { return Value != 0UL; } }

        /// <inheritdoc />
        public int CompareTo(TrackId other) { return Value.CompareTo(other.Value); }
        /// <inheritdoc />
        public bool Equals(TrackId other) { return Value == other.Value; }
        /// <inheritdoc />
        public override bool Equals(object obj) { return obj is TrackId && Equals((TrackId)obj); }
        /// <inheritdoc />
        public override int GetHashCode() { return Value.GetHashCode(); }
        /// <inheritdoc />
        public override string ToString() { return Value.ToString("X16", CultureInfo.InvariantCulture); }
        public static bool operator ==(TrackId left, TrackId right) { return left.Equals(right); }
        public static bool operator !=(TrackId left, TrackId right) { return !left.Equals(right); }
    }

    /// <summary>Issues non-reusable World-local Track identifiers.</summary>
    public sealed class TrackIdGenerator : IDisposable
    {
        private ulong _lastIssued;
        private bool _disposed;

        /// <summary>Issues the next identifier, starting at one.</summary>
        public TrackId NextId()
        {
            EnsureActive();
            if (_lastIssued == ulong.MaxValue)
            {
                throw new OverflowException("Track identifier space is exhausted.");
            }

            return new TrackId(++_lastIssued);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _disposed = true;
        }

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TrackIdGenerator));
            }
        }
    }
}

using System;
using System.Globalization;

namespace GeoSim.Environment.Communication
{
    /// <summary>Identifies one immutable message within a simulation World.</summary>
    public readonly struct CommunicationMessageId : IEquatable<CommunicationMessageId>, IComparable<CommunicationMessageId>
    {
        /// <summary>Initializes a communication message identifier from its unsigned value.</summary>
        /// <param name="value">Zero represents an invalid identifier.</param>
        public CommunicationMessageId(ulong value)
        {
            Value = value;
        }

        /// <summary>Gets the unsigned identifier value.</summary>
        public ulong Value { get; }

        /// <summary>Gets whether the identifier is valid.</summary>
        public bool IsValid { get { return Value != 0UL; } }

        /// <inheritdoc />
        public int CompareTo(CommunicationMessageId other) { return Value.CompareTo(other.Value); }
        /// <inheritdoc />
        public bool Equals(CommunicationMessageId other) { return Value == other.Value; }
        /// <inheritdoc />
        public override bool Equals(object obj) { return obj is CommunicationMessageId && Equals((CommunicationMessageId)obj); }
        /// <inheritdoc />
        public override int GetHashCode() { return Value.GetHashCode(); }
        /// <inheritdoc />
        public override string ToString() { return Value.ToString("X16", CultureInfo.InvariantCulture); }
        public static bool operator ==(CommunicationMessageId left, CommunicationMessageId right) { return left.Equals(right); }
        public static bool operator !=(CommunicationMessageId left, CommunicationMessageId right) { return !left.Equals(right); }
    }

    /// <summary>Issues non-reusable World-local communication message identifiers.</summary>
    public sealed class CommunicationMessageIdGenerator : IDisposable
    {
        private ulong _lastIssued;
        private bool _disposed;

        /// <summary>Issues the next identifier, starting at one.</summary>
        public CommunicationMessageId NextId()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(CommunicationMessageIdGenerator));
            }

            if (_lastIssued == ulong.MaxValue)
            {
                throw new OverflowException("Communication message identifier space is exhausted.");
            }

            return new CommunicationMessageId(++_lastIssued);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _disposed = true;
        }
    }
}

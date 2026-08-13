using System;
using System.Globalization;

namespace GeoSim.Environment.Command
{
    /// <summary>Identifies one command Order independently of other simulation identities.</summary>
    public readonly struct EngagementOrderId : IEquatable<EngagementOrderId>, IComparable<EngagementOrderId>
    {
        /// <summary>Initializes an Order identifier.</summary>
        public EngagementOrderId(ulong value)
        {
            Value = value;
        }

        /// <summary>Gets the unsigned identifier value.</summary>
        public ulong Value { get; }
        /// <summary>Gets whether the identifier is valid.</summary>
        public bool IsValid { get { return Value != 0UL; } }
        /// <inheritdoc />
        public int CompareTo(EngagementOrderId other) { return Value.CompareTo(other.Value); }
        /// <inheritdoc />
        public bool Equals(EngagementOrderId other) { return Value == other.Value; }
        /// <inheritdoc />
        public override bool Equals(object obj) { return obj is EngagementOrderId && Equals((EngagementOrderId)obj); }
        /// <inheritdoc />
        public override int GetHashCode() { return Value.GetHashCode(); }
        /// <inheritdoc />
        public override string ToString() { return Value.ToString("X16", CultureInfo.InvariantCulture); }
        /// <summary>Compares Order identifiers.</summary>
        public static bool operator ==(EngagementOrderId left, EngagementOrderId right) { return left.Equals(right); }
        /// <summary>Compares Order identifiers.</summary>
        public static bool operator !=(EngagementOrderId left, EngagementOrderId right) { return !left.Equals(right); }
    }
}

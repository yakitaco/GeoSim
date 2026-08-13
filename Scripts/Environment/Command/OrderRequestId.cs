using System;
using System.Globalization;

namespace GeoSim.Environment.Command
{
    /// <summary>Identifies one caller request independently of Orders and Tracks.</summary>
    public readonly struct OrderRequestId : IEquatable<OrderRequestId>, IComparable<OrderRequestId>
    {
        /// <summary>Initializes a request identifier.</summary>
        public OrderRequestId(ulong value)
        {
            Value = value;
        }

        /// <summary>Gets the unsigned identifier value.</summary>
        public ulong Value { get; }
        /// <summary>Gets whether the identifier is valid.</summary>
        public bool IsValid { get { return Value != 0UL; } }
        /// <inheritdoc />
        public int CompareTo(OrderRequestId other) { return Value.CompareTo(other.Value); }
        /// <inheritdoc />
        public bool Equals(OrderRequestId other) { return Value == other.Value; }
        /// <inheritdoc />
        public override bool Equals(object obj) { return obj is OrderRequestId && Equals((OrderRequestId)obj); }
        /// <inheritdoc />
        public override int GetHashCode() { return Value.GetHashCode(); }
        /// <inheritdoc />
        public override string ToString() { return Value.ToString("X16", CultureInfo.InvariantCulture); }
        /// <summary>Compares request identifiers.</summary>
        public static bool operator ==(OrderRequestId left, OrderRequestId right) { return left.Equals(right); }
        /// <summary>Compares request identifiers.</summary>
        public static bool operator !=(OrderRequestId left, OrderRequestId right) { return !left.Equals(right); }
    }
}

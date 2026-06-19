using System;

namespace GeoSim.Environment
{
    /// <summary>Identifies one immutable terrain snapshot within a world.</summary>
    public readonly struct TerrainRevision : IEquatable<TerrainRevision>, IComparable<TerrainRevision>
    {
        /// <summary>Initializes a terrain revision.</summary>
        /// <param name="value">One-based revision value.</param>
        /// <exception cref="ArgumentOutOfRangeException">The value is zero.</exception>
        public TerrainRevision(ulong value)
        {
            if (value == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            Value = value;
        }

        /// <summary>Gets the one-based world-local revision value.</summary>
        public ulong Value { get; }

        /// <inheritdoc />
        public bool Equals(TerrainRevision other) { return Value == other.Value; }
        /// <inheritdoc />
        public override bool Equals(object obj) { return obj is TerrainRevision && Equals((TerrainRevision)obj); }
        /// <inheritdoc />
        public override int GetHashCode() { return Value.GetHashCode(); }
        /// <inheritdoc />
        public int CompareTo(TerrainRevision other) { return Value.CompareTo(other.Value); }
        /// <inheritdoc />
        public override string ToString() { return Value.ToString(System.Globalization.CultureInfo.InvariantCulture); }
        /// <summary>Compares two terrain revisions.</summary>
        public static bool operator ==(TerrainRevision left, TerrainRevision right) { return left.Equals(right); }
        /// <summary>Compares two terrain revisions.</summary>
        public static bool operator !=(TerrainRevision left, TerrainRevision right) { return !left.Equals(right); }
    }
}

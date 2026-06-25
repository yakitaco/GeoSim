using System;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Identifies a reusable immutable movement profile.</summary>
    public readonly struct MovementProfileId : IEquatable<MovementProfileId>
    {
        /// <summary>Initializes a stable profile identifier.</summary>
        /// <param name="value">Lowercase ASCII identifier.</param>
        public MovementProfileId(string value)
        {
            Value = value;
        }

        /// <summary>Gets the identifier value.</summary>
        public string Value { get; }

        /// <summary>Gets whether the identifier is non-empty.</summary>
        public bool IsValid { get { return !string.IsNullOrEmpty(Value); } }

        /// <inheritdoc />
        public bool Equals(MovementProfileId other) { return string.Equals(Value, other.Value, StringComparison.Ordinal); }

        /// <inheritdoc />
        public override bool Equals(object obj) { return obj is MovementProfileId && Equals((MovementProfileId)obj); }

        /// <inheritdoc />
        public override int GetHashCode() { return Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value); }

        /// <inheritdoc />
        public override string ToString() { return Value ?? string.Empty; }

        /// <summary>Compares profile identifiers.</summary>
        public static bool operator ==(MovementProfileId left, MovementProfileId right) { return left.Equals(right); }

        /// <summary>Compares profile identifiers.</summary>
        public static bool operator !=(MovementProfileId left, MovementProfileId right) { return !left.Equals(right); }
    }
}

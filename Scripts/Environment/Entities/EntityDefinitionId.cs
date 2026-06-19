using System;

namespace GeoSim.Domain.Entities
{
    /// <summary>Identifies a reusable entity definition independently of runtime entities.</summary>
    public readonly struct EntityDefinitionId : IEquatable<EntityDefinitionId>
    {
        /// <summary>Initializes a definition identifier.</summary>
        /// <param name="value">Non-empty stable identifier.</param>
        public EntityDefinitionId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("A definition identifier is required.", nameof(value));
            }

            Value = value;
        }

        /// <summary>Gets the stable identifier value.</summary>
        public string Value { get; }
        /// <summary>Gets whether the identifier contains a non-empty value.</summary>
        public bool IsValid { get { return !string.IsNullOrWhiteSpace(Value); } }
        /// <inheritdoc />
        public bool Equals(EntityDefinitionId other) { return string.Equals(Value, other.Value, StringComparison.Ordinal); }
        /// <inheritdoc />
        public override bool Equals(object obj) { return obj is EntityDefinitionId && Equals((EntityDefinitionId)obj); }
        /// <inheritdoc />
        public override int GetHashCode() { return Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value); }
        /// <inheritdoc />
        public override string ToString() { return Value ?? string.Empty; }
        /// <summary>Compares definition identifiers.</summary>
        public static bool operator ==(EntityDefinitionId left, EntityDefinitionId right) { return left.Equals(right); }
        /// <summary>Compares definition identifiers.</summary>
        public static bool operator !=(EntityDefinitionId left, EntityDefinitionId right) { return !left.Equals(right); }
    }
}

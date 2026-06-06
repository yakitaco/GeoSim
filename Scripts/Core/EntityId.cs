using System;
using System.Globalization;

namespace GeoSim.Core
{
    /// <summary>
    /// Identifies an entity within one simulation world.
    /// </summary>
    public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
    {
        /// <summary>Initializes an entity identifier from its unsigned value.</summary>
        /// <param name="value">Zero represents an invalid identifier.</param>
        public EntityId(ulong value)
        {
            Value = value;
        }

        /// <summary>Gets the underlying unsigned 64-bit identifier.</summary>
        public ulong Value { get; }

        /// <summary>Gets whether this identifier is valid.</summary>
        public bool IsValid
        {
            get { return Value != 0UL; }
        }

        /// <summary>Formats the identifier as 16 uppercase hexadecimal digits.</summary>
        public string ToHexString()
        {
            return Value.ToString("X16", CultureInfo.InvariantCulture);
        }

        /// <summary>Attempts to parse a 16-digit hexadecimal identifier.</summary>
        public static bool TryParseHex(string text, out EntityId entityId)
        {
            ulong value = 0UL;
            bool parsed = text != null
                && text.Length == 16
                && ulong.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
            entityId = new EntityId(parsed ? value : 0UL);
            return parsed;
        }

        /// <inheritdoc />
        public bool Equals(EntityId other)
        {
            return Value == other.Value;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is EntityId && Equals((EntityId)obj);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return Value.GetHashCode();
        }

        /// <inheritdoc />
        public int CompareTo(EntityId other)
        {
            return Value.CompareTo(other.Value);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return ToHexString();
        }

        /// <summary>Determines whether two entity identifiers contain the same value.</summary>
        /// <param name="left">First identifier.</param>
        /// <param name="right">Second identifier.</param>
        /// <returns>True when the identifiers are equal.</returns>
        public static bool operator ==(EntityId left, EntityId right)
        {
            return left.Equals(right);
        }

        /// <summary>Determines whether two entity identifiers contain different values.</summary>
        /// <param name="left">First identifier.</param>
        /// <param name="right">Second identifier.</param>
        /// <returns>True when the identifiers are not equal.</returns>
        public static bool operator !=(EntityId left, EntityId right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// Identifies a simulation event within one simulation world.
    /// </summary>
    public readonly struct SimulationEventId : IEquatable<SimulationEventId>, IComparable<SimulationEventId>
    {
        /// <summary>Initializes an event identifier from its unsigned value.</summary>
        /// <param name="value">Zero represents an invalid identifier.</param>
        public SimulationEventId(ulong value)
        {
            Value = value;
        }

        /// <summary>Gets the underlying unsigned 64-bit identifier.</summary>
        public ulong Value { get; }

        /// <summary>Gets whether this identifier is valid.</summary>
        public bool IsValid
        {
            get { return Value != 0UL; }
        }

        /// <summary>Formats the identifier as 16 uppercase hexadecimal digits.</summary>
        public string ToHexString()
        {
            return Value.ToString("X16", CultureInfo.InvariantCulture);
        }

        /// <summary>Attempts to parse a 16-digit hexadecimal identifier.</summary>
        public static bool TryParseHex(string text, out SimulationEventId eventId)
        {
            ulong value = 0UL;
            bool parsed = text != null
                && text.Length == 16
                && ulong.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
            eventId = new SimulationEventId(parsed ? value : 0UL);
            return parsed;
        }

        /// <inheritdoc />
        public bool Equals(SimulationEventId other)
        {
            return Value == other.Value;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is SimulationEventId && Equals((SimulationEventId)obj);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return Value.GetHashCode();
        }

        /// <inheritdoc />
        public int CompareTo(SimulationEventId other)
        {
            return Value.CompareTo(other.Value);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return ToHexString();
        }

        /// <summary>Determines whether two event identifiers contain the same value.</summary>
        /// <param name="left">First identifier.</param>
        /// <param name="right">Second identifier.</param>
        /// <returns>True when the identifiers are equal.</returns>
        public static bool operator ==(SimulationEventId left, SimulationEventId right)
        {
            return left.Equals(right);
        }

        /// <summary>Determines whether two event identifiers contain different values.</summary>
        /// <param name="left">First identifier.</param>
        /// <param name="right">Second identifier.</param>
        /// <returns>True when the identifiers are not equal.</returns>
        public static bool operator !=(SimulationEventId left, SimulationEventId right)
        {
            return !left.Equals(right);
        }
    }
}

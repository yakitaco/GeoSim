using System;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Identifies one configured virtual sensor.</summary>
    public readonly struct SensorId : IEquatable<SensorId>, IComparable<SensorId>
    {
        /// <summary>Initializes a canonical sensor identifier.</summary>
        /// <param name="value">Lowercase ASCII identifier.</param>
        public SensorId(string value)
        {
            if (!IsValidValue(value))
            {
                throw new ArgumentException("Sensor identifiers must be canonical lowercase ASCII strings of at most 64 characters.", nameof(value));
            }

            Value = value;
        }

        /// <summary>Gets the canonical identifier text.</summary>
        public string Value { get; }

        /// <summary>Returns whether the string is a canonical identifier.</summary>
        public static bool IsValidValue(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64 || !IsAlphaNumeric(value[0]))
            {
                return false;
            }

            for (int index = 1; index < value.Length; index++)
            {
                char character = value[index];
                if (!IsAlphaNumeric(character) && character != '.' && character != '_' && character != '-')
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Gets whether this value contains a valid identifier.</summary>
        public bool IsValid { get { return IsValidValue(Value); } }

        /// <inheritdoc />
        public int CompareTo(SensorId other)
        {
            return string.CompareOrdinal(Value, other.Value);
        }

        /// <inheritdoc />
        public bool Equals(SensorId other)
        {
            return string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is SensorId && Equals((SensorId)obj);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Value ?? string.Empty;
        }

        /// <summary>Compares two sensor identifiers for equality.</summary>
        public static bool operator ==(SensorId left, SensorId right)
        {
            return left.Equals(right);
        }

        /// <summary>Compares two sensor identifiers for inequality.</summary>
        public static bool operator !=(SensorId left, SensorId right)
        {
            return !left.Equals(right);
        }

        private static bool IsAlphaNumeric(char value)
        {
            return value >= 'a' && value <= 'z' || value >= '0' && value <= '9';
        }
    }
}

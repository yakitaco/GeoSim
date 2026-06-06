using System;
using System.Collections.Generic;
using GeoSim.Configuration;

namespace GeoSim.Core
{
    /// <summary>
    /// Creates and retains deterministic xoshiro256** streams for a simulation world.
    /// </summary>
    public sealed class SeededRandom
    {
        private readonly ulong _masterSeed;
        private readonly Dictionary<string, IRandomStream> _streams = new Dictionary<string, IRandomStream>(StringComparer.Ordinal);

        /// <summary>Initializes named random streams from the configured master seed.</summary>
        /// <param name="masterSeed">Unsigned 64-bit master seed.</param>
        public SeededRandom(ulong masterSeed)
        {
            _masterSeed = masterSeed;
        }

        /// <summary>Initializes named random streams from general configuration.</summary>
        /// <param name="generalConfig">Validated general configuration.</param>
        public SeededRandom(GeneralConfig generalConfig)
            : this((generalConfig ?? throw new ArgumentNullException(nameof(generalConfig))).MasterSeed)
        {
        }

        /// <summary>Gets the retained random stream for a fixed lowercase ASCII key.</summary>
        /// <param name="streamKey">Stable key such as <c>scenario.spawn</c>.</param>
        /// <returns>The same stream instance for repeated requests using the same key.</returns>
        /// <exception cref="ArgumentException">The key is empty or contains unsupported characters.</exception>
        public IRandomStream GetStream(string streamKey)
        {
            ValidateStreamKey(streamKey);
            IRandomStream stream;
            if (_streams.TryGetValue(streamKey, out stream))
            {
                return stream;
            }

            ulong state = Fnv1a64(streamKey) ^ _masterSeed;
            var created = new Xoshiro256StarStar(state);
            _streams.Add(streamKey, created);
            return created;
        }

        private static void ValidateStreamKey(string streamKey)
        {
            if (string.IsNullOrEmpty(streamKey))
            {
                throw new ArgumentException("A non-empty lowercase ASCII stream key is required.", nameof(streamKey));
            }

            foreach (char character in streamKey)
            {
                bool allowed = (character >= 'a' && character <= 'z')
                    || (character >= '0' && character <= '9')
                    || character == '.'
                    || character == '_'
                    || character == '-';
                if (!allowed)
                {
                    throw new ArgumentException("Stream keys may contain only lowercase ASCII letters, digits, dot, underscore, or hyphen.", nameof(streamKey));
                }
            }
        }

        private static ulong Fnv1a64(string text)
        {
            const ulong offsetBasis = 0xCBF29CE484222325UL;
            const ulong prime = 0x00000100000001B3UL;
            ulong hash = offsetBasis;
            for (int index = 0; index < text.Length; index++)
            {
                hash ^= (byte)text[index];
                hash *= prime;
            }

            return hash;
        }

        private sealed class Xoshiro256StarStar : IRandomStream
        {
            private ulong _state0;
            private ulong _state1;
            private ulong _state2;
            private ulong _state3;

            public Xoshiro256StarStar(ulong splitMixState)
            {
                _state0 = NextSplitMix64(ref splitMixState);
                _state1 = NextSplitMix64(ref splitMixState);
                _state2 = NextSplitMix64(ref splitMixState);
                _state3 = NextSplitMix64(ref splitMixState);
            }

            public uint NextUInt32()
            {
                return (uint)NextUInt64();
            }

            public double NextUnitDouble()
            {
                return (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
            }

            public int NextInt(int minInclusive, int maxExclusive)
            {
                if (maxExclusive <= minInclusive)
                {
                    throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The exclusive upper bound must be greater than the lower bound.");
                }

                ulong range = (ulong)((long)maxExclusive - minInclusive);
                ulong domain = 1UL << 32;
                ulong limit = domain - (domain % range);
                ulong value;
                do
                {
                    value = NextUInt32();
                }
                while (value >= limit);

                return (int)(minInclusive + (long)(value % range));
            }

            public double NextDouble(double minInclusive, double maxExclusive)
            {
                if (double.IsNaN(minInclusive) || double.IsInfinity(minInclusive)
                    || double.IsNaN(maxExclusive) || double.IsInfinity(maxExclusive)
                    || maxExclusive <= minInclusive)
                {
                    throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Finite bounds must define a non-empty increasing interval.");
                }

                double unit = NextUnitDouble();
                double difference = maxExclusive - minInclusive;
                double value = double.IsInfinity(difference)
                    ? (minInclusive * (1.0 - unit)) + (maxExclusive * unit)
                    : minInclusive + (difference * unit);

                if (value >= maxExclusive)
                {
                    value = NextDown(maxExclusive);
                }

                if (value < minInclusive)
                {
                    value = minInclusive;
                }

                return value;
            }

            private ulong NextUInt64()
            {
                ulong result = RotateLeft(_state1 * 5UL, 7) * 9UL;
                ulong temporary = _state1 << 17;

                _state2 ^= _state0;
                _state3 ^= _state1;
                _state1 ^= _state2;
                _state0 ^= _state3;
                _state2 ^= temporary;
                _state3 = RotateLeft(_state3, 45);
                return result;
            }

            private static ulong NextSplitMix64(ref ulong state)
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong value = state;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }

            private static ulong RotateLeft(ulong value, int count)
            {
                return (value << count) | (value >> (64 - count));
            }

            private static double NextDown(double value)
            {
                if (value == double.NegativeInfinity)
                {
                    return value;
                }

                if (value == 0.0)
                {
                    return -double.Epsilon;
                }

                long bits = BitConverter.DoubleToInt64Bits(value);
                bits += value > 0.0 ? -1L : 1L;
                return BitConverter.Int64BitsToDouble(bits);
            }
        }
    }
}

namespace GeoSim.Core
{
    /// <summary>
    /// Provides deterministic non-cryptographic random values from one named stream.
    /// </summary>
    public interface IRandomStream
    {
        /// <summary>Returns the next unsigned 32-bit value.</summary>
        uint NextUInt32();

        /// <summary>Returns a value in the half-open interval [0, 1).</summary>
        double NextUnitDouble();

        /// <summary>Returns an integer in the half-open interval [minInclusive, maxExclusive).</summary>
        int NextInt(int minInclusive, int maxExclusive);

        /// <summary>Returns a finite value in the half-open interval [minInclusive, maxExclusive).</summary>
        double NextDouble(double minInclusive, double maxExclusive);
    }
}

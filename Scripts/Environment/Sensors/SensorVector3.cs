using System;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Stores a finite three-dimensional value without a Unity dependency.</summary>
    public readonly struct SensorVector3
    {
        /// <summary>Initializes a finite vector.</summary>
        public SensorVector3(double x, double y, double z)
        {
            EnsureFinite(x, nameof(x));
            EnsureFinite(y, nameof(y));
            EnsureFinite(z, nameof(z));
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>Gets the X component.</summary>
        public double X { get; }
        /// <summary>Gets the Y component.</summary>
        public double Y { get; }
        /// <summary>Gets the Z component.</summary>
        public double Z { get; }

        private static void EnsureFinite(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName, "Vector components must be finite.");
            }
        }
    }
}

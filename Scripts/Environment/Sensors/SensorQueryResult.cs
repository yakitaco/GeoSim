using System;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Reports a virtual query outcome without retaining Physics objects.</summary>
    public sealed class SensorQueryResult
    {
        private SensorQueryResult(SensorQueryStatus status, RawSensorReturn rawReturn, string errorCode)
        {
            if (status == SensorQueryStatus.Contact && rawReturn == null)
            {
                throw new ArgumentException("A contact result requires a scalar return.", nameof(rawReturn));
            }

            if (status != SensorQueryStatus.Contact && rawReturn != null)
            {
                throw new ArgumentException("Only contact results may contain a scalar return.", nameof(rawReturn));
            }

            if (status == SensorQueryStatus.Faulted && string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("A faulted result requires a safe error code.", nameof(errorCode));
            }

            Status = status;
            RawReturn = rawReturn;
            ErrorCode = errorCode;
        }

        /// <summary>Gets the query outcome.</summary>
        public SensorQueryStatus Status { get; }
        /// <summary>Gets the approved scalar contact data, when present.</summary>
        public RawSensorReturn RawReturn { get; }
        /// <summary>Gets an optional diagnostic code without exception details.</summary>
        public string ErrorCode { get; }

        /// <summary>Creates a classified contact result.</summary>
        public static SensorQueryResult Contact(RawSensorReturn rawReturn)
        {
            return new SensorQueryResult(SensorQueryStatus.Contact, rawReturn ?? throw new ArgumentNullException(nameof(rawReturn)), null);
        }

        /// <summary>Creates a no-contact result.</summary>
        public static SensorQueryResult NoContact()
        {
            return new SensorQueryResult(SensorQueryStatus.NoContact, null, null);
        }

        /// <summary>Creates a terrain occlusion result.</summary>
        public static SensorQueryResult OccludedByTerrain()
        {
            return new SensorQueryResult(SensorQueryStatus.OccludedByTerrain, null, null);
        }

        /// <summary>Creates an invalid-pose result.</summary>
        public static SensorQueryResult InvalidPose()
        {
            return new SensorQueryResult(SensorQueryStatus.InvalidPose, null, null);
        }

        /// <summary>Creates an unclassified-contact result.</summary>
        public static SensorQueryResult UnclassifiedContact()
        {
            return new SensorQueryResult(SensorQueryStatus.UnclassifiedContact, null, null);
        }

        /// <summary>Creates a Physics-boundary fault result.</summary>
        public static SensorQueryResult Faulted(string errorCode)
        {
            return new SensorQueryResult(SensorQueryStatus.Faulted, null, errorCode);
        }
    }
}

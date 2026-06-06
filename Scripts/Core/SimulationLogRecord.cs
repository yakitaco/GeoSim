using System;

namespace GeoSim.Core
{
    /// <summary>
    /// Stores one immutable structured simulation log entry.
    /// </summary>
    public sealed class SimulationLogRecord
    {
        internal SimulationLogRecord(
            double simulationTimeSeconds,
            long tickIndex,
            SimulationLogLevel level,
            SimulationLogCategory category,
            string source,
            EntityId? sourceId,
            SimulationEventId? eventId,
            string code,
            string message,
            Exception exception)
        {
            SimulationTimeSeconds = simulationTimeSeconds;
            TickIndex = tickIndex;
            Level = level;
            Category = category;
            Source = source;
            SourceId = sourceId;
            EventId = eventId;
            Code = code;
            Message = message;
            Exception = exception;
        }

        /// <summary>Gets simulation time in seconds.</summary>
        public double SimulationTimeSeconds { get; }

        /// <summary>Gets the current simulation tick index.</summary>
        public long TickIndex { get; }

        /// <summary>Gets the severity.</summary>
        public SimulationLogLevel Level { get; }

        /// <summary>Gets the diagnostic category.</summary>
        public SimulationLogCategory Category { get; }

        /// <summary>Gets the source service or class.</summary>
        public string Source { get; }

        /// <summary>Gets the optional source entity identifier.</summary>
        public EntityId? SourceId { get; }

        /// <summary>Gets the optional related event identifier.</summary>
        public SimulationEventId? EventId { get; }

        /// <summary>Gets the stable diagnostic code.</summary>
        public string Code { get; }

        /// <summary>Gets the concise diagnostic message.</summary>
        public string Message { get; }

        /// <summary>Gets the optional exception.</summary>
        public Exception Exception { get; }
    }

    /// <summary>Defines a destination for structured simulation log records.</summary>
    public interface ISimulationLogSink
    {
        /// <summary>Writes one structured record.</summary>
        /// <param name="record">Record to write.</param>
        void Write(SimulationLogRecord record);
    }
}

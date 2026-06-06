using System;

namespace GeoSim.Core
{
    /// <summary>
    /// Creates structured log records with the current simulation time.
    /// </summary>
    public sealed class SimulationLogger
    {
        private readonly SimulationClock _clock;
        private readonly ISimulationLogSink _sink;
        private readonly SimulationLogLevel _minimumLogLevel;

        /// <summary>Initializes the logger with a sink, clock, and minimum level.</summary>
        public SimulationLogger(
            SimulationClock clock,
            ISimulationLogSink sink,
            SimulationLogLevel minimumLogLevel)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _minimumLogLevel = minimumLogLevel;
        }

        /// <summary>Writes a structured log record when it meets the configured minimum level.</summary>
        /// <param name="level">Severity.</param>
        /// <param name="category">Diagnostic category.</param>
        /// <param name="source">Non-empty source name.</param>
        /// <param name="code">Stable diagnostic code.</param>
        /// <param name="message">Human-readable message.</param>
        /// <param name="sourceId">Optional entity identifier.</param>
        /// <param name="eventId">Optional event identifier.</param>
        /// <param name="exception">Optional exception.</param>
        public void Log(
            SimulationLogLevel level,
            SimulationLogCategory category,
            string source,
            string code,
            string message,
            EntityId? sourceId = null,
            SimulationEventId? eventId = null,
            Exception exception = null)
        {
            if (level < _minimumLogLevel)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(source))
            {
                throw new ArgumentException("A log source is required.", nameof(source));
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("A stable log code is required.", nameof(code));
            }

            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            _sink.Write(new SimulationLogRecord(
                _clock.SimulationTimeSeconds,
                _clock.TickIndex,
                level,
                category,
                source,
                sourceId,
                eventId,
                code,
                message,
                exception));
        }
    }
}

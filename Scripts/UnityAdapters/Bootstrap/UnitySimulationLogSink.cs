using GeoSim.Core;
using UnityEngine;

namespace GeoSim.UnityAdapters.Bootstrap
{
    /// <summary>
    /// Writes structured simulation diagnostics to the Unity Console.
    /// </summary>
    public sealed class UnitySimulationLogSink : ISimulationLogSink
    {
        /// <inheritdoc />
        public void Write(SimulationLogRecord record)
        {
            if (record == null)
            {
                Debug.LogError("GeoSim log sink received a null record.");
                return;
            }

            string text = string.Format(
                "[GeoSim][{0}][{1}][{2:0.000}s][Tick {3}] {4}: {5}",
                record.Level,
                record.Category,
                record.SimulationTimeSeconds,
                record.TickIndex,
                record.Code,
                record.Message);

            if (record.Exception != null)
            {
                text += "\n" + record.Exception;
            }

            switch (record.Level)
            {
                case SimulationLogLevel.Error:
                    Debug.LogError(text);
                    break;
                case SimulationLogLevel.Warning:
                    Debug.LogWarning(text);
                    break;
                default:
                    Debug.Log(text);
                    break;
            }
        }
    }
}

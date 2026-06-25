using System;
using System.IO;
using GeoSim.Domain.Scenario;

namespace GeoSim.UnityAdapters.Scenario
{
    /// <summary>Reads Scenario JSON from the configured persistent data directory.</summary>
    public sealed class ScenarioFileStorage : IScenarioStorage
    {
        private readonly string _directoryPath;

        /// <summary>Initializes the persistent Scenario directory.</summary>
        /// <param name="persistentDataPath">Unity persistent data path.</param>
        public ScenarioFileStorage(string persistentDataPath)
        {
            if (string.IsNullOrWhiteSpace(persistentDataPath))
            {
                throw new ArgumentException("A persistent data path is required.", nameof(persistentDataPath));
            }

            _directoryPath = Path.Combine(persistentDataPath, "GeoSim", "Scenarios");
        }

        /// <inheritdoc />
        public string ReadAllText(string scenarioId)
        {
            return File.ReadAllText(GetPath(scenarioId));
        }

        private string GetPath(string scenarioId)
        {
            if (!ScenarioValidator.IsStableIdentifier(scenarioId))
            {
                throw new ArgumentException("Scenario identifier does not match the stable identifier grammar.", nameof(scenarioId));
            }

            return Path.Combine(_directoryPath, scenarioId + ".json");
        }
    }
}

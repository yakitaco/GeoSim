using System;
using System.Collections.Generic;
using System.IO;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Defines the read-only Scenario document storage boundary.</summary>
    public interface IScenarioStorage
    {
        /// <summary>Reads one complete scenario document.</summary>
        string ReadAllText(string scenarioId);
    }

    /// <summary>Describes the outcome of loading an authored Scenario.</summary>
    public enum ScenarioLoadStatus
    {
        Loaded,
        InvalidIdentifier,
        Missing,
        UnsupportedVersion,
        InvalidDocument,
        StorageFailure
    }

    /// <summary>Contains one typed Scenario loading result.</summary>
    public sealed class ScenarioLoadResult
    {
        internal ScenarioLoadResult(ScenarioDefinition definition, ScenarioLoadStatus status, string issueCode, string message)
        {
            Definition = definition;
            Status = status;
            IssueCode = issueCode;
            Message = message;
        }

        /// <summary>Gets the loaded immutable Scenario, or null when loading failed.</summary>
        public ScenarioDefinition Definition { get; }

        /// <summary>Gets the loading outcome.</summary>
        public ScenarioLoadStatus Status { get; }

        /// <summary>Gets the stable diagnostic code, or null when loaded.</summary>
        public string IssueCode { get; }

        /// <summary>Gets the diagnostic message, or null when loaded.</summary>
        public string Message { get; }

        /// <summary>Gets whether a Scenario was loaded successfully.</summary>
        public bool IsSuccess { get { return Status == ScenarioLoadStatus.Loaded && Definition != null; } }
    }

    /// <summary>Loads strict Scenario documents through a storage port.</summary>
    public sealed class ScenarioRepository
    {
        private readonly IScenarioStorage _storage;
        private readonly ScenarioJsonCodec _codec;

        /// <summary>Initializes the repository.</summary>
        /// <param name="storage">Scenario storage port.</param>
        /// <param name="codec">Strict Scenario JSON codec.</param>
        public ScenarioRepository(IScenarioStorage storage, ScenarioJsonCodec codec)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }

        /// <summary>Loads one Scenario document without silently substituting another.</summary>
        /// <param name="scenarioId">Stable Scenario identifier.</param>
        /// <returns>A typed load result.</returns>
        public ScenarioLoadResult Load(string scenarioId)
        {
            if (!ScenarioValidator.IsStableIdentifier(scenarioId))
            {
                return Failure(ScenarioLoadStatus.InvalidIdentifier, "scenario.id.invalid", "Scenario identifier does not match the stable identifier grammar.");
            }

            try
            {
                string jsonText = _storage.ReadAllText(scenarioId);
                ScenarioDefinition definition = _codec.Deserialize(jsonText);
                if (!string.Equals(definition.ScenarioId, scenarioId, StringComparison.Ordinal))
                {
                    return Failure(ScenarioLoadStatus.InvalidDocument, "scenario.id.mismatch", "The Scenario document identifier does not match the selected identifier.");
                }

                return new ScenarioLoadResult(definition, ScenarioLoadStatus.Loaded, null, null);
            }
            catch (UnsupportedScenarioVersionException exception)
            {
                return Failure(ScenarioLoadStatus.UnsupportedVersion, "scenario.version.unsupported", exception.Message);
            }
            catch (FormatException exception)
            {
                return Failure(ScenarioLoadStatus.InvalidDocument, "scenario.document.invalid", exception.Message);
            }
            catch (FileNotFoundException)
            {
                return Failure(ScenarioLoadStatus.Missing, "scenario.storage.missing", "The selected Scenario document does not exist.");
            }
            catch (DirectoryNotFoundException)
            {
                return Failure(ScenarioLoadStatus.Missing, "scenario.storage.missing", "The selected Scenario document does not exist.");
            }
            catch (IOException exception)
            {
                return Failure(ScenarioLoadStatus.StorageFailure, "scenario.storage.readFailed", exception.Message);
            }
            catch (UnauthorizedAccessException exception)
            {
                return Failure(ScenarioLoadStatus.StorageFailure, "scenario.storage.accessDenied", exception.Message);
            }
        }

        private static ScenarioLoadResult Failure(ScenarioLoadStatus status, string issueCode, string message)
        {
            return new ScenarioLoadResult(null, status, issueCode, message);
        }
    }
}

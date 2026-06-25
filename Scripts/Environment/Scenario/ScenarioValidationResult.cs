using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using GeoSim.Domain.Entities;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Describes one scenario validation issue.</summary>
    public sealed class ScenarioValidationIssue
    {
        /// <summary>Initializes one path-specific validation issue.</summary>
        public ScenarioValidationIssue(string path, string code, string message)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Code = code ?? throw new ArgumentNullException(nameof(code));
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        /// <summary>Gets the scenario data path.</summary>
        public string Path { get; }

        /// <summary>Gets the stable issue code.</summary>
        public string Code { get; }

        /// <summary>Gets the human-readable issue message.</summary>
        public string Message { get; }
    }

    /// <summary>Contains the validated scenario plan or validation issues.</summary>
    public sealed class ScenarioValidationResult
    {
        internal ScenarioValidationResult(ScenarioPlan plan, IList<ScenarioValidationIssue> issues)
        {
            Plan = plan;
            Issues = new List<ScenarioValidationIssue>(issues).AsReadOnly();
        }

        /// <summary>Gets the validated immutable plan, or null when invalid.</summary>
        public ScenarioPlan Plan { get; }

        /// <summary>Gets immutable validation issues.</summary>
        public IReadOnlyList<ScenarioValidationIssue> Issues { get; }

        /// <summary>Gets whether the scenario is valid.</summary>
        public bool IsValid { get { return Plan != null && Issues.Count == 0; } }
    }

    /// <summary>Contains domain-ready scenario definitions after validation.</summary>
    public sealed class ScenarioPlan
    {
        internal ScenarioPlan(
            ScenarioDefinition definition,
            IDictionary<string, EntityDefinition> entityDefinitions,
            IDictionary<MovementProfileId, MovementProfileDefinition> movementProfiles,
            IReadOnlyList<ValidatedScenarioInstance> instances)
        {
            Definition = definition;
            EntityDefinitions = new ReadOnlyDictionary<string, EntityDefinition>(
                new Dictionary<string, EntityDefinition>(entityDefinitions, StringComparer.Ordinal));
            MovementProfiles = new ReadOnlyDictionary<MovementProfileId, MovementProfileDefinition>(
                new Dictionary<MovementProfileId, MovementProfileDefinition>(movementProfiles));
            Instances = instances;
        }

        /// <summary>Gets the immutable source scenario.</summary>
        public ScenarioDefinition Definition { get; }

        /// <summary>Gets validated domain definitions by stable key.</summary>
        public IReadOnlyDictionary<string, EntityDefinition> EntityDefinitions { get; }

        /// <summary>Gets validated movement profiles by ID.</summary>
        public IReadOnlyDictionary<MovementProfileId, MovementProfileDefinition> MovementProfiles { get; }

        /// <summary>Gets validated instances in source order.</summary>
        public IReadOnlyList<ValidatedScenarioInstance> Instances { get; }
    }

    /// <summary>Contains one validated scenario instance with effective initial coordinates.</summary>
    public sealed class ValidatedScenarioInstance
    {
        internal ValidatedScenarioInstance(ScenarioEntityInstance definition, GeoSim.Geography.GeoCoordinate initialPosition, int sourceIndex)
        {
            Definition = definition;
            InitialPosition = initialPosition;
            SourceIndex = sourceIndex;
        }

        /// <summary>Gets the authored instance definition.</summary>
        public ScenarioEntityInstance Definition { get; }

        /// <summary>Gets the effective initial position after ground snap.</summary>
        public GeoSim.Geography.GeoCoordinate InitialPosition { get; }

        /// <summary>Gets the stable source-array index used for deterministic ties.</summary>
        public int SourceIndex { get; }
    }
}

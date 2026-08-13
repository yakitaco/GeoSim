using System;
using System.Collections.Generic;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Loads, validates, migrates, and persists the active configuration.
    /// </summary>
    public sealed class ConfigRepository
    {
        private readonly IConfigStorage _storage;
        private readonly IConfigJsonCodec _codec;
        private readonly ConfigValidator _validator;
        private readonly GeoSimDefaultConfig _defaults;
        private readonly ConfigMigration _migration;

        /// <summary>Initializes a repository with explicit storage and codec dependencies.</summary>
        public ConfigRepository(
            IConfigStorage storage,
            IConfigJsonCodec codec,
            ConfigValidator validator,
            GeoSimDefaultConfig defaults,
            ConfigMigration migration)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
            _migration = migration ?? throw new ArgumentNullException(nameof(migration));
        }

        /// <summary>
        /// Loads an existing configuration or creates defaults when no file exists.
        /// </summary>
        /// <returns>A usable configuration and explicit recovery diagnostics.</returns>
        public ConfigLoadResult LoadOrCreate()
        {
            var issues = new List<ConfigIssue>();
            bool exists;
            try
            {
                exists = _storage.Exists();
            }
            catch (Exception exception)
            {
                issues.Add(StorageIssue("config.storage.existsFailed", exception));
                return RecoveredDefaults(issues, ConfigLoadStatus.RecoveredWithDefaults, false);
            }

            if (!exists)
            {
                GeoSimConfig defaults = _defaults.CreateDefaults();
                ConfigValidationResult validation = _validator.ValidateAndNormalize(defaults);
                issues.AddRange(validation.Issues);
                if (!validation.IsValid)
                {
                    return new ConfigLoadResult(
                        validation.NormalizedConfig,
                        ConfigLoadStatus.Failed,
                        false,
                        true,
                        false,
                        false,
                        false,
                        issues);
                }

                ConfigSaveResult saveResult = Save(validation.NormalizedConfig);
                issues.AddRange(saveResult.Issues);
                return new ConfigLoadResult(
                    validation.NormalizedConfig,
                    ConfigLoadStatus.CreatedFromDefaults,
                    true,
                    true,
                    false,
                    true,
                    saveResult.Succeeded,
                    issues);
            }

            string jsonText;
            try
            {
                jsonText = _storage.ReadAllText();
            }
            catch (Exception exception)
            {
                issues.Add(StorageIssue("config.storage.readFailed", exception));
                return RecoveredDefaults(issues, ConfigLoadStatus.RecoveredWithDefaults, false);
            }

            GeoSimConfig parsed;
            IReadOnlyList<string> unknownKeys;
            try
            {
                ConfigJsonCodec builtInCodec = _codec as ConfigJsonCodec;
                if (builtInCodec != null)
                {
                    ConfigJsonCodec.ConfigDecodeResult detailed = builtInCodec.DeserializeDetailed(jsonText);
                    parsed = detailed.Config;
                    unknownKeys = detailed.UnknownKeys;
                    issues.AddRange(detailed.Issues);
                }
                else
                {
                    parsed = _codec.Deserialize(jsonText, out unknownKeys);
                    foreach (string unknownKey in unknownKeys)
                    {
                        issues.Add(new ConfigIssue(
                            unknownKey,
                            "config.key.unknown",
                            ConfigIssueSeverity.Warning,
                            "Unknown configuration key was ignored."));
                    }
                }
            }
            catch (Exception exception)
            {
                issues.Add(StorageIssue("config.json.invalid", exception));
                return RecoveredDefaults(issues, ConfigLoadStatus.RecoveredWithDefaults, false);
            }

            ConfigMigrationResult migration = _migration.Migrate(parsed);
            issues.AddRange(migration.Issues);
            if (!migration.IsSuccess)
            {
                ConfigLoadStatus status = parsed.SchemaVersion > ConfigMigration.CurrentSchemaVersion
                    ? ConfigLoadStatus.UnsupportedVersion
                    : ConfigLoadStatus.RecoveredWithDefaults;
                return RecoveredDefaults(issues, status, false);
            }

            ConfigValidationResult validated = _validator.ValidateAndNormalize(migration.Config);
            issues.AddRange(validated.Issues);
            bool sensorConfigurationFailed = HasBlockingSectionIssue(issues, "sensors");
            bool trackingConfigurationFailed = HasBlockingSectionIssue(issues, "tracking")
                || HasBlockingSectionIssue(issues, "communication");
            bool engagementConfigurationFailed = HasBlockingSectionIssue(issues, "command")
                || HasBlockingSectionIssue(issues, "launcher")
                || HasBlockingSectionIssue(issues, "mission")
                || HasBlockingSectionIssue(issues, "gameRule")
                || HasIssueCode(issues, "config.engagement.incomplete");
            bool recovered = issues.Count > 0 || !validated.IsValid || migration.IsMigrated;
            bool canStart = !sensorConfigurationFailed && !trackingConfigurationFailed && !engagementConfigurationFailed;
            return new ConfigLoadResult(
                validated.NormalizedConfig,
                sensorConfigurationFailed || trackingConfigurationFailed || engagementConfigurationFailed
                    ? ConfigLoadStatus.Failed
                    : recovered ? ConfigLoadStatus.RecoveredWithDefaults : ConfigLoadStatus.Loaded,
                canStart,
                false,
                migration.IsMigrated,
                false,
                false,
                issues);
        }

        private static bool HasBlockingSectionIssue(IEnumerable<ConfigIssue> issues, string section)
        {
            foreach (ConfigIssue issue in issues)
            {
                if (!issue.KeyPath.StartsWith(section, StringComparison.Ordinal))
                {
                    continue;
                }

                if (issue.Severity == ConfigIssueSeverity.Error
                    || string.Equals(issue.IssueCode, "config.section.invalid", StringComparison.Ordinal)
                    || string.Equals(issue.IssueCode, "config.value.invalidType", StringComparison.Ordinal)
                    || string.Equals(issue.IssueCode, "config.value.outOfRange", StringComparison.Ordinal)
                    || string.Equals(issue.IssueCode, "config.value.invalid", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasIssueCode(IEnumerable<ConfigIssue> issues, string issueCode)
        {
            foreach (ConfigIssue issue in issues)
            {
                if (string.Equals(issue.IssueCode, issueCode, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Validates and atomically persists a configuration.
        /// </summary>
        /// <param name="config">Configuration to save.</param>
        /// <returns>Save status and diagnostics.</returns>
        public ConfigSaveResult Save(GeoSimConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            ConfigValidationResult validation = _validator.ValidateAndNormalize(config);
            var issues = new List<ConfigIssue>(validation.Issues);
            if (!validation.IsValid)
            {
                issues.Add(new ConfigIssue(
                    string.Empty,
                    "config.save.validationFailed",
                    ConfigIssueSeverity.Error,
                    "Configuration was not saved because validation required recovery."));
                return new ConfigSaveResult(false, issues);
            }

            try
            {
                string jsonText = _codec.Serialize(validation.NormalizedConfig);
                _storage.WriteAtomically(jsonText);
                return new ConfigSaveResult(true, issues);
            }
            catch (Exception exception)
            {
                issues.Add(StorageIssue("config.storage.writeFailed", exception));
                return new ConfigSaveResult(false, issues);
            }
        }

        private ConfigLoadResult RecoveredDefaults(
            IList<ConfigIssue> issues,
            ConfigLoadStatus status,
            bool saveAttempted)
        {
            GeoSimConfig defaults = _defaults.CreateDefaults();
            ConfigValidationResult validation = _validator.ValidateAndNormalize(defaults);
            foreach (ConfigIssue issue in validation.Issues)
            {
                issues.Add(issue);
            }

            return new ConfigLoadResult(
                validation.NormalizedConfig,
                validation.IsValid ? status : ConfigLoadStatus.Failed,
                validation.IsValid,
                false,
                false,
                saveAttempted,
                false,
                new List<ConfigIssue>(issues));
        }

        private static ConfigIssue StorageIssue(string code, Exception exception)
        {
            return new ConfigIssue(
                string.Empty,
                code,
                ConfigIssueSeverity.Error,
                exception.GetType().Name + ": " + exception.Message);
        }
    }
}

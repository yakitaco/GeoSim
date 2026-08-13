using System.Collections.Generic;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Applies supported sequential configuration schema migrations.
    /// </summary>
    public sealed class ConfigMigration
    {
        /// <summary>Gets the newest supported configuration schema.</summary>
        public const int CurrentSchemaVersion = 4;

        /// <summary>
        /// Migrates a configuration to the current schema version.
        /// </summary>
        /// <param name="source">Configuration to migrate.</param>
        /// <returns>Migration status and diagnostics.</returns>
        public ConfigMigrationResult Migrate(GeoSimConfig source)
        {
            if (source == null)
            {
                return Failure(0, "A configuration document is required.");
            }

            if (source.SchemaVersion < 1 || source.SchemaVersion > CurrentSchemaVersion)
            {
                return Failure(source.SchemaVersion, "No migration path is defined for this schema version.");
            }

            var config = source.Copy();
            bool migrated = false;
            var issues = new List<ConfigIssue>();
            GeoSimConfig defaults = new GeoSimDefaultConfig().CreateDefaults();
            while (config.SchemaVersion < CurrentSchemaVersion)
            {
                if (config.SchemaVersion == 1)
                {
                    if (config.Sensors == null)
                    {
                        config.Sensors = defaults.Sensors.Copy();
                    }

                    config.SchemaVersion = 2;
                    migrated = true;
                    continue;
                }

                if (config.SchemaVersion == 2)
                {
                    if (config.Tracking == null)
                    {
                        config.Tracking = defaults.Tracking.Copy();
                    }

                    if (config.Communication == null)
                    {
                        config.Communication = defaults.Communication.Copy();
                    }

                    config.SchemaVersion = 3;
                    migrated = true;
                    continue;
                }

                if (config.SchemaVersion == 3)
                {
                    if (config.Command == null)
                    {
                        config.Command = defaults.Command.Copy();
                    }

                    if (config.Launcher == null)
                    {
                        config.Launcher = defaults.Launcher.Copy();
                    }

                    if (config.Mission == null)
                    {
                        config.Mission = defaults.Mission.Copy();
                    }

                    if (config.GameRule == null)
                    {
                        config.GameRule = defaults.GameRule.Copy();
                    }

                    config.SchemaVersion = 4;
                    migrated = true;
                    continue;
                }

                return Failure(source.SchemaVersion, "No migration path is defined for this schema version.");
            }

            return new ConfigMigrationResult(
                config,
                source.SchemaVersion,
                CurrentSchemaVersion,
                true,
                migrated,
                issues);
        }

        private static ConfigMigrationResult Failure(int sourceVersion, string message)
        {
            var issues = new List<ConfigIssue>
            {
                new ConfigIssue(
                    "schemaVersion",
                    "config.migration.unsupported",
                    ConfigIssueSeverity.Error,
                    message)
            };
            return new ConfigMigrationResult(null, sourceVersion, CurrentSchemaVersion, false, false, issues);
        }
    }
}

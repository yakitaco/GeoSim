using System.Collections.Generic;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Applies supported sequential configuration schema migrations.
    /// </summary>
    public sealed class ConfigMigration
    {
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

            if (source.SchemaVersion == 1)
            {
                return new ConfigMigrationResult(source.Copy(), 1, 1, true, false, new List<ConfigIssue>());
            }

            return Failure(source.SchemaVersion, "No migration path is defined for this schema version.");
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
            return new ConfigMigrationResult(null, sourceVersion, 1, false, false, issues);
        }
    }
}

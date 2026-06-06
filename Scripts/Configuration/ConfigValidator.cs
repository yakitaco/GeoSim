using System;
using System.Collections.Generic;
using GeoSim.Geography;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Validates configuration and replaces invalid values with approved defaults.
    /// </summary>
    public sealed class ConfigValidator
    {
        private readonly GeoSimDefaultConfig _defaults;

        /// <summary>Initializes the validator.</summary>
        /// <param name="defaults">Default configuration factory.</param>
        public ConfigValidator(GeoSimDefaultConfig defaults)
        {
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
        }

        /// <summary>
        /// Validates and normalizes a configuration without mutating the supplied instance.
        /// </summary>
        /// <param name="config">Configuration to validate.</param>
        /// <returns>A normalized copy and the issues found.</returns>
        /// <exception cref="ArgumentNullException">The configuration is null.</exception>
        public ConfigValidationResult ValidateAndNormalize(GeoSimConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            GeoSimConfig normalized = config.Copy();
            GeoSimConfig defaults = _defaults.CreateDefaults();
            var issues = new List<ConfigIssue>();
            bool isValid = true;

            if (normalized.SchemaVersion != 1)
            {
                AddError(issues, "schemaVersion", "config.version.unsupported", "Only schema version 1 is supported.");
                normalized.SchemaVersion = defaults.SchemaVersion;
                isValid = false;
            }

            if (normalized.General == null)
            {
                AddWarning(issues, "general", "config.section.missing", "The general section was replaced with defaults.");
                normalized.General = defaults.General;
            }

            if (!IsValidLogLevel(normalized.General.MinimumLogLevel))
            {
                AddWarning(issues, "general.minimumLogLevel", "config.value.invalid", "The log level was replaced with its default.");
                normalized.General.MinimumLogLevel = defaults.General.MinimumLogLevel;
                isValid = false;
            }

            if (normalized.Simulation == null)
            {
                AddWarning(issues, "simulation", "config.section.missing", "The simulation section was replaced with defaults.");
                normalized.Simulation = defaults.Simulation;
            }

            ValidateSimulation(normalized.Simulation, defaults.Simulation, issues, ref isValid);

            if (normalized.Geography == null)
            {
                AddWarning(issues, "geography", "config.section.missing", "The geography section was replaced with defaults.");
                normalized.Geography = defaults.Geography;
            }
            else if (normalized.Geography.ReferenceOrigin == null)
            {
                AddWarning(issues, "geography.referenceOrigin", "config.value.missing", "The reference origin was replaced with its default.");
                normalized.Geography.ReferenceOrigin = defaults.Geography.ReferenceOrigin;
                isValid = false;
            }

            if (normalized.Rendering == null)
            {
                AddWarning(issues, "rendering", "config.section.missing", "The rendering section was replaced with defaults.");
                normalized.Rendering = defaults.Rendering;
            }

            ValidateRendering(normalized.Rendering, defaults.Rendering, issues, ref isValid);
            return new ConfigValidationResult(normalized, isValid, issues);
        }

        private static void ValidateSimulation(
            SimulationConfig config,
            SimulationConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            if (!IsFinite(config.FixedTickSeconds) || config.FixedTickSeconds < 0.02 || config.FixedTickSeconds > 0.5)
            {
                AddWarning(issues, "simulation.fixedTickSeconds", "config.value.outOfRange", "The fixed tick duration was replaced with its default.");
                config.FixedTickSeconds = defaults.FixedTickSeconds;
                isValid = false;
            }

            if (!IsFinite(config.MinimumTimeScale) || config.MinimumTimeScale < 0.25 || config.MinimumTimeScale > 4.0)
            {
                AddWarning(issues, "simulation.minimumTimeScale", "config.value.outOfRange", "The minimum time scale was replaced with its default.");
                config.MinimumTimeScale = defaults.MinimumTimeScale;
                isValid = false;
            }

            if (!IsFinite(config.MaximumTimeScale) || config.MaximumTimeScale < config.MinimumTimeScale || config.MaximumTimeScale > 4.0)
            {
                AddWarning(issues, "simulation.maximumTimeScale", "config.value.outOfRange", "The maximum time scale was replaced with its default.");
                config.MaximumTimeScale = defaults.MaximumTimeScale;
                isValid = false;
            }

            if (!IsFinite(config.InitialTimeScale)
                || config.InitialTimeScale < config.MinimumTimeScale
                || config.InitialTimeScale > config.MaximumTimeScale)
            {
                AddWarning(issues, "simulation.initialTimeScale", "config.value.outOfRange", "The initial time scale was replaced with its default.");
                isValid = false;

                if (defaults.InitialTimeScale < config.MinimumTimeScale
                    || defaults.InitialTimeScale > config.MaximumTimeScale)
                {
                    AddWarning(issues, "simulation", "config.section.inconsistent", "The simulation section was replaced with defaults because its time scale bounds exclude the default initial scale.");
                    config.FixedTickSeconds = defaults.FixedTickSeconds;
                    config.InitialTimeScale = defaults.InitialTimeScale;
                    config.MinimumTimeScale = defaults.MinimumTimeScale;
                    config.MaximumTimeScale = defaults.MaximumTimeScale;
                    config.MaximumTicksPerFrame = defaults.MaximumTicksPerFrame;
                    config.StartPaused = defaults.StartPaused;
                }
                else
                {
                    config.InitialTimeScale = defaults.InitialTimeScale;
                }
            }

            if (config.MaximumTicksPerFrame < 1 || config.MaximumTicksPerFrame > 16)
            {
                AddWarning(issues, "simulation.maximumTicksPerFrame", "config.value.outOfRange", "The frame tick limit was replaced with its default.");
                config.MaximumTicksPerFrame = defaults.MaximumTicksPerFrame;
                isValid = false;
            }
        }

        private static void ValidateRendering(
            RenderingConfig config,
            RenderingConfig defaults,
            IList<ConfigIssue> issues,
            ref bool isValid)
        {
            if (!IsFinite(config.MetersPerUnityUnit) || config.MetersPerUnityUnit <= 0.0)
            {
                AddWarning(issues, "rendering.metersPerUnityUnit", "config.value.outOfRange", "The rendering scale was replaced with its default.");
                config.MetersPerUnityUnit = defaults.MetersPerUnityUnit;
                isValid = false;
            }

            if (!IsFinite(config.BootstrapFloorSizeMeters) || config.BootstrapFloorSizeMeters <= 0.0)
            {
                AddWarning(issues, "rendering.bootstrapFloorSizeMeters", "config.value.outOfRange", "The bootstrap floor size was replaced with its default.");
                config.BootstrapFloorSizeMeters = defaults.BootstrapFloorSizeMeters;
                isValid = false;
            }
        }

        private static bool IsValidLogLevel(string value)
        {
            return string.Equals(value, "Trace", StringComparison.Ordinal)
                || string.Equals(value, "Debug", StringComparison.Ordinal)
                || string.Equals(value, "Information", StringComparison.Ordinal)
                || string.Equals(value, "Warning", StringComparison.Ordinal)
                || string.Equals(value, "Error", StringComparison.Ordinal);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static void AddWarning(IList<ConfigIssue> issues, string key, string code, string message)
        {
            issues.Add(new ConfigIssue(key, code, ConfigIssueSeverity.Warning, message));
        }

        private static void AddError(IList<ConfigIssue> issues, string key, string code, string message)
        {
            issues.Add(new ConfigIssue(key, code, ConfigIssueSeverity.Error, message));
        }
    }
}

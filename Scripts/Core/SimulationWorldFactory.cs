using System;
using GeoSim.Configuration;

namespace GeoSim.Core
{
    /// <summary>
    /// Creates a fully composed world from validated configuration.
    /// </summary>
    public sealed class SimulationWorldFactory
    {
        private readonly ISimulationLogSink _logSink;
        private readonly ConfigValidator _validator;

        /// <summary>Initializes the factory with logging and configuration validation dependencies.</summary>
        public SimulationWorldFactory(ISimulationLogSink logSink, ConfigValidator validator)
        {
            _logSink = logSink ?? throw new ArgumentNullException(nameof(logSink));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        }

        /// <summary>Creates a world after verifying the configuration is already valid.</summary>
        /// <param name="validatedConfig">Configuration returned by the repository or validator.</param>
        /// <returns>A ready world owning its core services.</returns>
        /// <exception cref="ArgumentNullException">Configuration is null.</exception>
        /// <exception cref="ArgumentException">Configuration requires recovery before use.</exception>
        public SimulationWorld Create(GeoSimConfig validatedConfig)
        {
            if (validatedConfig == null)
            {
                throw new ArgumentNullException(nameof(validatedConfig));
            }

            ConfigValidationResult validation = _validator.ValidateAndNormalize(validatedConfig);
            if (!validation.IsValid)
            {
                throw new ArgumentException("Configuration must be validated and normalized before world creation.", nameof(validatedConfig));
            }

            return new SimulationWorld(validation.NormalizedConfig, _logSink);
        }
    }
}

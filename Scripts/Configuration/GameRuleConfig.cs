namespace GeoSim.Configuration
{
    /// <summary>Contains fictional game-only engagement outcome parameters.</summary>
    public sealed class GameRuleConfig
    {
        /// <summary>Gets or sets the base game outcome probability.</summary>
        public double BaseSuccessProbability { get; set; }
        /// <summary>Gets or sets the weight applied to generic Track confidence.</summary>
        public double ConfidenceWeight { get; set; }
        /// <summary>Gets or sets a constant fictional scenario balance adjustment.</summary>
        public double ScenarioAdjustment { get; set; }
        /// <summary>Gets or sets whether a Scenario may supply a one-shot outcome override.</summary>
        public bool ScenarioOverrideEnabled { get; set; }

        /// <summary>Creates a copy of the game outcome settings.</summary>
        public GameRuleConfig Copy()
        {
            return (GameRuleConfig)MemberwiseClone();
        }
    }
}

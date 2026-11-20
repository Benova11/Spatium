namespace Spatium.Gameplay.Hud
{
    /// <summary>One part's engine as the HUD reads it: its condition, ignitions used and restarts left.</summary>
    public readonly struct EngineStatus
    {
        /// <summary>The value of <see cref="RestartsLeft"/> for an engine without a restart limit.</summary>
        public const int Unlimited = -1;

        public EngineStatus(EngineCondition condition, int ignitions, int restartsLeft)
        {
            Condition = condition;
            Ignitions = ignitions;
            RestartsLeft = restartsLeft;
        }

        public EngineCondition Condition { get; }

        /// <summary>Ignitions used so far (the first light counts).</summary>
        public int Ignitions { get; }

        /// <summary>
        /// Relights still allowed after the next shutdown, by the engine definition's own rule
        /// (<c>EngineModuleDefinition.AllowsIgnition</c>); <see cref="Unlimited"/> when there is no limit. Before the first
        /// light it is the engine's full restart count.
        /// </summary>
        public int RestartsLeft { get; }

        public bool HasEngine => Condition != EngineCondition.None;
    }
}

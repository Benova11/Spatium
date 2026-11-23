namespace Spatium.Core.Vehicles
{
    /// <summary>An engine's runtime state.</summary>
    public sealed class EngineModuleState : IPartModuleState, IEngineModuleReader
    {
        public bool Ignited { get; set; }
        public bool FlamedOut { get; set; }
        public double Throttle { get; set; }
        /// <summary>The thrust limit set in assembly, a fraction of full throttle (1 = none; <c>EnginePerformance.LimitedThrottle</c>).</summary>
        public double ThrustLimit { get; set; } = 1.0;
        public double CurrentThrust { get; set; }
        public int Ignitions { get; set; }
        public double GimbalX { get; set; }
        public double GimbalY { get; set; }

        /// <summary>A relight was refused for want of restarts and the throttle has not been closed since (one event per refusal).</summary>
        public bool RestartRefused { get; set; }

        /// <summary>
        /// Held shut by the staging rules (S5 T9, review A9): the engine is on a stage a surface lift-off is releasing, so the throttle the
        /// departing engines are given does not relight it. Cleared if the lift-off is called off.
        /// </summary>
        public bool HeldOff { get; set; }
    }
}

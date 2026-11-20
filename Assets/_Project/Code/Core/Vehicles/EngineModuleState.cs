namespace Spatium.Core.Vehicles
{
    /// <summary>An engine's runtime state.</summary>
    public sealed class EngineModuleState : IPartModuleState, IEngineModuleReader
    {
        public bool Ignited { get; set; }
        public bool FlamedOut { get; set; }
        public double Throttle { get; set; }
        public double CurrentThrust { get; set; }
        public int Ignitions { get; set; }
        public double GimbalX { get; set; }
        public double GimbalY { get; set; }

        /// <summary>A relight was refused for want of restarts and the throttle has not been closed since (one event per refusal).</summary>
        public bool RestartRefused { get; set; }
    }
}

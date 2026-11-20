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
    }
}

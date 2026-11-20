namespace Spatium.Core.Vehicles
{
    /// <summary>A landing leg's runtime state (saved): stowed at creation; changed only by the landing-gear command.</summary>
    public sealed class LandingLegModuleState : IPartModuleState, ILandingLegModuleReader
    {
        public GearTarget Target { get; set; } = GearTarget.Stowed;

        public double Extension { get; set; }

        public double ChangedAt { get; set; }
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A landing leg's saved state, read-only: the target it moves to and its extension (0 stowed … 1 deployed) as of
    /// <see cref="ChangedAt"/>. The extension at any later time is analytic (the leg moves at 1/deploy time per second toward the
    /// target), so deployment is exact under warp and needs no per-step update — ask <c>ILandingGearReader</c> for it.
    /// </summary>
    public interface ILandingLegModuleReader : IPartModuleReader
    {
        GearTarget Target { get; }

        /// <summary>Extension when the target was last set, 0…1.</summary>
        double Extension { get; }

        /// <summary>Simulation time the target was last set, s.</summary>
        double ChangedAt { get; }
    }
}

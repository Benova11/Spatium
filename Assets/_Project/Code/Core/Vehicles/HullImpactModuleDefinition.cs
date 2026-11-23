using Spatium.Core.Contact;
using Spatium.Core.Terrain;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A hull built to come down on it (a capsule's crushable structure and couches; data, M5 brief §G): its own touchdown limits by
    /// surface, in place of the contact settings' defaults (<see cref="ContactSettings.Surfaces"/>) for the vehicle that carries it. The
    /// stock capsule: on land hard above 4 m/s, destroyed above 9 m/s; on water hard above 11, destroyed above 15. A legged vehicle is
    /// still judged by its legs (<see cref="TouchdownLimits"/>).
    /// </summary>
    public sealed class HullImpactModuleDefinition : IPartModuleDefinition
    {
        public HullImpactModuleDefinition(double landHardSpeed, double landDestructionSpeed, double waterHardSpeed, double waterDestructionSpeed)
        {
            Limits = new SurfaceContactTable(new[]
            {
                new SurfaceContactLimits(SurfaceKind.Land, landHardSpeed, landDestructionSpeed),
                new SurfaceContactLimits(SurfaceKind.Water, waterHardSpeed, waterDestructionSpeed),
                new SurfaceContactLimits(SurfaceKind.Pad, landHardSpeed, landDestructionSpeed),
            });
        }

        /// <summary>The hull's limits by surface (land and pad alike).</summary>
        public SurfaceContactTable Limits { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}

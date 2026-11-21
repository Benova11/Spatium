using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// What <c>U</c> commands (planning UX §7.2 "U deploys / stows"): stow when the legs are going down (or are down), deploy
    /// otherwise; <see cref="GearCommand.None"/> for a vehicle without legs. The one rule, read from Core's gear model.
    /// </summary>
    public static class LandingGearToggle
    {
        /// <summary>The command <c>U</c> gives <paramref name="vehicle"/> now.</summary>
        public static GearCommand Next(IVehicleReader vehicle, ILandingGearReader gear)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (gear.TryGetLeg(vehicle.Parts[i], out _, out ILandingLegModuleReader leg))
                {
                    return leg.Target == GearTarget.Deployed ? GearCommand.Stow : GearCommand.Deploy;
                }
            }

            return GearCommand.None;
        }
    }
}

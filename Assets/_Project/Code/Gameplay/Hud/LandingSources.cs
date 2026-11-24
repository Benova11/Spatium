using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Core's landing read-outs the landing read model reads (rules §1: one facade for related dependencies): surface read-outs,
    /// touchdowns, the gear model, the site read-outs, the contact model's limits, the bodies' presentation
    /// data and the surface stay. Immutable.
    /// </summary>
    public sealed class LandingSources
    {
        public LandingSources(ISurfaceReadouts surface, ITouchdownReader touchdowns, ILandingGearReader gear, ILandingSiteReadouts sites,
            ContactSettings contact, IBodyPresentationCatalog bodies, ISurfaceStay stay, Spatium.Core.Simulation.ISimulationCheckpoints restores,
            DescentSettings descent)
        {
            Descent = descent;
            Restores = restores;
            Stay = stay;
            Surface = surface;
            Touchdowns = touchdowns;
            Gear = gear;
            Sites = sites;
            Limits = contact.Limits;
            Bodies = bodies;
        }

        public ISurfaceReadouts Surface { get; }
        public ITouchdownReader Touchdowns { get; }
        public ILandingGearReader Gear { get; }
        public ILandingSiteReadouts Sites { get; }

        /// <summary>The touchdown limits the contact model judges against (the one home of those numbers).</summary>
        public TouchdownLimits Limits { get; }

        public IBodyPresentationCatalog Bodies { get; }

        /// <summary>A landed vehicle's stay (the SURFACE block, UX return-and-entry §5.1).</summary>
        public ISurfaceStay Stay { get; }

        /// <summary>Checkpoint restores: the touchdown report re-seeds on one (shown, not announced).</summary>
        public Spatium.Core.Simulation.ISimulationCheckpoints Restores { get; }

        /// <summary>DESCENT's settings (the low gate and the terminal law the time to touchdown is read from).</summary>
        public DescentSettings Descent { get; }
    }
}

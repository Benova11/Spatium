using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Core's landing read-outs the landing read model reads (rules §1: one facade for related dependencies): surface read-outs,
    /// touchdowns, the gear model, the site read-outs, the contact model's limits, the bodies' presentation data
    /// and their frames. Immutable.
    /// </summary>
    public sealed class LandingSources
    {
        public LandingSources(ISurfaceReadouts surface, ITouchdownReader touchdowns, ILandingGearReader gear, ILandingSiteReadouts sites,
            ContactSettings contact, IBodyPresentationCatalog bodies, IBodyFrames frames)
        {
            Surface = surface;
            Touchdowns = touchdowns;
            Gear = gear;
            Sites = sites;
            Limits = contact.Limits;
            Bodies = bodies;
            Frames = frames;
        }

        public ISurfaceReadouts Surface { get; }
        public ITouchdownReader Touchdowns { get; }
        public ILandingGearReader Gear { get; }
        public ILandingSiteReadouts Sites { get; }

        /// <summary>The touchdown limits the contact model judges against (the one home of those numbers).</summary>
        public TouchdownLimits Limits { get; }

        public IBodyPresentationCatalog Bodies { get; }
        public IBodyFrames Frames { get; }
    }
}

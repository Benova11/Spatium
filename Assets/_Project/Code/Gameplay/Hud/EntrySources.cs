using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Core's entry read-outs the entry read model reads (rules §1: one facade for related dependencies): the entry instruments, the
    /// parachutes, the crew load, the entry predictor, touchdowns, the bodies, their frames, the part catalogue and the shield cover. Immutable.
    /// </summary>
    public sealed class EntrySources
    {
        public EntrySources(IEntryReadouts entry, IParachuteReadouts chutes, ICrewLoadReadouts crew, IEntryPredictor predictor, ITouchdownReader touchdowns,
            IBodyCatalog bodies, IBodyFrames frames, IPartCatalog parts, IShieldCoverReadout cover,
            Spatium.Core.Simulation.ISimulationCheckpoints restores)
        {
            Restores = restores;
            Cover = cover;
            Entry = entry;
            Chutes = chutes;
            Crew = crew;
            Predictor = predictor;
            Touchdowns = touchdowns;
            Bodies = bodies;
            Frames = frames;
            Parts = parts;
        }

        public IEntryReadouts Entry { get; }
        public IParachuteReadouts Chutes { get; }
        public ICrewLoadReadouts Crew { get; }
        public IEntryPredictor Predictor { get; }
        public ITouchdownReader Touchdowns { get; }
        public IBodyCatalog Bodies { get; }
        public IBodyFrames Frames { get; }
        public IPartCatalog Parts { get; }

        /// <summary>Whether the heat shield meets the air (the stage-attached warning).</summary>
        public IShieldCoverReadout Cover { get; }

        /// <summary>Checkpoint restores: the model's latched values re-seed on one (the vehicle keeps its id).</summary>
        public Spatium.Core.Simulation.ISimulationCheckpoints Restores { get; }
    }
}

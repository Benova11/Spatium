using Spatium.Core.Simulation;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Flight;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The HUD model's supporting sources as one dependency: launch time, body presentation, tunables, warp limit, autopilot
    /// and the vehicle sources (<see cref="HudVehicleSources"/>).
    /// </summary>
    public sealed class HudSources
    {
        public HudSources(IMissionClock mission, IBodyPresentationCatalog bodies, HudSettings settings, IWarpLimits warpLimits, IAutopilot autopilot,
            HudVehicleSources vehicle, ISimulationCheckpoints restores)
        {
            Restores = restores;
            Mission = mission;
            Bodies = bodies;
            Settings = settings;
            WarpLimits = warpLimits;
            Autopilot = autopilot;
            Vehicle = vehicle;
        }

        public IWarpLimits WarpLimits { get; }

        /// <summary>Checkpoint restores: the HUD comes back in full after one (gate S11).</summary>
        public ISimulationCheckpoints Restores { get; }
        public IAutopilot Autopilot { get; }

        public IMissionClock Mission { get; }
        public IBodyPresentationCatalog Bodies { get; }
        public HudSettings Settings { get; }

        /// <summary>Engine output, Δv, engine condition, structure and the ascent program's data.</summary>
        public HudVehicleSources Vehicle { get; }
    }
}

using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.UI.Hud
{
    /// <summary>What the HUD presenters read besides the models, as one dependency: keys, view mode, tunables.</summary>
    public sealed class HudInputs
    {
        public HudInputs(ISessionInput session, IFlightInput flight, IViewMode viewMode, IHudVisibility visibility, HudSettings settings)
        {
            Session = session;
            Flight = flight;
            ViewMode = viewMode;
            Visibility = visibility;
            Settings = settings;
        }

        public ISessionInput Session { get; }
        public IFlightInput Flight { get; }
        public IViewMode ViewMode { get; }
        public IHudVisibility Visibility { get; }
        public HudSettings Settings { get; }
    }

    /// <summary>What the HUD's controls command, as one dependency (rules §6: views raise intents, controllers act).</summary>
    public sealed class HudCommands
    {
        public HudCommands(IFlightCommands flight, IWarpCommands warp, IWarpLadder ladder, IHudCommands hud, IViewModeCommands view, IAutopilot autopilot,
            ISessionCommands session)
        {
            Autopilot = autopilot;
            Session = session;
            Flight = flight;
            Warp = warp;
            Ladder = ladder;
            Hud = hud;
            View = view;
        }

        public IFlightCommands Flight { get; }
        public IWarpCommands Warp { get; }
        public IWarpLadder Ladder { get; }
        public IHudCommands Hud { get; }
        public IViewModeCommands View { get; }
        public IAutopilot Autopilot { get; }

        /// <summary>Session commands (the vehicle-lost warning's revert to launch).</summary>
        public ISessionCommands Session { get; }
    }
}

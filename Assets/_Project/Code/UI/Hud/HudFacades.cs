using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.UI.Hud
{
    /// <summary>What the HUD presenters read besides the flight model, as one dependency: keys, view mode, tunables and the planning read model (ADI markers, MNV chip).</summary>
    public sealed class HudInputs
    {
        public HudInputs(ISessionInput session, IFlightInput flight, IViewMode viewMode, IHudVisibility visibility, HudSettings settings,
            IPlanningReadModel planning, PlanningSettingsAsset planningSettings, Spatium.Gameplay.Hud.IEntryHudModel entry, IPadWindowModel pad,
            Spatium.Gameplay.Hud.IHintFeed hints)
        {
            Hints = hints;
            Pad = pad;
            Entry = entry;
            Planning = planning;
            PlanningSettings = planningSettings;
            Session = session;
            Flight = flight;
            ViewMode = viewMode;
            Visibility = visibility;
            Settings = settings;
        }

        /// <summary>The entry read model (from the interface to splash the HUD holds full strength).</summary>
        public Spatium.Gameplay.Hud.IEntryHudModel Entry { get; }

        /// <summary>The pad's launch window (the clock reads <c>PAD · T− …</c> on the pad, UX gate first 30 seconds).</summary>
        public IPadWindowModel Pad { get; }

        /// <summary>The hint on screen (a hint waiting on a key keeps the stage prompt and HOLD row from fading).</summary>
        public Spatium.Gameplay.Hud.IHintFeed Hints { get; }

        public ISessionInput Session { get; }
        public IFlightInput Flight { get; }
        public IViewMode ViewMode { get; }
        public IHudVisibility Visibility { get; }
        public HudSettings Settings { get; }
        public IPlanningReadModel Planning { get; }

        /// <summary>The map's clutter rules (label count, merge distance).</summary>
        public PlanningSettingsAsset PlanningSettings { get; }
    }

    /// <summary>What the HUD's controls command, as one dependency (rules §6: views raise intents, controllers act).</summary>
    public sealed class HudCommands
    {
        public HudCommands(IFlightCommands flight, IWarpCommands warp, IWarpLadder ladder, IHudCommands hud, IViewModeCommands view, IAutopilot autopilot,
            IRevertCommands reverts)
        {
            Autopilot = autopilot;
            Reverts = reverts;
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

        /// <summary>The reverts (the vehicle-lost warning's revert to launch, through the one revert path, S5 T8).</summary>
        public IRevertCommands Reverts { get; }
    }
}

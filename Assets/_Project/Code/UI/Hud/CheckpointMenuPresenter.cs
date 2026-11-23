using System;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The flight menu's checkpoint row (UX return-and-entry §12.1): while the menu is open, <c>REVERT TO CHECKPOINT: EI − 30 MIN (EARTH)</c>
    /// for the checkpoint <see cref="IRevertCommands"/> would return to; hidden when there is none. The click is the flight menu's (it asks
    /// first, S5 T8).
    /// </summary>
    public sealed class CheckpointMenuPresenter : IFramePresenter
    {
        readonly FlightMenuView _view;
        readonly IFlightMenu _menu;
        readonly IRevertCommands _reverts;
        readonly IBodyCatalog _bodies;
        readonly IUnitFormatter _format;
        readonly IMissionClock _mission;
        readonly FormattedValue _met = new FormattedValue();
        bool _lastOpen;

        public CheckpointMenuPresenter(FlightMenuView view, IFlightMenu menu, IRevertCommands reverts, IBodyCatalog bodies, IUnitFormatter format,
            IMissionClock mission)
        {
            _view = view;
            _menu = menu;
            _reverts = reverts;
            _bodies = bodies;
            _format = format;
            _mission = mission;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            bool open = _menu.IsOpen;
            if (open && !_lastOpen)
            {
                if (_reverts.TryGetCheckpoint(out Checkpoint checkpoint))
                {
                    _format.MissionClock(checkpoint.Time - _mission.LaunchTime, _met);
                    _view.SetCheckpoint(CheckpointText.Button(checkpoint, Name(checkpoint.Body), double.IsNaN(_mission.LaunchTime) ? string.Empty : _met.Text));
                }
                else
                {
                    _view.SetCheckpoint(null);
                }
            }

            _lastOpen = open;
        }

        string Name(BodyId body) => !body.IsNone && _bodies.Contains(body) ? _bodies.Get(body).Name : string.Empty;
    }

    /// <summary>A checkpoint's words (UX return-and-entry §12.1): the menu button and the advisory as it is taken.</summary>
    public static class CheckpointText
    {
        public static string Moment(CheckpointKind kind) => kind switch
        {
            CheckpointKind.Launch => "launch",
            CheckpointKind.BeforeBurn => "10 min before the burn",
            CheckpointKind.Touchdown => "touchdown",
            CheckpointKind.OrbitAfterAscent => "orbit after ascent",
            CheckpointKind.EntryPrep => "entry prep",
            CheckpointKind.OrbitReached => "orbit reached",
            CheckpointKind.BurnDone => "after the burn",
            _ => "checkpoint",
        };

        /// <summary>The flight menu's question before a revert to <paramref name="checkpoint"/> (S5 T8; UX §12.1: in memory only).</summary>
        public static string Prompt(in Checkpoint checkpoint) =>
            "Revert to the checkpoint at " + Moment(checkpoint.Kind) + "? The flight since it is discarded.";

        /// <summary>The flight menu's question before a revert to the launch.</summary>
        public const string LaunchPrompt = "Revert to the launch? This flight since lift-off is discarded.";

        /// <summary>
        /// The moment with its burn and body (gate S11): <c>10 min before burn 1 (Moon)</c>, <c>entry prep (Earth)</c>; the burn is numbered by
        /// its node's id.
        /// </summary>
        public static string Moment(CheckpointKind kind, int index, string body) =>
            (kind == CheckpointKind.BeforeBurn && index > 0 ? "10 min before burn " + index
                : kind == CheckpointKind.BurnDone && index > 0 ? "burn " + index + " done" : Moment(kind))
            + (body.Length > 0 ? " (" + body + ")" : string.Empty);

        /// <summary>The flight menu's row (gate S11): <c>Revert to checkpoint - 10 min before burn 1 (Moon) · T+ 3d 23:38</c>.</summary>
        public static string Button(in Checkpoint checkpoint, string body, string met) =>
            "Revert to checkpoint - " + Moment(checkpoint.Kind, checkpoint.Index, body) + (met.Length > 0 ? " · " + met : string.Empty);
    }
}

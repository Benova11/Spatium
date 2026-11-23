using System;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;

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
        bool _lastOpen;

        public CheckpointMenuPresenter(FlightMenuView view, IFlightMenu menu, IRevertCommands reverts, IBodyCatalog bodies)
        {
            _view = view;
            _menu = menu;
            _reverts = reverts;
            _bodies = bodies;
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
                _view.SetCheckpoint(_reverts.TryGetCheckpoint(out Checkpoint checkpoint) ? CheckpointText.Button(checkpoint, Name) : null);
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
            CheckpointKind.BeforeBurn => "burn − 10 min",
            CheckpointKind.Touchdown => "touchdown",
            CheckpointKind.OrbitAfterAscent => "orbit after ascent",
            CheckpointKind.EntryPrep => "entry prep",
            _ => "checkpoint",
        };

        /// <summary>The flight menu's question before a revert to <paramref name="checkpoint"/> (S5 T8; UX §12.1: in memory only).</summary>
        public static string Prompt(in Checkpoint checkpoint) =>
            "Revert to the checkpoint at " + Moment(checkpoint.Kind) + "? The flight since it is discarded.";

        /// <summary>The flight menu's question before a revert to the launch.</summary>
        public const string LaunchPrompt = "Revert to the launch? This flight since lift-off is discarded.";

        public static string Button(in Checkpoint checkpoint, Func<BodyId, string> bodyName)
        {
            string body = bodyName(checkpoint.Body);
            return ("Revert to checkpoint: " + Moment(checkpoint.Kind) + (body.Length > 0 ? " (" + body + ")" : string.Empty)).ToUpperInvariant();
        }
    }
}

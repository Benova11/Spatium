using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The flight menu's checkpoint row (UX return-and-entry §12.1): while the menu is open, <c>REVERT TO CHECKPOINT: EI − 30 MIN (EARTH)</c>
    /// for the newest in-memory checkpoint other than the launch one (Core's <see cref="ISimulationCheckpoints"/>); a click restores it and
    /// closes the menu. Hidden when there is none.
    /// </summary>
    public sealed class CheckpointMenuPresenter : IFramePresenter, IDisposable
    {
        readonly FlightMenuView _view;
        readonly IFlightMenu _menu;
        readonly ISimulationCheckpoints _checkpoints;
        readonly IBodyCatalog _bodies;
        bool _bound, _lastOpen;
        int _position = -1;

        public CheckpointMenuPresenter(FlightMenuView view, IFlightMenu menu, ISimulationCheckpoints checkpoints, IBodyCatalog bodies)
        {
            _view = view;
            _menu = menu;
            _checkpoints = checkpoints;
            _bodies = bodies;
        }

        public void Present(float frameSeconds)
        {
            if (!_bound)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                _bound = true;
                _view.RevertToCheckpointClicked += OnRevert;
            }

            bool open = _menu.IsOpen;
            if (open && !_lastOpen)
            {
                _position = Newest(_checkpoints.Checkpoints);
                _view.SetCheckpoint(_position < 0 ? null : CheckpointText.Button(_checkpoints.Checkpoints[_position], Name));
            }

            _lastOpen = open;
        }

        public void Dispose()
        {
            if (_bound)
            {
                _view.RevertToCheckpointClicked -= OnRevert;
            }
        }

        string Name(BodyId body) => !body.IsNone && _bodies.Contains(body) ? _bodies.Get(body).Name : string.Empty;

        void OnRevert()
        {
            if (_position >= 0 && _checkpoints.Restore(_position))
            {
                _menu.Close();
            }
        }

        static int Newest(IReadOnlyList<Checkpoint> checkpoints)
        {
            for (int i = checkpoints.Count - 1; i >= 0; i--)
            {
                if (checkpoints[i].Kind != CheckpointKind.Launch)
                {
                    return i;
                }
            }

            return -1;
        }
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

        public static string Button(in Checkpoint checkpoint, Func<BodyId, string> bodyName)
        {
            string body = bodyName(checkpoint.Body);
            return ("Revert to checkpoint: " + Moment(checkpoint.Kind) + (body.Length > 0 ? " (" + body + ")" : string.Empty)).ToUpperInvariant();
        }
    }
}

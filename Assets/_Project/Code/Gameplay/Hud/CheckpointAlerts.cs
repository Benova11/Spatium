using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The advisory as an in-memory checkpoint is taken (UX return-and-entry §12.1, <c>Checkpoint - entry prep</c>): Core's checkpoint list
    /// grew, or its newest changed; the launch checkpoint is not announced.
    /// </summary>
    public sealed class CheckpointAlerts : IFramePresenter
    {
        readonly ISimulationCheckpoints _checkpoints;
        readonly IAlertSink _sink;
        readonly IRevertCommands _reverts;
        readonly Spatium.Gameplay.Bodies.IBodyPresentationCatalog _bodies;
        double _newest = double.NaN;
        int _restores;
        bool _restoredPending;

        public CheckpointAlerts(ISimulationCheckpoints checkpoints, IAlertSink sink, IRevertCommands reverts,
            Spatium.Gameplay.Bodies.IBodyPresentationCatalog bodies)
        {
            _checkpoints = checkpoints;
            _sink = sink;
            _reverts = reverts;
            _bodies = bodies;
        }

        public void Present(float frameSeconds)
        {
            var list = _checkpoints.Checkpoints;
            if (_restoredPending)
            {
                // The frame after the restore (the feed clears its board on the restore's frame): what the flight went back to (gate S11).
                _restoredPending = false;
                if (_reverts.TryGetCheckpoint(out Checkpoint restored))
                {
                    string body = restored.Body.IsNone ? string.Empty : _bodies.Get(restored.Body).DisplayName;
                    _sink.Raise(AlertKind.CheckpointRestored, AlertLevel.Advisory, body, string.Empty, restored.Index, double.NaN, (int)restored.Kind);
                }
            }

            if (_checkpoints.RestoreCount != _restores)
            {
                // A restore is not a checkpoint taken: the newest is the one gone back to.
                _restores = _checkpoints.RestoreCount;
                _restoredPending = true;
                _newest = list.Count > 0 ? list[list.Count - 1].Time : double.NaN;
                return;
            }

            if (list.Count == 0)
            {
                return;
            }

            Checkpoint last = list[list.Count - 1];
            if (last.Time.Equals(_newest))
            {
                return;
            }

            bool first = double.IsNaN(_newest);
            _newest = last.Time;
            if (!first && last.Kind != CheckpointKind.Launch)
            {
                _sink.Raise(AlertKind.CheckpointTaken, AlertLevel.Advisory, string.Empty, string.Empty, last.Time, double.NaN, (int)last.Kind);
            }
        }
    }
}

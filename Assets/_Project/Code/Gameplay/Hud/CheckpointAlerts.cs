using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The checkpoint advisories (UX return-and-entry §12.1, gate S11): <c>Checkpoint - entry prep</c> as one is taken (Core's checkpoint list
    /// grew, or its newest changed; the launch checkpoint is not announced), and <c>Restored - 10 min before burn 1 (Moon)</c> after a restore
    /// or a load. Since S6 T5 the checkpoints are autosaves and a revert is a load (<see cref="ISimulationCheckpoints.RestoreCount"/> moves for
    /// every load): the advisory names the checkpoint the flight is now at — the one whose time is the restored clock's (the launch one after
    /// revert to launch) — and says nothing for a save that is no checkpoint (a quicksave or a named save: the save screens word those).
    /// </summary>
    public sealed class CheckpointAlerts : IFramePresenter
    {
        /// <summary>A restored clock within this of a checkpoint's time is at that checkpoint, s (a load arrives paused; a frame at 1× at most).</summary>
        const double AtCheckpoint = 1.0;

        readonly ISimulationCheckpoints _checkpoints;
        readonly IAlertSink _sink;
        readonly ISimulationClock _clock;
        readonly Spatium.Gameplay.Bodies.IBodyPresentationCatalog _bodies;
        double _newest = double.NaN;
        int _restores;
        bool _restoredPending;

        public CheckpointAlerts(ISimulationCheckpoints checkpoints, IAlertSink sink, ISimulationClock clock, Spatium.Gameplay.Bodies.IBodyPresentationCatalog bodies)
        {
            _checkpoints = checkpoints;
            _sink = sink;
            _clock = clock;
            _bodies = bodies;
        }

        public void Present(float frameSeconds)
        {
            var list = _checkpoints.Checkpoints;
            if (_restoredPending)
            {
                // The frame after the restore (the feed clears its board on the restore's frame): what the flight went back to (gate S11).
                _restoredPending = false;
                if (TryGetRestored(out Checkpoint restored))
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

        /// <summary>The checkpoint whose time is the clock's now (the one restored); false after a load of another save.</summary>
        bool TryGetRestored(out Checkpoint restored)
        {
            restored = default;
            var list = _checkpoints.Checkpoints;
            double now = _clock.Time, best = AtCheckpoint;
            bool found = false;
            for (int i = 0; i < list.Count; i++)
            {
                double gap = System.Math.Abs(list[i].Time - now);
                if (gap <= best)
                {
                    best = gap;
                    restored = list[i];
                    found = true;
                }
            }

            return found;
        }
    }
}

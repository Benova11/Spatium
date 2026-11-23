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
        double _newest = double.NaN;

        public CheckpointAlerts(ISimulationCheckpoints checkpoints, IAlertSink sink)
        {
            _checkpoints = checkpoints;
            _sink = sink;
        }

        public void Present(float frameSeconds)
        {
            var list = _checkpoints.Checkpoints;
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

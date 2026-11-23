using System.Collections.Generic;
using Spatium.Core.Simulation;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The reverts a player asks for (UX return-and-entry §12.1, S5 T8): back to the newest in-memory checkpoint other than the launch one, or
    /// to the launch (the session rebuilt from the pad). The menus and the vehicle-lost line go through this, never Core's checkpoints.
    /// </summary>
    public interface IRevertCommands
    {
        /// <summary>The checkpoint <see cref="RevertToCheckpoint"/> returns to: the newest other than the launch one. False when there is none.</summary>
        bool TryGetCheckpoint(out Checkpoint checkpoint);

        /// <summary>Restores that checkpoint (the plan, the vehicle, the clock as they were). False when there is none.</summary>
        bool RevertToCheckpoint();

        /// <summary>Restarts the session from the pad (<see cref="ISessionCommands.RevertToLaunch"/>).</summary>
        void RevertToLaunch();
    }

    /// <inheritdoc cref="IRevertCommands"/>
    public sealed class RevertCommands : IRevertCommands
    {
        readonly ISimulationCheckpoints _checkpoints;
        readonly ISessionCommands _session;

        public RevertCommands(ISimulationCheckpoints checkpoints, ISessionCommands session)
        {
            _checkpoints = checkpoints;
            _session = session;
        }

        public bool TryGetCheckpoint(out Checkpoint checkpoint)
        {
            int position = Newest(_checkpoints.Checkpoints);
            checkpoint = position >= 0 ? _checkpoints.Checkpoints[position] : default;
            return position >= 0;
        }

        public bool RevertToCheckpoint()
        {
            int position = Newest(_checkpoints.Checkpoints);
            return position >= 0 && _checkpoints.Restore(position);
        }

        public void RevertToLaunch() => _session.RevertToLaunch();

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
}

using System;
using System.Collections.Generic;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The one way the simulation's state is snapshotted and put back (S6 T5): the in-memory checkpoints, the disk autosaves and a loaded
    /// save all go through it, so every service holding something derived from the state is told the same way
    /// (<see cref="ICheckpointRestoreListener"/>) and every engine-side presenter re-seeds on the same counter (<see cref="RestoreCount"/>).
    /// Between frames only (never inside a step, except <see cref="Snapshot"/>, which a checkpoint phase may take at a step's start).
    /// </summary>
    public interface ISimulationRestore
    {
        /// <summary>The live roots' types, in order (the universe state, the control inputs): a snapshot holds one object of each.</summary>
        IReadOnlyList<Type> RootTypes { get; }

        /// <summary>
        /// Restores so far this session: increments after every successful <see cref="Restore"/>, once the state is back and the listeners
        /// have run. Engine-side presenters holding counters seeded from the state poll it and re-seed when it changes.
        /// </summary>
        int RestoreCount { get; }

        /// <summary>A private deep copy of every live root (one identity map over all of them), safe to hand to another thread.</summary>
        object[] Snapshot();

        /// <summary>
        /// Puts <paramref name="snapshot"/> (one object per <see cref="RootTypes"/> entry, not shared with anything live) back: a deep copy into
        /// the live roots (every service keeps its reference), the requested warp back to 1×, every listener told, then
        /// <see cref="RestoreCount"/> moved. The snapshot stays reusable.
        /// </summary>
        void Restore(IReadOnlyList<object> snapshot);
    }

    /// <summary>The reference <see cref="ISimulationRestore"/> over the roots the composition root lists.</summary>
    public sealed class SimulationRestore : ISimulationRestore
    {
        readonly IReadOnlyList<object> _roots;
        readonly IStateCopier _copier;
        readonly ISimulationClockControl _clock;
        readonly IReadOnlyList<ICheckpointRestoreListener> _listeners;
        readonly Type[] _types;

        /// <param name="roots">The simulation's mutable state objects (the universe state and the control-input buffer).</param>
        /// <param name="listeners">The services told after each restore (derived caches, step memory).</param>
        public SimulationRestore(IReadOnlyList<object> roots, IStateCopier copier, ISimulationClockControl clock, IReadOnlyList<ICheckpointRestoreListener> listeners)
        {
            _roots = roots ?? throw new ArgumentNullException(nameof(roots));
            _copier = copier ?? throw new ArgumentNullException(nameof(copier));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _listeners = listeners ?? Array.Empty<ICheckpointRestoreListener>();
            _types = new Type[roots.Count];
            for (int i = 0; i < _types.Length; i++)
            {
                _types[i] = roots[i].GetType();
            }
        }

        public IReadOnlyList<Type> RootTypes => _types;

        public int RestoreCount { get; private set; }

        public object[] Snapshot() => _copier.CopyAll(_roots);

        public void Restore(IReadOnlyList<object> snapshot)
        {
            _copier.CopyAllInto(_roots, snapshot);
            _clock.RequestWarpRate(1);
            for (int i = 0; i < _listeners.Count; i++)
            {
                _listeners[i].OnCheckpointRestored();
            }

            RestoreCount++;
        }
    }
}

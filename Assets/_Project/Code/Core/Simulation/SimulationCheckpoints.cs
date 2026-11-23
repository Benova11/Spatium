using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Simulation
{
    /// <summary>Why a checkpoint was taken (UX §12.1; the menu words it, e.g. "EI − 30 min (Earth)").</summary>
    public enum CheckpointKind
    {
        /// <summary>On the pad as the ascent was engaged ("Revert to launch").</summary>
        Launch = 0,

        /// <summary>Before a program-engaged burn (EXEC, ten minutes before ignition: "TEI − 10 min"). Index the node id.</summary>
        BeforeBurn = 1,

        /// <summary>Just down on an airless body (the lunar touchdown).</summary>
        Touchdown = 2,

        /// <summary>In orbit after ASCENT from a surface.</summary>
        OrbitAfterAscent = 3,

        /// <summary>ENTRY's PREP engaged (the entry prep, ≈ EI − 20…30 min).</summary>
        EntryPrep = 4,
    }

    /// <summary>One in-memory checkpoint as the menu lists it (§17 <c>checkpoints[] {kind, time_s, label}</c>): kind, time, body, node.</summary>
    public readonly struct Checkpoint
    {
        public Checkpoint(CheckpointKind kind, double time, BodyId body, int index)
        {
            Kind = kind;
            Time = time;
            Body = body;
            Index = index;
        }

        public CheckpointKind Kind { get; }
        public double Time { get; }
        public BodyId Body { get; }

        /// <summary>The node id for <see cref="CheckpointKind.BeforeBurn"/>; −1 otherwise.</summary>
        public int Index { get; }
    }

    /// <summary>
    /// The in-memory checkpoints (UX §12.1: not written to disk, lost on quit): snapshots of the whole simulation state, taken at defined
    /// moments (<see cref="CheckpointPhase"/>) and restored on the player's "Revert to checkpoint" / "Revert to launch". Restore only between
    /// frames (never inside a step).
    /// </summary>
    public interface ISimulationCheckpoints
    {
        /// <summary>The checkpoints held, oldest first (the launch one first while held).</summary>
        IReadOnlyList<Checkpoint> Checkpoints { get; }

        /// <summary>
        /// Restores so far this session (S5 T9, review C3): increments after every successful restore, once the state is back and the
        /// <see cref="ICheckpointRestoreListener"/>s have run. Engine-side presenters holding counters seeded from the state (stage and
        /// program requests, trim clicks, parachute deploys) poll it and re-seed when it changes, as after a load.
        /// </summary>
        int RestoreCount { get; }

        /// <summary>Snapshots the simulation now as <paramref name="kind"/>.</summary>
        void Take(CheckpointKind kind, BodyId body, int index);

        /// <summary>Restores checkpoint <paramref name="position"/> (in <see cref="Checkpoints"/>); false when there is none. Later ones stay.</summary>
        bool Restore(int position);

        /// <summary>Restores the launch checkpoint; false before one was taken.</summary>
        bool RestoreLaunch();
    }

    /// <summary>
    /// The reference <see cref="ISimulationCheckpoints"/>: a deep copy (<see cref="IStateCopier"/>, one identity map over all roots) of each
    /// of the simulation's mutable roots (the universe state and the control inputs, as the composition root lists them); a restore copies
    /// a fresh deep copy back into the live objects, so every service keeps its reference and the checkpoint stays reusable, then tells every
    /// <see cref="ICheckpointRestoreListener"/> (the services holding derived caches or step memory) and moves <see cref="RestoreCount"/>.
    /// The launch checkpoint is kept; of the others the newest <see cref="Capacity"/>.
    /// <para>Not in a checkpoint (stated, S5 T4/T9): the clock's warp request (the restore leaves warp at 1×: the engine side asks), the
    /// coordinator's frame accumulator (under one step) and its stop-before-rails flag (cleared by the next frame at 1×), the published
    /// events' history, staged terrain (static data). What the checkpoint phase has taken is in the state
    /// (<see cref="UniverseState.Checkpoints"/>). Derived caches in Core services reset through the listeners; the engine side's input
    /// counters re-seed on <see cref="RestoreCount"/>.</para>
    /// </summary>
    public sealed class SimulationCheckpoints : ISimulationCheckpoints
    {
        /// <summary>The checkpoints kept besides the launch one.</summary>
        public const int Capacity = 12;

        readonly IReadOnlyList<object> _roots;
        readonly IStateCopier _copier;
        readonly ISimulationClockControl _clock;
        readonly IReadOnlyList<ICheckpointRestoreListener> _listeners;
        readonly List<Checkpoint> _checkpoints = new List<Checkpoint>();
        readonly List<object[]> _snapshots = new List<object[]>();

        /// <param name="roots">The simulation's mutable state objects (the universe state and the control-input buffer).</param>
        /// <param name="listeners">The services told after each restore (derived caches, step memory).</param>
        public SimulationCheckpoints(IReadOnlyList<object> roots, IStateCopier copier, ISimulationClockControl clock,
            IReadOnlyList<ICheckpointRestoreListener> listeners)
        {
            _roots = roots ?? throw new ArgumentNullException(nameof(roots));
            _copier = copier;
            _clock = clock;
            _listeners = listeners ?? Array.Empty<ICheckpointRestoreListener>();
        }

        public IReadOnlyList<Checkpoint> Checkpoints => _checkpoints;

        public int RestoreCount { get; private set; }

        public void Take(CheckpointKind kind, BodyId body, int index)
        {
            object[] snapshot = _copier.CopyAll(_roots);
            if (kind == CheckpointKind.Launch)
            {
                int old = _checkpoints.FindIndex(c => c.Kind == CheckpointKind.Launch);
                if (old >= 0)
                {
                    _checkpoints.RemoveAt(old);
                    _snapshots.RemoveAt(old);
                }

                _checkpoints.Insert(0, new Checkpoint(kind, Time(snapshot), body, index));
                _snapshots.Insert(0, snapshot);
                return;
            }

            _checkpoints.Add(new Checkpoint(kind, Time(snapshot), body, index));
            _snapshots.Add(snapshot);
            int first = _checkpoints.Count > 0 && _checkpoints[0].Kind == CheckpointKind.Launch ? 1 : 0;
            while (_checkpoints.Count - first > Capacity)
            {
                _checkpoints.RemoveAt(first);
                _snapshots.RemoveAt(first);
            }
        }

        public bool Restore(int position)
        {
            if (position < 0 || position >= _snapshots.Count)
            {
                return false;
            }

            _copier.CopyAllInto(_roots, _snapshots[position]);
            _clock.RequestWarpRate(1);
            for (int i = 0; i < _listeners.Count; i++)
            {
                _listeners[i].OnCheckpointRestored();
            }

            RestoreCount++;
            return true;
        }

        public bool RestoreLaunch() => _checkpoints.Count > 0 && _checkpoints[0].Kind == CheckpointKind.Launch && Restore(0);

        static double Time(object[] snapshot)
        {
            for (int i = 0; i < snapshot.Length; i++)
            {
                if (snapshot[i] is UniverseState universe)
                {
                    return universe.Time;
                }
            }

            return double.NaN;
        }
    }
}

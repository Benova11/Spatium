using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Why a checkpoint was taken (return-and-entry UX §12.1; living-vehicle UX §11.2's autosave moments, S6 T6b; the menu and the save list
    /// word it, e.g. "entry prep (Earth)"). Stable values: saves record the moment.
    /// </summary>
    public enum CheckpointKind
    {
        /// <summary>On the pad as the ascent was engaged ("Revert to launch").</summary>
        Launch = 0,

        /// <summary>
        /// Ten minutes before a program-engaged burn from a closed orbit about a body other than the launch body ("TEI − 10 min"). Index the
        /// node id.
        /// </summary>
        BeforeBurn = 1,

        /// <summary>Just down on an airless body (the lunar touchdown).</summary>
        Touchdown = 2,

        /// <summary>In orbit after ASCENT from a surface.</summary>
        OrbitAfterAscent = 3,

        /// <summary>ENTRY's PREP engaged (the entry prep, ≈ EI − 30 min).</summary>
        EntryPrep = 4,

        /// <summary>The ascent program reached orbit from the pad ("orbit reached (Earth)").</summary>
        OrbitReached = 5,

        /// <summary>A program-engaged node burn cut off with its node flown ("TLI cut-off", "LOI done"). Index the node id.</summary>
        BurnDone = 6,
    }

    /// <summary>
    /// Takes a checkpoint (what <see cref="CheckpointPhase"/> needs; S6 T5, ISP: taking one needs no restore path, so the step's phase does
    /// not depend on the loader).
    /// </summary>
    public interface ICheckpointTaker
    {
        /// <summary>Snapshots the simulation now as <paramref name="kind"/>.</summary>
        void Take(CheckpointKind kind, BodyId body, int index);
    }

    /// <summary>One checkpoint as the menu lists it (§17 <c>checkpoints[] {kind, time_s, label}</c>): kind, time, body, node.</summary>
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
    /// The checkpoints: snapshots of the whole simulation state, taken at defined moments (<see cref="CheckpointPhase"/>) and restored on the
    /// player's "Revert to checkpoint" / "Revert to launch". Since S6 T5 (living-vehicle UX §11.1) the game keeps them on disk as autosaves;
    /// the contract is the same. Restore only between frames (never inside a step).
    /// </summary>
    public interface ISimulationCheckpoints : ICheckpointTaker
    {
        /// <summary>The checkpoints held, oldest first (the launch one first while held).</summary>
        IReadOnlyList<Checkpoint> Checkpoints { get; }

        /// <summary>
        /// Restores so far this session (S5 T9, review C3): increments after every successful restore, once the state is back and the
        /// <see cref="ICheckpointRestoreListener"/>s have run. Engine-side presenters holding counters seeded from the state (stage and
        /// program requests, trim clicks, parachute deploys) poll it and re-seed when it changes, as after a load.
        /// </summary>
        int RestoreCount { get; }

        /// <summary>Restores checkpoint <paramref name="position"/> (in <see cref="Checkpoints"/>); false when there is none. Later ones stay.</summary>
        bool Restore(int position);

        /// <summary>Restores the launch checkpoint; false before one was taken.</summary>
        bool RestoreLaunch();
    }

    /// <summary>
    /// The in-memory <see cref="ISimulationCheckpoints"/> (S5 T9; since S6 T5 the game's are the disk autosaves, Meta's
    /// <c>AutosaveCheckpoints</c>, and this one serves the pure simulation's tests): snapshots through <see cref="ISimulationRestore"/>,
    /// restored through it (the live objects keep their identity, listeners told, <see cref="RestoreCount"/> moved, warp back to 1×).
    /// The launch checkpoint is kept; of the others the newest <see cref="Capacity"/>.
    /// <para>Not in a checkpoint (stated, S5 T4/T9): the clock's warp request (the restore leaves warp at 1×: the engine side asks), the
    /// coordinator's frame accumulator (under one step) and its stop-before-rails flag (cleared by the next frame at 1×), the published
    /// events' history, staged terrain (static data). What the checkpoint phase has taken is in the state
    /// (<see cref="UniverseState.Checkpoints"/>).</para>
    /// </summary>
    public sealed class SimulationCheckpoints : ISimulationCheckpoints
    {
        /// <summary>The checkpoints kept besides the launch one.</summary>
        public const int Capacity = 12;

        readonly ISimulationRestore _restore;
        readonly List<Checkpoint> _checkpoints = new List<Checkpoint>();
        readonly List<object[]> _snapshots = new List<object[]>();

        public SimulationCheckpoints(ISimulationRestore restore)
        {
            _restore = restore ?? throw new ArgumentNullException(nameof(restore));
        }

        public IReadOnlyList<Checkpoint> Checkpoints => _checkpoints;

        public int RestoreCount => _restore.RestoreCount;

        public void Take(CheckpointKind kind, BodyId body, int index)
        {
            object[] snapshot = _restore.Snapshot();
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

            _restore.Restore(_snapshots[position]);
            return true;
        }

        public bool RestoreLaunch() => _checkpoints.Count > 0 && _checkpoints[0].Kind == CheckpointKind.Launch && Restore(0);

        /// <summary>The universe time a snapshot holds (NaN without a universe root).</summary>
        public static double Time(IReadOnlyList<object> snapshot)
        {
            for (int i = 0; i < snapshot.Count; i++)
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

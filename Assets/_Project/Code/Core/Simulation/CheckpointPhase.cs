using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Takes the checkpoints — the game's milestone autosaves (living-vehicle UX §11.2) — at their moments, first in the step order (the state
    /// at a step boundary), for the active vehicle. The moments are one table (<see cref="CheckpointRules"/>): the launch, the orbit reached,
    /// each program-engaged burn's cut-off, ten minutes before a burn out of an orbit about another body than the launch's (TEI − 10 min), the
    /// touchdown on an airless body, the orbit after ASCENT from a surface, and ENTRY's PREP (EI − 30 min). What it has taken is
    /// <see cref="UniverseState.Checkpoints"/> (S5 T9, review C2), written <b>before</b> the snapshot is taken so the snapshot already records
    /// it: a restored checkpoint is never taken again, and a restore rewinds the memory with the rest of the state.
    /// </summary>
    public sealed class CheckpointPhase : ISimulationPhase
    {
        /// <summary>A program-engaged burn is checkpointed this long before its ignition, s (UX §11.2 "TEI − 10 min").</summary>
        public const double BurnLead = CheckpointRules.BurnLead;

        readonly ICheckpointTaker _checkpoints;
        readonly IBodyCatalog _bodies;

        public CheckpointPhase(ICheckpointTaker checkpoints, IBodyCatalog bodies)
        {
            _checkpoints = checkpoints;
            _bodies = bodies;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            if (!universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle))
            {
                return;
            }

            CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
            CheckpointFacts facts = CheckpointFacts.Of(vehicle, body.GravitationalParameter, !body.Atmosphere.HasAtmosphere, context.Time);
            CheckpointMoments moments = CheckpointRules.Evaluate(universe.Checkpoints, in facts);

            // The memory first: each snapshot below already holds it, so a restore never re-takes what it restored to.
            CheckpointRules.Remember(universe.Checkpoints, in facts, in moments);

            BodyId id = vehicle.ReferenceBody;
            if (moments.Launch) _checkpoints.Take(CheckpointKind.Launch, id, -1);
            if (moments.OrbitReached) _checkpoints.Take(CheckpointKind.OrbitReached, id, -1);
            if (moments.BurnDone) _checkpoints.Take(CheckpointKind.BurnDone, id, facts.Report.NodeId);
            if (moments.BeforeBurn) _checkpoints.Take(CheckpointKind.BeforeBurn, id, facts.Execution.NodeId);
            if (moments.Touchdown) _checkpoints.Take(CheckpointKind.Touchdown, id, -1);
            if (moments.OrbitAfterAscent) _checkpoints.Take(CheckpointKind.OrbitAfterAscent, id, -1);
            if (moments.EntryPrep) _checkpoints.Take(CheckpointKind.EntryPrep, id, -1);
        }
    }

    /// <summary>One step's facts about the active vehicle that the checkpoint moments read (plain values; <see cref="CheckpointRules"/> is pure over them).</summary>
    public readonly struct CheckpointFacts
    {
        public CheckpointFacts(VehicleId vehicle, BodyId body, Situation situation, FlightProgramId active, ProgramOutcome outcome, in ProgramReport report,
            in NodeExecutionMemory execution, ProgramPhase entryPhase, bool airless, bool closedOrbit, double time)
        {
            Vehicle = vehicle;
            Body = body;
            Situation = situation;
            Active = active;
            Outcome = outcome;
            Report = report;
            Execution = execution;
            EntryPhase = entryPhase;
            Airless = airless;
            ClosedOrbit = closedOrbit;
            Time = time;
        }

        /// <summary>The facts of <paramref name="vehicle"/> about a body of gravitational parameter <paramref name="mu"/>, at <paramref name="time"/>.</summary>
        public static CheckpointFacts Of(VehicleState vehicle, double mu, bool airless, double time)
        {
            FlightProgramState program = vehicle.Program;
            return new CheckpointFacts(vehicle.Id, vehicle.ReferenceBody, vehicle.Situation, program.Active, program.Outcome, program.Report, program.Execution,
                program.Entry.Phase, airless, IsClosed(vehicle.Position, vehicle.Velocity, mu), time);
        }

        /// <summary>A bound orbit: negative specific orbital energy (v²/2 − μ/r &lt; 0) in the reference body's frame.</summary>
        public static bool IsClosed(Vector3d position, Vector3d velocity, double mu)
        {
            double r = position.Magnitude;
            return r > 0 && 0.5 * velocity.SqrMagnitude - mu / r < 0;
        }

        public VehicleId Vehicle { get; }
        public BodyId Body { get; }
        public Situation Situation { get; }
        public FlightProgramId Active { get; }
        public ProgramOutcome Outcome { get; }
        public ProgramReport Report { get; }
        public NodeExecutionMemory Execution { get; }
        public ProgramPhase EntryPhase { get; }
        public bool Airless { get; }
        public bool ClosedOrbit { get; }
        public double Time { get; }
    }

    /// <summary>Which checkpoints one step takes.</summary>
    public struct CheckpointMoments
    {
        public bool Launch, OrbitReached, BurnDone, BeforeBurn, Touchdown, OrbitAfterAscent, EntryPrep;

        /// <summary>The surface ascent's completion and ENTRY's PREP as seen this step (the memory's edge latches).</summary>
        public bool AscentDone, Prep;
    }

    /// <summary>
    /// The checkpoint moments, one table (living-vehicle UX §11.2's autosave list as the simulation can tell it; S6 T6b), pure:
    /// <list type="bullet">
    /// <item><b>Launch</b> — on the pad as ASCENT engages.</item>
    /// <item><b>Orbit reached</b> — ASCENT completed (orbit reached, engines stopped), once per vehicle.</item>
    /// <item><b>Burn done</b> — EXEC completed its node (TLI cut-off, LOI done; a course correction and TEI's cut-off too), once per node.</item>
    /// <item><b>Before a burn</b> — EXEC engaged, not yet ignited, ignition within <see cref="BurnLead"/>, from a closed orbit about a body other
    /// than the launch's (TEI − 10 min: not TLI's from the parking orbit, not LOI's from the approach hyperbola), once per node.</item>
    /// <item><b>Touchdown</b> — just landed on an airless body after flight.</item>
    /// <item><b>Orbit after ascent</b> — SURFACE ASCENT completed.</item>
    /// <item><b>Entry prep</b> — ENTRY engaged in (or before) PREP, EI − 30 min.</item>
    /// </list>
    /// </summary>
    public static class CheckpointRules
    {
        /// <summary>A program-engaged burn is checkpointed this long before its ignition, s (UX §11.2 "TEI − 10 min").</summary>
        public const double BurnLead = 600.0;

        /// <summary>The moments this step's <paramref name="facts"/> make, given what <paramref name="memory"/> has taken.</summary>
        public static CheckpointMoments Evaluate(CheckpointMemory memory, in CheckpointFacts facts)
        {
            var moments = new CheckpointMoments();
            moments.Launch = memory.Launched != facts.Vehicle && facts.Situation == Situation.Prelaunch && facts.Active == FlightProgramId.Ascent;

            bool idle = facts.Active == FlightProgramId.None && facts.Outcome == ProgramOutcome.Completed;
            moments.OrbitReached = idle && facts.Report.Program == FlightProgramId.Ascent && memory.OrbitReached != facts.Vehicle;
            moments.BurnDone = idle && facts.Report.Program == FlightProgramId.Execute && facts.Report.NodeId != memory.BurnDoneNode;

            NodeExecutionMemory exec = facts.Execution;
            bool awayFromLaunchBody = memory.LaunchBody.IsNone || facts.Body != memory.LaunchBody;
            moments.BeforeBurn = facts.Active == FlightProgramId.Execute && exec.Phase != ProgramPhase.None && exec.NodeId != memory.BurnNode
                                 && !BurnRemaining.IsIgnited(in exec) && exec.IgnitionTime - facts.Time <= BurnLead && facts.ClosedOrbit && awayFromLaunchBody;

            moments.Touchdown = facts.Situation == Situation.Landed && memory.LastSituation != Situation.Landed && memory.LastSituation != Situation.Prelaunch
                                && facts.Airless;

            moments.AscentDone = idle && facts.Report.Program == FlightProgramId.SurfaceAscent;
            moments.OrbitAfterAscent = moments.AscentDone && !memory.AscentDone;

            moments.Prep = facts.Active == FlightProgramId.Entry && (facts.EntryPhase == ProgramPhase.None || facts.EntryPhase == ProgramPhase.EntryPrep);
            moments.EntryPrep = moments.Prep && !memory.Prep;
            return moments;
        }

        /// <summary>Writes what this step takes into <paramref name="memory"/> (before the snapshots, so each already holds it).</summary>
        public static void Remember(CheckpointMemory memory, in CheckpointFacts facts, in CheckpointMoments moments)
        {
            if (moments.Launch)
            {
                memory.Launched = facts.Vehicle;
                memory.LaunchBody = facts.Body;
            }

            memory.OrbitReached = moments.OrbitReached ? facts.Vehicle : memory.OrbitReached;
            memory.BurnDoneNode = moments.BurnDone ? facts.Report.NodeId : memory.BurnDoneNode;
            memory.BurnNode = moments.BeforeBurn ? facts.Execution.NodeId : memory.BurnNode;
            memory.AscentDone = moments.AscentDone;
            memory.Prep = moments.Prep;
            memory.LastSituation = facts.Situation;
        }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Takes the in-memory checkpoints (UX §12.1) at their moments, first in the step order (the state at a step boundary), for the active
    /// vehicle: the launch (the ascent engaged on the pad); before each program-engaged burn (EXEC on a node, <see cref="BurnLead"/> before
    /// its ignition: "TEI − 10 min"); the touchdown on an airless body; the orbit after ASCENT from a surface; ENTRY's PREP. What it has
    /// taken is <see cref="UniverseState.Checkpoints"/> (S5 T9, review C2), written <b>before</b> the snapshot is taken so the snapshot
    /// already records it: a restored checkpoint is never taken again, and a restore rewinds the memory with the rest of the state.
    /// </summary>
    public sealed class CheckpointPhase : ISimulationPhase
    {
        /// <summary>A program-engaged burn is checkpointed this long before its ignition, s (UX §12.1 "TEI − 10 min").</summary>
        public const double BurnLead = 600.0;

        readonly ISimulationCheckpoints _checkpoints;
        readonly IBodyCatalog _bodies;

        public CheckpointPhase(ISimulationCheckpoints checkpoints, IBodyCatalog bodies)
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

            CheckpointMemory memory = universe.Checkpoints;
            FlightProgramState program = vehicle.Program;
            BodyId body = vehicle.ReferenceBody;
            bool launch = memory.Launched != vehicle.Id && vehicle.Situation == Situation.Prelaunch && program.Active == FlightProgramId.Ascent;

            NodeExecutionMemory exec = program.Execution;
            bool burn = program.Active == FlightProgramId.Execute && exec.Phase != ProgramPhase.None && exec.NodeId != memory.BurnNode
                        && !BurnRemaining.IsIgnited(in exec) && exec.IgnitionTime - context.Time <= BurnLead;

            bool airless = !_bodies.Get(body).Atmosphere.HasAtmosphere;
            bool touchdown = vehicle.Situation == Situation.Landed && memory.LastSituation != Situation.Landed
                             && memory.LastSituation != Situation.Prelaunch && airless;

            bool ascentDone = !program.Engaged && program.Outcome == ProgramOutcome.Completed && program.Report.Program == FlightProgramId.SurfaceAscent;
            bool orbit = ascentDone && !memory.AscentDone;

            bool prep = program.Active == FlightProgramId.Entry && (program.Entry.Phase == ProgramPhase.None || program.Entry.Phase == ProgramPhase.EntryPrep);
            bool entryPrep = prep && !memory.Prep;

            // The memory first: each snapshot below already holds it, so a restore never re-takes what it restored to.
            memory.Launched = launch ? vehicle.Id : memory.Launched;
            memory.BurnNode = burn ? exec.NodeId : memory.BurnNode;
            memory.AscentDone = ascentDone;
            memory.Prep = prep;
            memory.LastSituation = vehicle.Situation;

            if (launch) _checkpoints.Take(CheckpointKind.Launch, body, -1);
            if (burn) _checkpoints.Take(CheckpointKind.BeforeBurn, body, exec.NodeId);
            if (touchdown) _checkpoints.Take(CheckpointKind.Touchdown, body, -1);
            if (orbit) _checkpoints.Take(CheckpointKind.OrbitAfterAscent, body, -1);
            if (entryPrep) _checkpoints.Take(CheckpointKind.EntryPrep, body, -1);
        }
    }
}

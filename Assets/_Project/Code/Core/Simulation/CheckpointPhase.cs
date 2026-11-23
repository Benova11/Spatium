using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Takes the in-memory checkpoints (UX §12.1) at their moments, first in the step order (the state at a step boundary), for the active
    /// vehicle: the launch (the ascent engaged on the pad); before each program-engaged burn (EXEC on a node, <see cref="BurnLead"/> before
    /// its ignition: "TEI − 10 min"); the touchdown on an airless body; the orbit after ASCENT from a surface; ENTRY's PREP. Its memory
    /// (what it has taken) is its own and in memory only, like the checkpoints.
    /// </summary>
    public sealed class CheckpointPhase : ISimulationPhase
    {
        /// <summary>A program-engaged burn is checkpointed this long before its ignition, s (UX §12.1 "TEI − 10 min").</summary>
        public const double BurnLead = 600.0;

        readonly ISimulationCheckpoints _checkpoints;
        readonly IBodyCatalog _bodies;
        bool _launch, _ascentDone, _prep;
        int _burnNode = -1;
        Situation _last;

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

            FlightProgramState program = vehicle.Program;
            BodyId body = vehicle.ReferenceBody;
            if (!_launch && vehicle.Situation == Situation.Prelaunch && program.Active == FlightProgramId.Ascent)
            {
                _launch = true;
                _checkpoints.Take(CheckpointKind.Launch, body, -1);
            }

            NodeExecutionMemory exec = program.Execution;
            if (program.Active == FlightProgramId.Execute && exec.Phase != ProgramPhase.None && exec.NodeId != _burnNode
                && !BurnRemaining.IsIgnited(in exec) && exec.IgnitionTime - context.Time <= BurnLead)
            {
                _burnNode = exec.NodeId;
                _checkpoints.Take(CheckpointKind.BeforeBurn, body, exec.NodeId);
            }

            bool airless = !_bodies.Get(body).Atmosphere.HasAtmosphere;
            if (vehicle.Situation == Situation.Landed && _last != Situation.Landed && _last != Situation.Prelaunch && airless)
            {
                _checkpoints.Take(CheckpointKind.Touchdown, body, -1);
            }

            bool ascentDone = !program.Engaged && program.Outcome == ProgramOutcome.Completed && program.Report.Program == FlightProgramId.SurfaceAscent;
            if (ascentDone && !_ascentDone)
            {
                _checkpoints.Take(CheckpointKind.OrbitAfterAscent, body, -1);
            }

            bool prep = program.Active == FlightProgramId.Entry && (program.Entry.Phase == ProgramPhase.None || program.Entry.Phase == ProgramPhase.EntryPrep);
            if (prep && !_prep)
            {
                _checkpoints.Take(CheckpointKind.EntryPrep, body, -1);
            }

            _ascentDone = ascentDone;
            _prep = prep;
            _last = vehicle.Situation;
        }
    }
}

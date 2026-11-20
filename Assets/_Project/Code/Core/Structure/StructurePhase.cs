using System;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// Structural loads and break-up (ADR-0018), after the force phases (Propulsion, Aerodynamics, Gravity) and before
    /// Contact and Integration. For every vehicle off rails (coasting and destroyed vehicles carry no loads; their list is
    /// cleared) it evaluates <see cref="IStructuralModel"/> into <see cref="VehicleState.Structure"/> and keeps the
    /// flight's peak (<see cref="VehicleState.MaxStructuralLoad"/>). When the worst connection's utilisation exceeds 1 the
    /// vehicle breaks there — <b>at most one break per vehicle per step</b> (the worst connection; the pieces are evaluated
    /// again next step) — through <see cref="ISeparationService.Break"/> (no impulse: momentum conserved), after
    /// <see cref="PartBroken"/> is published. The step's forces, already summed for the whole vehicle, are then shared out:
    /// each piece gets the per-part records on its own parts (re-indexed), their sum and moment about its own centre of
    /// mass, the unrecorded remainder (reaction wheels) if it holds the old root, and the expelled mass in proportion to
    /// its thrust — so Integration moves each piece by its own forces in the very step it broke. Both pieces' loads are
    /// then evaluated again on those shares (<see cref="IStructureReader"/> never shows the pre-break list: one connection
    /// per part but the root on each piece, right after the break).
    /// <para>Cascades are bounded: a break turns one vehicle into two along an existing connection, so a vehicle of n parts
    /// becomes at most n pieces, one more per step at most; single parts have no connection left to break. No further cap
    /// is needed. Allocation-free except when a vehicle breaks.</para>
    /// </summary>
    public sealed class StructurePhase : ISimulationPhase
    {
        readonly IStructuralModel _model;
        readonly ISeparationService _separation;
        readonly IMassProperties _mass;
        readonly ISimulationEventSink _events;

        // Scratch for a break: the whole vehicle's records, and its forces beyond them (vehicle frame) to share out.
        PartForceRecord[] _records = new PartForceRecord[16];
        Vector3d _unrecordedForce, _unrecordedTorque, _gravity;
        double _massExpelled, _thrust;
        int _rootInstanceId;

        public StructurePhase(IStructuralModel model, ISeparationService separation, IMassProperties mass, ISimulationEventSink events)
        {
            _model = model;
            _separation = separation;
            _mass = mass;
            _events = events;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            // Pieces created by a break this step are not evaluated until the next one.
            int count = universe.Vehicles.Count;
            for (int v = 0; v < count; v++)
            {
                VehicleState vehicle = universe.Vehicles[v];
                if (vehicle.Situation == Situation.Destroyed || vehicle.Situation == Situation.Coasting)
                {
                    vehicle.Structure.Clear();
                    continue;
                }

                _model.Evaluate(vehicle, in context, vehicle.Structure);
                if (vehicle.Structure.WorstIndex < 0)
                {
                    continue;
                }

                ConnectionLoad worst = vehicle.Structure.Worst;
                if (worst.Utilisation > vehicle.MaxStructuralLoad.Utilisation)
                {
                    vehicle.MaxStructuralLoad = new StructuralPeak(worst.Utilisation, worst.Governing, worst.ChildPartInstanceId, context.Time);
                }

                if (worst.Utilisation > 1)
                {
                    Break(universe, vehicle, in worst, in context);
                }
            }
        }

        void Break(UniverseState universe, VehicleState vehicle, in ConnectionLoad worst, in StepContext context)
        {
            // The whole vehicle's forces this step, before the part list changes.
            ForceAccumulator forces = vehicle.Forces;
            PartForceRecords records = forces.Parts;
            int recordCount = records.StepIndex == context.StepIndex ? records.Count : 0;
            if (_records.Length < recordCount)
            {
                Array.Resize(ref _records, System.Math.Max(recordCount, _records.Length * 2));
            }

            Vector3d com = _mass.Get(vehicle).CentreOfMass;
            Vector3d recordedForce = Vector3d.Zero, recordedMoment = Vector3d.Zero;
            double thrust = 0;
            for (int k = 0; k < recordCount; k++)
            {
                PartForceRecord record = records[k];
                _records[k] = record;
                recordedForce += record.Force;
                recordedMoment += Vector3d.Cross(record.Point - com, record.Force);
                thrust += record.Source == PartForceSource.Thrust ? record.Force.Magnitude : 0;
            }

            _unrecordedForce = vehicle.Attitude.Inverse.Rotate(forces.Force) - recordedForce;
            _unrecordedTorque = forces.Torque - recordedMoment;
            _massExpelled = forces.MassExpelled;
            _thrust = thrust;
            _gravity = forces.GravityAcceleration;
            _rootInstanceId = vehicle.Parts[RootIndex(vehicle)].InstanceId;

            _events.Publish(new PartBroken(context.Time, vehicle.Id, worst.ChildPartInstanceId, worst.Governing, worst.Load, worst.Limit));
            VehicleState other = _separation.Break(universe, vehicle, worst.ChildPartInstanceId);
            // The broken-off piece flew the same flight: it starts from its peak (the break itself), not from none.
            other.MaxStructuralLoad = vehicle.MaxStructuralLoad;
            Share(vehicle, recordCount, in context);
            Share(other, recordCount, in context);

            // The pre-break loads named a failed connection and parts now on the other piece: both pieces are evaluated
            // again on their own parts and forces, so the structure reader describes the post-break state from this step on
            // (a piece past its limit breaks in the next step, as the class remarks say).
            _model.Evaluate(vehicle, in context, vehicle.Structure);
            _model.Evaluate(other, in context, other.Structure);
        }

        /// <summary>Gives <paramref name="piece"/> the recorded forces on its own parts and its share of the rest.</summary>
        void Share(VehicleState piece, int recordCount, in StepContext context)
        {
            Vector3d com = _mass.Get(piece).CentreOfMass;
            ForceAccumulator forces = piece.Forces;
            forces.Parts.Restart(context.StepIndex);
            Vector3d force = Vector3d.Zero, torque = Vector3d.Zero;
            double thrust = 0;
            for (int k = 0; k < recordCount; k++)
            {
                PartForceRecord record = _records[k];
                int index = piece.IndexOfPart(record.PartInstanceId);
                if (index < 0)
                {
                    continue;
                }

                force += record.Force;
                torque += Vector3d.Cross(record.Point - com, record.Force);
                thrust += record.Source == PartForceSource.Thrust ? record.Force.Magnitude : 0;
                forces.Parts.Add(context.StepIndex, new PartForceRecord(index, record.PartInstanceId, record.Source, record.Force, record.Point));
            }

            bool holdsRoot = piece.IndexOfPart(_rootInstanceId) >= 0;
            if (holdsRoot)
            {
                force += _unrecordedForce;
                torque += _unrecordedTorque;
            }

            forces.Force = piece.Attitude.Rotate(force);
            forces.Torque = torque;
            forces.GravityAcceleration = _gravity;
            forces.MassExpelled = _thrust > 0 ? _massExpelled * thrust / _thrust : holdsRoot ? _massExpelled : 0;
        }

        static int RootIndex(VehicleState vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (vehicle.Parts[i].ParentInstanceId < 0)
                {
                    return i;
                }
            }

            return 0;
        }
    }
}

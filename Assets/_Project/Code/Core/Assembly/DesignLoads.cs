using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignLoads"/>. Each case is a detached vehicle state (identity attitude) with the case's
    /// forces written as the force phases write them, evaluated by the injected <see cref="IStructuralModel"/>:
    /// <list type="bullet">
    /// <item><b>Pad:</b> tanks as loaded, <see cref="Situation.Prelaunch"/> (held: the model puts the support on the clamps,
    /// else the lowest parts), gravity <see cref="ReferenceLoadCases.PadGravity"/> along −Z, engines off.</item>
    /// <item><b>Lift-off:</b> tanks as loaded, flying, the lift-off stage's engines at full limited thrust at its condition's
    /// pressure, no gimbal.</item>
    /// <item><b>Max-Q:</b> <see cref="IMaxQTrim"/>'s forces on the lift-off state.</item>
    /// <item><b>Stage burnout</b> (each propulsive stage): <see cref="IStageBurnouts"/>' state, its engines at their limited
    /// thrust at the pressure at burnout (<see cref="StageReadout.PressureAtBurnout"/>), throttled to
    /// <see cref="ReferenceLoadCases.AscentAccelerationLimit"/> when full thrust would exceed it — the ascent program flies no
    /// faster. Such a stage is also evaluated at full thrust, off the case list: a connection that full thrust would take over
    /// its design limit gets its <see cref="AccelerationHeadroom"/>.</item>
    /// </list>
    /// </summary>
    public sealed class DesignLoads : IDesignLoads
    {
        readonly IDesignVehicleBuilder _builder;
        readonly IStructuralModel _structure;
        readonly IStageBurnouts _burnouts;
        readonly IReferenceThrust _thrust;
        readonly IMaxQTrim _maxQ;
        readonly IMassProperties _mass;
        readonly ReferenceLoadCases _cases;
        readonly StructuralLoads _loads = new StructuralLoads();
        long _step = long.MinValue / 4;

        public DesignLoads(IDesignVehicleBuilder builder, IStructuralModel structure, IStageBurnouts burnouts, IReferenceThrust thrust,
            IMaxQTrim maxQ, IMassProperties mass, ReferenceLoadCases cases)
        {
            _builder = builder;
            _structure = structure;
            _burnouts = burnouts;
            _thrust = thrust;
            _maxQ = maxQ;
            _mass = mass;
            _cases = cases;
        }

        public LoadPrediction Predict(DesignVehicle vehicle, StagePerformance performance)
        {
            if (!vehicle.HasVehicle)
            {
                return LoadPrediction.Empty;
            }

            var cases = new List<LoadCase>();
            var results = new List<Dictionary<int, ConnectionLoad>>();
            var gravity = new Vector3d(0, 0, -_cases.PadGravity);

            VehicleState pad = _builder.Instantiate(vehicle);
            pad.Situation = Situation.Prelaunch;
            cases.Add(new LoadCase(LoadCaseKind.Pad, -1, 0, false));
            results.Add(Evaluate(pad, new PartForceRecord[0], gravity));

            int liftOff = performance.LiftOffStage;
            if (liftOff >= 0)
            {
                VehicleState released = _builder.Instantiate(vehicle);
                released.Situation = Situation.Flying;
                List<PartForceRecord> liftOffThrust = Thrust(released, liftOff, performance.Stages[liftOff].Condition.AmbientPressure);
                cases.Add(new LoadCase(LoadCaseKind.LiftOff, -1, AccelerationOf(released, liftOffThrust), false));
                results.Add(Evaluate(released, liftOffThrust, gravity));

                VehicleState maxQ = _builder.Instantiate(vehicle);
                maxQ.Situation = Situation.Flying;
                MaxQState trim = _maxQ.Solve(maxQ, vehicle.GeometryVersion, liftOff);
                cases.Add(new LoadCase(LoadCaseKind.MaxQ, -1, AccelerationOf(maxQ, trim.Records), false));
                results.Add(Evaluate(maxQ, trim.Records, gravity));
            }

            var fullThrust = new List<(int Case, double Acceleration, Dictionary<int, ConnectionLoad> Loads)>();
            for (int s = 0; s < performance.Stages.Count; s++)
            {
                if (!performance.Stages[s].IsPropulsive)
                {
                    continue;
                }

                VehicleState burnout = _burnouts.AtBurnout(vehicle, s);
                List<PartForceRecord> thrust = Thrust(burnout, s, performance.Stages[s].PressureAtBurnout);
                double acceleration = AccelerationOf(burnout, thrust);
                bool limited = acceleration > _cases.AscentAccelerationLimit;
                if (limited)
                {
                    fullThrust.Add((cases.Count, acceleration, Evaluate(burnout, thrust, gravity)));
                    Scale(thrust, _cases.AscentAccelerationLimit / acceleration);
                }

                cases.Add(new LoadCase(LoadCaseKind.StageBurnout, s, limited ? _cases.AscentAccelerationLimit : acceleration, limited));
                results.Add(Evaluate(burnout, thrust, gravity));
            }

            VehicleState full = _builder.Instantiate(vehicle);
            var connections = new List<ConnectionPrediction>();
            Dictionary<(int, string), Vector3d> nodes = NodePositions(vehicle.Geometry);
            var parts = new Dictionary<int, PartState>(full.Parts.Count);
            for (int i = 0; i < full.Parts.Count; i++)
            {
                parts[full.Parts[i].InstanceId] = full.Parts[i];
            }

            for (int i = 0; i < full.Parts.Count; i++)
            {
                PartState child = full.Parts[i];
                if (!parts.TryGetValue(child.ParentInstanceId, out PartState parent))
                {
                    continue;
                }

                var perCase = new ConnectionLoad[cases.Count];
                int worst = -1;
                for (int c = 0; c < cases.Count; c++)
                {
                    if (results[c].TryGetValue(child.InstanceId, out ConnectionLoad load))
                    {
                        perCase[c] = load;
                        if (load.Utilisation > 0 && (worst < 0 || load.Utilisation > perCase[worst].Utilisation))
                        {
                            worst = c;
                        }
                    }
                }

                connections.Add(new ConnectionPrediction(parent.InstanceId, child.InstanceId, ConnectionPoint(nodes, child, parent), perCase, worst,
                    Headroom(child.InstanceId, cases, perCase, fullThrust)));
            }

            return new LoadPrediction(cases, connections);
        }

        /// <summary>The child's attach node in the vehicle frame (<see cref="ConnectionGeometry"/>'s point), from the design geometry.</summary>
        static Vector3d ConnectionPoint(Dictionary<(int, string), Vector3d> nodes, PartState child, PartState parent) =>
            child.AttachNodeId != null && nodes.TryGetValue((child.InstanceId, child.AttachNodeId), out Vector3d point)
                ? point
                : (child.Position + parent.Position) * 0.5;

        static Dictionary<(int, string), Vector3d> NodePositions(DesignGeometry geometry)
        {
            var nodes = new Dictionary<(int, string), Vector3d>(geometry.Nodes.Count);
            for (int k = 0; k < geometry.Nodes.Count; k++)
            {
                nodes[(geometry.Nodes[k].InstanceId, geometry.Nodes[k].NodeId)] = geometry.Nodes[k].Position;
            }

            return nodes;
        }

        /// <summary>
        /// The lowest acceleration at which a throttled burnout case would put the connection over its design limit, where
        /// full thrust does and the limit does not; interpolated linearly between the limited and the full-thrust case.
        /// </summary>
        static AccelerationHeadroom Headroom(int child, IReadOnlyList<LoadCase> cases, ConnectionLoad[] perCase,
            List<(int Case, double Acceleration, Dictionary<int, ConnectionLoad> Loads)> fullThrust)
        {
            AccelerationHeadroom best = AccelerationHeadroom.None;
            for (int k = 0; k < fullThrust.Count; k++)
            {
                int c = fullThrust[k].Case;
                if (!fullThrust[k].Loads.TryGetValue(child, out ConnectionLoad full))
                {
                    continue;
                }

                double limited = perCase[c].DesignLimitUtilisation, unlimited = full.DesignLimitUtilisation;
                if (!(unlimited >= 1) || limited >= 1 || unlimited <= limited)
                {
                    continue;
                }

                LoadCase loadCase = cases[c];
                // Affine in a between the two cases: (a_lim, u_lim) and (a_full, u_full).
                double fullA = fullThrust[k].Acceleration;
                double at = loadCase.Acceleration + (1 - limited) * (fullA - loadCase.Acceleration) / (unlimited - limited);
                if (!best.IsSet || at < best.AccelerationAtDesignLimit)
                {
                    best = new AccelerationHeadroom(loadCase.StageIndex, at, loadCase.Acceleration, fullA, full.Governing);
                }
            }

            return best;
        }

        List<PartForceRecord> Thrust(VehicleState vehicle, int stage, double pressure)
        {
            var records = new List<PartForceRecord>();
            _thrust.AddRecords(_thrust.Engines(vehicle, stage, pressure), 0, records);
            return records;
        }

        /// <summary>The magnitude of the summed thrust (canted or gimballed engines partly cancel), N.</summary>
        static double Total(IReadOnlyList<PartForceRecord> records)
        {
            Vector3d total = Vector3d.Zero;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].Source == PartForceSource.Thrust)
                {
                    total += records[i].Force;
                }
            }

            return total.Magnitude;
        }

        double AccelerationOf(VehicleState vehicle, IReadOnlyList<PartForceRecord> records)
        {
            double mass = _mass.Get(vehicle).Mass;
            return mass > 0 ? Total(records) / mass : 0;
        }

        static void Scale(List<PartForceRecord> records, double factor)
        {
            for (int i = 0; i < records.Count; i++)
            {
                PartForceRecord r = records[i];
                records[i] = new PartForceRecord(r.PartIndex, r.PartInstanceId, r.Source, r.Force * factor, r.Point);
            }
        }

        Dictionary<int, ConnectionLoad> Evaluate(VehicleState vehicle, IReadOnlyList<PartForceRecord> records, Vector3d gravity)
        {
            long step = ++_step;
            Vector3d com = _mass.Get(vehicle).CentreOfMass;
            CaseForces.Write(vehicle, records, com, gravity, step);
            _structure.Evaluate(vehicle, new StepContext(0, 0, step), _loads);
            var byChild = new Dictionary<int, ConnectionLoad>(_loads.Count);
            for (int k = 0; k < _loads.Count; k++)
            {
                byChild[_loads[k].ChildPartInstanceId] = _loads[k];
            }

            return byChild;
        }
    }
}

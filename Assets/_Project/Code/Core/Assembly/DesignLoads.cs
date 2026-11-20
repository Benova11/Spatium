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
    /// <item><b>Stage burnout</b> (each propulsive stage): <see cref="IStageBurnouts"/>' state, its engines at full limited
    /// thrust at its condition's pressure.</item>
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
            cases.Add(new LoadCase(LoadCaseKind.Pad, -1));
            results.Add(Evaluate(pad, new PartForceRecord[0], gravity));

            int liftOff = performance.LiftOffStage;
            if (liftOff >= 0)
            {
                VehicleState released = _builder.Instantiate(vehicle);
                released.Situation = Situation.Flying;
                cases.Add(new LoadCase(LoadCaseKind.LiftOff, -1));
                results.Add(Evaluate(released, Thrust(released, liftOff, performance), gravity));

                VehicleState maxQ = _builder.Instantiate(vehicle);
                maxQ.Situation = Situation.Flying;
                cases.Add(new LoadCase(LoadCaseKind.MaxQ, -1));
                results.Add(Evaluate(maxQ, _maxQ.Solve(maxQ, vehicle.GeometryVersion, liftOff).Records, gravity));
            }

            for (int s = 0; s < performance.Stages.Count; s++)
            {
                if (!performance.Stages[s].IsPropulsive)
                {
                    continue;
                }

                VehicleState burnout = _burnouts.AtBurnout(vehicle, performance, s);
                cases.Add(new LoadCase(LoadCaseKind.StageBurnout, s));
                results.Add(Evaluate(burnout, Thrust(burnout, s, performance), gravity));
            }

            VehicleState full = _builder.Instantiate(vehicle);
            var connections = new List<ConnectionPrediction>();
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

                connections.Add(new ConnectionPrediction(parent.InstanceId, child.InstanceId, ConnectionPoint(vehicle.Geometry, child, parent), perCase, worst));
            }

            return new LoadPrediction(cases, connections);
        }

        /// <summary>The child's attach node in the vehicle frame (<see cref="ConnectionGeometry"/>'s point), from the design geometry.</summary>
        static Vector3d ConnectionPoint(DesignGeometry geometry, PartState child, PartState parent)
        {
            for (int k = 0; k < geometry.Nodes.Count; k++)
            {
                DesignNode node = geometry.Nodes[k];
                if (node.InstanceId == child.InstanceId && node.NodeId == child.AttachNodeId)
                {
                    return node.Position;
                }
            }

            return (child.Position + parent.Position) * 0.5;
        }

        IReadOnlyList<PartForceRecord> Thrust(VehicleState vehicle, int stage, StagePerformance performance)
        {
            var records = new List<PartForceRecord>();
            _thrust.AddRecords(_thrust.Engines(vehicle, stage, performance.Stages[stage].Condition.AmbientPressure), 0, records);
            return records;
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

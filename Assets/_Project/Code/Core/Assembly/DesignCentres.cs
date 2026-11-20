using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignCentres"/>: masses from <see cref="IMassProperties"/> (wet as loaded; dry with every
    /// tank emptied; the track at each propulsive stage's burnout from <see cref="IStageBurnouts"/>), thrust from
    /// <see cref="IReferenceThrust"/> at the lift-off stage's condition, the CoP from <see cref="IReferenceAerodynamics"/> at
    /// <see cref="ReferenceLoadCases.CentreOfPressure"/> and control authority from <see cref="IMaxQTrim"/>.
    /// </summary>
    public sealed class DesignCentres : IDesignCentres
    {
        const double MinimumNormalForce = 1e-9;

        readonly IDesignVehicleBuilder _builder;
        readonly IMassProperties _mass;
        readonly IStageBurnouts _burnouts;
        readonly IReferenceAerodynamics _aerodynamics;
        readonly IReferenceThrust _thrust;
        readonly IMaxQTrim _maxQ;
        readonly ReferenceLoadCases _cases;

        public DesignCentres(IDesignVehicleBuilder builder, IMassProperties mass, IStageBurnouts burnouts, IReferenceAerodynamics aerodynamics,
            IReferenceThrust thrust, IMaxQTrim maxQ, ReferenceLoadCases cases)
        {
            _builder = builder;
            _mass = mass;
            _burnouts = burnouts;
            _aerodynamics = aerodynamics;
            _thrust = thrust;
            _maxQ = maxQ;
            _cases = cases;
        }

        public CentresReadout Evaluate(DesignVehicle vehicle, StagePerformance performance)
        {
            if (!vehicle.HasVehicle)
            {
                return CentresReadout.None;
            }

            VehicleState wet = _builder.Instantiate(vehicle);
            Vector3d comWet = _mass.Get(wet).CentreOfMass;
            Vector3d comDry = _mass.Get(Emptied(_builder.Instantiate(vehicle))).CentreOfMass;

            var track = new List<CentreAtStage>();
            for (int s = 0; s < performance.Stages.Count; s++)
            {
                if (performance.Stages[s].IsPropulsive)
                {
                    track.Add(new CentreAtStage(s, _mass.Get(_burnouts.AtBurnout(vehicle, performance, s)).CentreOfMass));
                }
            }

            // Thrust of the lift-off stage.
            bool hasThrust = false;
            Vector3d cot = Vector3d.Zero, direction = Vector3d.Zero;
            double offset = 0, range = 0;
            int liftOff = performance.LiftOffStage;
            var records = new List<PartForceRecord>();
            if (liftOff >= 0)
            {
                IReadOnlyList<EngineThrust> engines = _thrust.Engines(wet, liftOff, performance.Stages[liftOff].Condition.AmbientPressure);
                _thrust.AddRecords(engines, 0, records);
                double total = 0;
                Vector3d sum = Vector3d.Zero, moment = Vector3d.Zero;
                range = double.MaxValue;
                for (int e = 0; e < records.Count; e++)
                {
                    double magnitude = records[e].Force.Magnitude;
                    total += magnitude;
                    sum += records[e].Force;
                    moment += records[e].Point * magnitude;
                    range = System.Math.Min(range, engines[e].Engine.GimbalRange);
                }

                if (total > 0 && sum.SqrMagnitude > 0)
                {
                    hasThrust = true;
                    cot = moment / total;
                    direction = sum.Normalized;
                    Vector3d toCom = comWet - cot;
                    offset = toCom.SqrMagnitude > 0 ? Vector3d.Angle(direction, toCom) : 0;
                }
                else
                {
                    range = 0;
                }
            }

            // Centre of pressure: where the normal force acts on the axis, in powered flight on the lift-off engines.
            IReadOnlyList<PartForceRecord> aero = _aerodynamics.Forces(wet, _cases.CentreOfPressure, vehicle.GeometryVersion, records);
            double normal = 0, momentY = 0;
            for (int k = 0; k < aero.Count; k++)
            {
                normal += aero[k].Force.X;
                momentY += Vector3d.Cross(aero[k].Point - comWet, aero[k].Force).Y;
            }

            bool hasCop = System.Math.Abs(normal) > MinimumNormalForce;
            Vector3d cop = hasCop ? new Vector3d(0, 0, comWet.Z + momentY / normal) : Vector3d.Zero;

            double aeroMoment = 0, gimbalMoment = 0;
            if (liftOff >= 0)
            {
                MaxQState maxQ = _maxQ.Solve(wet, vehicle.GeometryVersion, liftOff);
                aeroMoment = maxQ.AeroMoment;
                gimbalMoment = maxQ.GimbalMoment;
            }

            return new CentresReadout(comWet, comDry, track, hasThrust, cot, direction, offset, range, hasCop, cop, _cases.CentreOfPressure,
                aeroMoment, gimbalMoment);
        }

        static VehicleState Emptied(VehicleState vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                List<IPartModuleState> modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is TankModuleState tank)
                    {
                        tank.Amount = 0;
                    }
                }
            }

            vehicle.InvalidateMass();
            return vehicle;
        }
    }
}

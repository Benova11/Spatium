using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IMaxQTrim"/>. The flow's angle of attack lies in the X–Z plane, so the aerodynamic moment is
    /// about Y; a moment −M_y turns the nose away from the flow (destabilising). The gimbal pitch s (the same fraction of
    /// range on every engine) is found by bisection on M_y(aero) + M_y(thrust, s) = 0; the available moment is half the
    /// thrust moment's swing between s = −1 and +1.
    /// </summary>
    public sealed class MaxQTrim : IMaxQTrim
    {
        const int Iterations = 60;

        readonly IReferenceAerodynamics _aerodynamics;
        readonly IReferenceThrust _thrust;
        readonly IMassProperties _mass;
        readonly ReferenceLoadCases _cases;

        public MaxQTrim(IReferenceAerodynamics aerodynamics, IReferenceThrust thrust, IMassProperties mass, ReferenceLoadCases cases)
        {
            _aerodynamics = aerodynamics;
            _thrust = thrust;
            _mass = mass;
            _cases = cases;
        }

        public MaxQState Solve(VehicleState liftOff, int geometryVersion, int liftOffStage)
        {
            Vector3d com = _mass.Get(liftOff).CentreOfMass;
            IReadOnlyList<EngineThrust> engines = _thrust.Engines(liftOff, liftOffStage, _cases.PressureOf(_cases.MaxQ));
            var scratch = new List<PartForceRecord>(engines.Count);
            _thrust.AddRecords(engines, 0, scratch);
            IReadOnlyList<PartForceRecord> aero = _aerodynamics.Forces(liftOff, _cases.MaxQ, geometryVersion, scratch);
            double aeroMoment = Moment(aero, com);

            double up = aeroMoment + ThrustMoment(engines, 1, com, scratch);
            double down = aeroMoment + ThrustMoment(engines, -1, com, scratch);
            double gimbal = 0.5 * System.Math.Abs(up - down);
            double trim;
            if (up * down <= 0)
            {
                double low = -1, high = 1, fLow = down;
                for (int i = 0; i < Iterations; i++)
                {
                    double mid = 0.5 * (low + high);
                    double f = aeroMoment + ThrustMoment(engines, mid, com, scratch);
                    if ((f <= 0) == (fLow <= 0))
                    {
                        low = mid;
                        fLow = f;
                    }
                    else
                    {
                        high = mid;
                    }
                }

                trim = 0.5 * (low + high);
            }
            else
            {
                trim = System.Math.Abs(up) < System.Math.Abs(down) ? 1 : -1;
            }

            var records = new List<PartForceRecord>(aero.Count + engines.Count);
            records.AddRange(aero);
            _thrust.AddRecords(engines, engines.Count > 0 ? trim : 0, records);
            return new MaxQState(records, -aeroMoment, gimbal, trim);
        }

        double ThrustMoment(IReadOnlyList<EngineThrust> engines, double pitch, Vector3d com, List<PartForceRecord> scratch)
        {
            scratch.Clear();
            _thrust.AddRecords(engines, pitch, scratch);
            return Moment(scratch, com);
        }

        /// <summary>Σ (point − com) × force, Y component.</summary>
        static double Moment(IReadOnlyList<PartForceRecord> records, Vector3d com)
        {
            double moment = 0;
            for (int k = 0; k < records.Count; k++)
            {
                moment += Vector3d.Cross(records[k].Point - com, records[k].Force).Y;
            }

            return moment;
        }
    }
}

using System.Text;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The Sprint-1 scripted ascent, headless: the two-stage launcher on the Cape pad, flown by
    /// <see cref="GravityTurnGuidance"/> one fixed step at a time (vacuum physics). Records the figures the mission run
    /// asserts and a compact telemetry table.
    /// </summary>
    public sealed class AscentMission
    {
        public const double TargetApoapsis = 200000;
        public const double TargetPeriapsis = 185000;

        public AscentMission()
        {
            Sim = TestSimulation.Earth();
            Vehicle = Sim.SpawnOnPad(TestVehicles.TwoStageLauncher(), TestVehicles.Cape);
        }

        /// <summary>
        /// Vertical to 60 m/s, then a turn down to 5° above the horizon at 250 km (shape 0.5), due east, acceleration
        /// limited to 4 g. Chosen from a sweep (turn end 120–300 km × shape 0.4–0.8 × final pitch 0/5°, every one of which
        /// reached orbit in vacuum) for its margin: its neighbours all reach orbit in under 1 200 s.
        /// </summary>
        public static AscentParameters Parameters => new AscentParameters(
            TargetApoapsis, TargetPeriapsis, 60.0, 250000.0, 0.5, 5.0 * MathD.DegreesToRadians, 0.5 * System.Math.PI, 4.0 * 9.80665);

        public TestSimulation Sim { get; }
        public VehicleState Vehicle { get; }
        public double MaxAcceleration { get; private set; }
        public double DeltaVUsed { get; private set; }
        public double OrbitTime { get; private set; } = double.NaN;
        public StringBuilder Table { get; } = new StringBuilder();

        /// <summary>Flies until the guidance reports the orbit done (periapsis at target, throttle closed) or <paramref name="maxSeconds"/>.</summary>
        public bool FlyToOrbit(double maxSeconds)
        {
            AscentParameters parameters = Parameters;
            Table.AppendLine("    t s |  alt km | speed m/s | pitch ° |   mass t |  Ap km |  Pe km");
            int steps = (int)(maxSeconds / Sim.Settings.FixedStep);
            double nextRow = 0;
            for (int i = 0; i < steps; i++)
            {
                ControlInput input = Sim.Guidance.Guide(Vehicle, parameters);
                Sim.Inputs.Write(Vehicle.Id, in input);
                Sim.Steps(1);

                double a = Vehicle.ProperAcceleration.Magnitude;
                MaxAcceleration = System.Math.Max(MaxAcceleration, a);
                DeltaVUsed += a * Sim.Settings.FixedStep;

                Sim.Orbits.TryGet(Vehicle.Id, out OrbitReadout readout);
                double t = Sim.Universe.Time;
                bool done = readout.Orbit.PeriapsisAltitude >= parameters.TargetPeriapsisAltitude && Vehicle.Throttle == 0;
                if (t >= nextRow || done)
                {
                    Table.AppendLine(
                        $"{t,7:F1} | {readout.Local.Altitude / 1000,7:F2} | {readout.Local.OrbitalSpeed,9:F1} | " +
                        $"{readout.Local.Pitch * MathD.RadiansToDegrees,7:F1} | {Vehicle.Mass / 1000,8:F2} | " +
                        $"{Clip(readout.Orbit.ApoapsisAltitude / 1000),6:F1} | {Clip(readout.Orbit.PeriapsisAltitude / 1000),6:F1}");
                    nextRow += 20;
                }

                if (done)
                {
                    OrbitTime = t;
                    return true;
                }
            }

            return false;
        }

        static double Clip(double km) => System.Math.Max(-9999.9, System.Math.Min(99999.9, km));
    }
}

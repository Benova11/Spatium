using System.Text;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The Sprint-1 scripted ascent, headless: a launcher on the Cape pad, flown by <see cref="GravityTurnGuidance"/> one
    /// fixed step at a time (vacuum physics) to a 200 km circular orbit. Records the figures the mission run asserts and a
    /// compact telemetry table.
    /// </summary>
    public sealed class AscentMission
    {
        public const double TargetAltitude = 200000;

        /// <summary>The two-stage test launcher (<see cref="TestVehicles.TwoStageLauncher"/>).</summary>
        public AscentMission()
            : this(TestVehicles.TwoStageLauncher())
        {
        }

        public AscentMission(VehicleBlueprint blueprint)
        {
            Sim = TestSimulation.Earth();
            Vehicle = Sim.SpawnOnPad(blueprint, TestVehicles.Cape);
            StartMass = Sim.Mass.Get(Vehicle).Mass;
        }

        /// <summary>
        /// Vertical to 40 m/s, then an open-loop turn (toward 5° above the horizon at 100 km, shape 0.3 — an early, quick
        /// turn: there is no air yet) to the 60 km handover (about first-stage burnout), then the closed loop to 200 km
        /// circular; due east; acceleration limited to 4 g; fairing jettison above 110 km. Chosen from a sweep (shape
        /// 0.3–0.5 × turn end 60–300 km × handover 1–100 km, both launchers): its neighbours use under 8.95 km/s.
        /// </summary>
        public static AscentParameters Parameters => new AscentParameters(
            TargetAltitude, 40.0, 100000.0, 0.3, 5.0 * MathD.DegreesToRadians, 60000.0, 0.5 * System.Math.PI, 4.0 * 9.80665, 110000.0);

        public TestSimulation Sim { get; }
        public VehicleState Vehicle { get; }
        public double StartMass { get; }
        public double MaxAcceleration { get; private set; }
        public double DeltaVUsed { get; private set; }
        public double OrbitTime { get; private set; } = double.NaN;
        public StringBuilder Table { get; } = new StringBuilder();

        /// <summary>Flies until the guidance has closed the throttle in orbit (periapsis within its tolerance of the target) or <paramref name="maxSeconds"/>.</summary>
        public bool FlyToOrbit(double maxSeconds)
        {
            AscentParameters parameters = Parameters;
            Table.AppendLine("    t s |  alt km | speed m/s | pitch ° |   mass t |  Ap km |  Pe km");
            int steps = (int)(maxSeconds / Sim.Settings.FixedStep);
            double nextRow = 0;
            double start = Sim.Universe.Time;
            for (int i = 0; i < steps; i++)
            {
                ControlInput input = Sim.Guidance.Guide(Sim.Reader(Vehicle), parameters);
                Sim.Inputs.Write(Vehicle.Id, in input);
                Sim.Steps(1);

                double a = Vehicle.ProperAcceleration.Magnitude;
                MaxAcceleration = System.Math.Max(MaxAcceleration, a);
                DeltaVUsed += a * Sim.Settings.FixedStep;

                Sim.Orbits.TryGet(Vehicle.Id, out OrbitReadout readout);
                double t = Sim.Universe.Time - start;
                bool done = readout.Orbit.IsClosed && readout.Orbit.PeriapsisAltitude >= TargetAltitude - GravityTurnGuidance.OrbitTolerance &&
                            Vehicle.Throttle == 0;
                if (t >= nextRow || done)
                {
                    Table.AppendLine(
                        $"{t,7:F1} | {readout.Local.Altitude / 1000,7:F2} | {readout.Local.OrbitalSpeed,9:F1} | " +
                        $"{readout.Local.Pitch * MathD.RadiansToDegrees,7:F1} | {Sim.Mass.Get(Vehicle).Mass / 1000,8:F2} | " +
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

        /// <summary>Propellant left on the orbiter, kg.</summary>
        public double PropellantLeft()
        {
            double left = 0;
            foreach (PartState part in Vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is TankModuleState tank)
                    {
                        left += tank.Amount;
                    }
                }
            }

            return left;
        }

        static double Clip(double km) => System.Math.Max(-9999.9, System.Math.Min(99999.9, km));
    }
}

using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The lunar landing (flight-dynamics brief §D acceptance; category LongRun): LV-9's lander stack (descent stage, return
    /// stage, capsule; as-built masses less the LOI propellant, 912 m/s on the descent stage) in a 100 km circular lunar orbit
    /// over SW Mare Tranquillitatis; the deorbit node (≈ 19.5 m/s retrograde) flown by EXEC onto 100 × 15 km; then DESCENT from
    /// ARMED to LANDED at the site 0.7° N, 23.5° E on the real LOLA terrain when the grids are checked out (else a plane at the
    /// site's elevation, −1.9 km).
    /// <para>Acceptance: within 100 m of the site; touchdown inside the contact limits (vertical ≤ the 3.0 m/s limit, horizontal
    /// small, upright, outcome Landed); Δv from PDI ≤ 2,100 m/s (brief 2,000 (U ±5 %)), braking saturated &lt; 5 %;
    /// propellant left in the descent stage.</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class LunarLandingMissionTests
    {
        const double Degree = MathD.DegreesToRadians;
        static readonly BodyId Moon = TestBodies.Moon;
        static readonly double SiteLatitude = 0.7 * Degree, SiteLongitude = 23.5 * Degree;

        /// <summary>The LOI the descent stage flew before (brief §D: 912 m/s on the free-return arrival).</summary>
        const double LoiDeltaV = 912.0;

        /// <summary>Periapsis this far (orbit angle) before the site: PDI near periapsis, then the braking arc (≈ 480 km).</summary>
        const double PeriapsisLead = 16.0 * Degree;

        /// <summary>The redesignation flown in APPROACH, m to the left of the approach.</summary>
        const double Redesignation = 150.0;

        /// <summary>Brief §D lighting: the Sun 7–15° above the site at touchdown (Apollo landed at 5–14°); aimed at 11°.</summary>
        static readonly double SunAtTouchdown = 11.0 * Degree;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        /// <summary>How long the pilot flies by hand (the program's last command held) before re-engaging, s.</summary>
        const double HandFlown = 3.0;

        /// <param name="takeOverIn">
        /// None: the program flies throughout. APPROACH or TERMINAL (S4 T11 blocker): the pilot takes over 5 s into that phase, flies
        /// <see cref="HandFlown"/> s with the program's last command held, and re-engages DESCENT — it must continue in that phase,
        /// not restart at ARMED, and land inside the limits.
        /// </param>
        [TestCase(ProgramPhase.None)]
        [TestCase(ProgramPhase.DescentApproach)]
        [TestCase(ProgramPhase.DescentTerminal)]
        public void Deorbit_by_EXEC_then_DESCENT_lands_at_the_Tranquillitatis_site(ProgramPhase takeOverIn)
        {
            PartCatalog catalog = TestLv9.Catalog();
            BodyCatalog bodies = TestBodies.CreateCatalog();
            bool lola = LolaTerrain.TryLoad(bodies, out ITerrainModel terrain);
            if (!lola)
            {
                terrain = new PlaneTerrain(Moon, TestBodies.MoonRadius - 1900.0, new GeodeticCoordinate(SiteLatitude, SiteLongitude, 0), 0.0);
            }

            TestSimulation sim = TestSimulation.OverTerrain(terrain, catalog);
            double mu = TestBodies.MoonMu, radius = TestBodies.MoonRadius, r = radius + 100e3;
            double vc = System.Math.Sqrt(mu / r), period = MathD.TwoPi * r / vc;
            double rp = radius + 15e3, va = System.Math.Sqrt(mu * 2 * rp / (r * (r + rp)));

            // Geometry: the site where it will be at the landing (deorbit + half a period + braking), the orbit through it heading east.
            double deorbit = 900.0, landing = deorbit + 0.5 * period + 700.0;
            // Lighting (brief §D): the epoch moved to the first lunar morning with the Sun 11° above the site at the landing.
            sim.Universe.Restore(MorningEpoch(sim, sim.Universe.Time, landing), 0, sim.Settings.FixedStep);
            Vector3d site = sim.Frames.SurfacePosition(Moon, new GeodeticCoordinate(SiteLatitude, SiteLongitude, 0), sim.Universe.Time + landing).Normalized;
            Vector3d pole = sim.Frames.AngularVelocity(Moon).Normalized;
            Vector3d east = Vector3d.Cross(pole, site).Normalized;
            Vector3d normal = Vector3d.Cross(site, east).Normalized;
            QuaternionD toPeriapsis = QuaternionD.AxisAngle(normal, -PeriapsisLead);
            Vector3d periapsisDirection = toPeriapsis.Rotate(site);
            Vector3d deorbitDirection = -periapsisDirection;
            double startAngle = -vc / r * deorbit;
            Vector3d start = QuaternionD.AxisAngle(normal, startAngle).Rotate(deorbitDirection);
            Vector3d velocity = Vector3d.Cross(normal, start) * vc;
            QuaternionD retrograde = QuaternionD.FromTo(Vector3d.UnitZ, -velocity.Normalized);
            VehicleState vehicle = sim.Factory.Create(TestLv9.LanderStack(catalog),
                new VehiclePlacement(Moon, new StateVector(start * r, velocity), retrograde, Vector3d.Zero, Situation.Flying));
            sim.Universe.ActiveVehicleId = vehicle.Id;

            // After LOI: the descent stage lit (and idle), its LOI propellant gone.
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(1);
            double built = sim.Mass.Get(vehicle).Mass;
            double ve = TestLv9.LanderIspVac * PhysicalConstants.StandardGravity;
            double loi = built * (1 - System.Math.Exp(-LoiDeltaV / ve));
            int lander = vehicle.IndexOfPart(TestLv9.Lander);
            int section = sim.Topology.Get(vehicle).Section[lander];
            sim.Propellant.Draw(vehicle, section, TestParts.Lox, loi * TestVehicles.Lv1Lox);
            sim.Propellant.Draw(vehicle, section, TestVehicles.Ch4, loi * TestVehicles.Lv1Ch4);
            vehicle.InvalidateMass();
            double inOrbit = sim.Mass.Get(vehicle).Mass;
            double descentPropellant = DescentPropellant(sim, vehicle, section);

            Assert.That(sim.Targets.SetTarget(vehicle.Id, PlanTarget.ForSite(Moon, SiteLatitude, SiteLongitude)), Is.True);
            double deorbitTime = sim.Universe.Time + deorbit;
            int node = sim.PlanEditor.Add(vehicle.Id, deorbitTime).NodeId;
            sim.PlanEditor.SetComponents(vehicle.Id, node, -(vc - va), 0, 0);

            var watch = Stopwatch.StartNew();
            sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Execute));
            sim.StepUntil(() => vehicle.Program.Outcome != ProgramOutcome.None, (int)((deorbit + 300) / sim.Settings.FixedStep));
            FlightProgramState exec = vehicle.Program;
            Assert.That(exec.Outcome, Is.EqualTo(ProgramOutcome.Completed), "the deorbit burn");
            double periselene = Periapsis(vehicle.State, mu) - radius;
            TestContext.WriteLine($"stack {built / 1000:F2} t built, {inOrbit / 1000:F2} t after LOI ({descentPropellant / 1000:F2} t in the descent stage); " +
                                  $"deorbit {vc - va:F2} m/s, residual {exec.Report.Value2 * 1000:F1} mm/s → periselene {periselene / 1000:F2} km");

            Assert.That(sim.Computer.Availability(vehicle.Id, FlightProgramId.Descent).IsAvailable, Is.True,
                sim.Computer.Availability(vehicle.Id, FlightProgramId.Descent).ToString());
            sim.Inputs.TryRead(vehicle.Id, out pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Descent));
            double pdi = double.NaN, pdiPredicted = double.NaN, contact = double.NaN;
            int saturated = 0, braking = 0;
            double reach = double.NaN;
            RedesignationOutcome redesignated = RedesignationOutcome.NotInApproach;
            ProgramPhase last = ProgramPhase.None;
            WarpLimit brakingLimit = default, terminalLimit = default;
            double pdiAltitude = double.NaN, highest = double.NegativeInfinity, lowestThrottle = double.PositiveInfinity, highestThrottle = 0.0;
            double atApproach = double.NaN, atTerminal = double.NaN;
            double phaseEntered = double.NaN, tookOver = double.NaN;
            ProgramPhase resumedIn = ProgramPhase.None;
            sim.StepUntil(() =>
            {
                FlightProgramState program = vehicle.Program;
                if (takeOverIn != ProgramPhase.None && double.IsNaN(tookOver) && program.Active == FlightProgramId.Descent && program.Descent.Phase == takeOverIn)
                {
                    phaseEntered = double.IsNaN(phaseEntered) ? sim.Universe.Time : phaseEntered;
                    if (sim.Universe.Time - phaseEntered >= 5.0)
                    {
                        // The pilot takes over: the program's last command stays on the stick.
                        sim.Inputs.TryRead(vehicle.Id, out ControlInput held);
                        sim.Inputs.Write(vehicle.Id, held.DisengagedByPilot());
                        tookOver = sim.Universe.Time;
                        return false;
                    }
                }

                if (!double.IsNaN(tookOver) && resumedIn == ProgramPhase.None)
                {
                    if (program.Active == FlightProgramId.Descent && program.Descent.Phase != ProgramPhase.None)
                    {
                        resumedIn = program.Descent.Phase;
                        TestContext.WriteLine($"  {sim.Universe.Time:F1} s: re-engaged after {HandFlown} s by hand, resumed in {resumedIn}");
                    }
                    else if (program.Active == FlightProgramId.None && sim.Universe.Time - tookOver >= HandFlown)
                    {
                        sim.Inputs.TryRead(vehicle.Id, out ControlInput pilotNow);
                        sim.Inputs.Write(vehicle.Id, pilotNow.WithProgram(FlightProgramId.Descent));
                    }

                    if (program.Active != FlightProgramId.Descent)
                    {
                        return false;
                    }
                }

                if (program.Active == FlightProgramId.Descent)
                {
                    DescentMemory memory = program.Descent;
                    if (memory.Phase == ProgramPhase.DescentArmed && double.IsNaN(pdiPredicted) && !double.IsNaN(memory.PdiTime))
                    {
                        pdiPredicted = memory.PdiTime;
                    }

                    if (memory.Phase != last)
                    {
                        sim.Readouts.TryGet(vehicle.Id, 0, out SurfaceReadout s);
                        TestContext.WriteLine($"  {sim.Universe.Time:F1} s: {memory.Phase}, radar {s.RadarAltitude:F0} m, v_z {s.VerticalSpeed:F1}, v_h {s.HorizontalSpeed:F1} m/s, " +
                                              $"Δv used {memory.DeltaVUsed:F0} m/s, {sim.Computer.Status(vehicle.Id)}");
                        last = memory.Phase;
                        if (last == ProgramPhase.DescentBraking) pdi = sim.Universe.Time;
                        if (last == ProgramPhase.DescentApproach)
                        {
                            // One redesignation (UX §15 check 11): 150 m to the left of the approach, inside the footprint.
                            reach = sim.DescentCommands.ReachableRange(vehicle.Id);
                            redesignated = sim.DescentCommands.Redesignate(vehicle.Id, 0.0, Redesignation).Outcome;
                        }
                        if (last == ProgramPhase.DescentContact) contact = sim.Universe.Time;
                        if (last == ProgramPhase.DescentApproach) atApproach = memory.DeltaVUsed;
                        if (last == ProgramPhase.DescentTerminal) atTerminal = memory.DeltaVUsed;
                        if (last == ProgramPhase.DescentBraking) brakingLimit = sim.WarpLimits.Current();
                        if (last == ProgramPhase.DescentTerminal) terminalLimit = sim.WarpLimits.Current();
                    }

                    if (memory.Phase == ProgramPhase.DescentBraking)
                    {
                        double datum = vehicle.Position.Magnitude - radius;
                        pdiAltitude = double.IsNaN(pdiAltitude) ? datum : pdiAltitude;
                        highest = System.Math.Max(highest, datum);
                        lowestThrottle = System.Math.Min(lowestThrottle, memory.BrakingThrottle);
                        highestThrottle = System.Math.Max(highestThrottle, memory.BrakingThrottle);
                    }

                    saturated = memory.SaturatedSteps;
                    braking = memory.BrakingSteps;
                }

                return (program.Outcome != ProgramOutcome.None && program.Outcome != ProgramOutcome.InterruptedByPilot && program.Report.Program == FlightProgramId.Descent)
                       || vehicle.Situation == Situation.Destroyed;
            }, (int)(2 * period / sim.Settings.FixedStep));
            long ms = watch.ElapsedMilliseconds;

            FlightProgramState done = vehicle.Program;
            sim.Touchdowns.TryGetLastTouchdown(vehicle.Id, out TouchdownReport report);
            int landerIndex = vehicle.IndexOfPart(TestLv9.Lander);
            double left = landerIndex >= 0 ? DescentPropellant(sim, vehicle, sim.Topology.Get(vehicle).Section[landerIndex]) : 0.0;
            TestContext.WriteLine($"end at {sim.Universe.Time:F1} s: {vehicle.Situation}, {vehicle.Parts.Count} parts, breaks {sim.Events.Broken.Count}, " +
                                  $"destroyed {sim.Events.Destroyed.Count}");
            TestContext.WriteLine($"{(lola ? "LOLA" : "plane")} terrain; PDI at {pdi:F1} s (first predicted {pdiPredicted:F1} s); {done.Outcome}: " +
                                  $"{done.Report.Value2:F1} m from the site, Δv from PDI {done.Report.Value1:F1} m/s; braking saturated " +
                                  $"{100.0 * saturated / System.Math.Max(1, braking):F1} % of its steps; {ms} ms wall");
            if (report != null)
            {
                TestContext.WriteLine($"touchdown: sink {report.SinkRate:F2} m/s, horizontal {report.HorizontalSpeed:F2} m/s, tilt {report.Tilt / Degree:F2}°, " +
                                      $"slope {report.Slope / Degree:F2}°, settled tilt {report.SettledTilt / Degree:F2}°, {report.Outcome}; " +
                                      $"mass {sim.Mass.Get(vehicle).Mass / 1000:F2} t, descent propellant left {left / 1000:F2} t");
            }

            TestContext.WriteLine($"Δv: braking {atApproach:F0}, approach {atTerminal - atApproach:F0}, terminal {done.Report.Value1 - atTerminal:F0} m/s; braking from " +
                                  $"{pdiAltitude:F0} m above the datum at PDI, highest {highest:F0} m (climb {highest - pdiAltitude:F0} m), throttle {lowestThrottle:F3}–{highestThrottle:F3}");
            TestContext.WriteLine($"redesignation {Redesignation} m left at the high gate: {redesignated} (footprint {reach:F0} m)");
            Assert.That(redesignated, Is.EqualTo(RedesignationOutcome.Moved), "the redesignation was taken");
            Assert.That(resumedIn, Is.EqualTo(takeOverIn), "re-engaged in the phase it was taken over in");
            Assert.That(done.Outcome, Is.EqualTo(ProgramOutcome.Landed));
            Assert.That(report.Outcome, Is.EqualTo(TouchdownOutcome.Landed));
            Assert.That(done.Report.Value2, Is.LessThanOrEqualTo(100.0), "within 100 m of the (redesignated) site");
            sim.SiteReadouts.TryGetTarget(vehicle.Id, out SiteReadout landed);
            TestContext.WriteLine($"site {landed.Latitude / Degree:F4}° N {landed.Longitude / Degree:F4}° E: elevation {landed.Elevation:F0} m, slope {landed.Slope / Degree:F2}°, " +
                                  $"Sun {landed.SunElevation / Degree:F1}°");
            Assert.That(report.SinkRate, Is.LessThanOrEqualTo(TouchdownLimits.Default.MaxSinkRate), "vertical within the limit");
            Assert.That(report.HorizontalSpeed, Is.LessThanOrEqualTo(0.3), "horizontal small (brief: < 0.3 m/s)");
            Assert.That(report.SettledTilt, Is.LessThan(report.TipLimit), "upright");
            // Brief §D acceptance: Δv from PDI ≤ 2,000 m/s (U ±5 %): bound at its top, 2,100 (as built S4 T10: 2,034 — braking 1,723 at a
            // constant 0.90 throttle, approach and terminal as before); braking saturated under 5 % of its steps.
            Assert.That(done.Report.Value1, Is.LessThanOrEqualTo(2100.0), "Δv from PDI (brief 2,000 ±5 %)");
            Assert.That((double)saturated / System.Math.Max(1, braking), Is.LessThan(0.05), "braking saturated (brief: < 5 %)");
            Assert.That(left, Is.GreaterThan(0.0), "propellant left in the descent stage");
            Assert.That(landed.SunElevation / Degree, Is.InRange(7.0, 15.0), "the Sun low over the site at touchdown");
            Assert.That(brakingLimit.Reason, Is.Not.EqualTo(WarpLimitReason.Landing), "physics warp allowed while braking high up");
            Assert.That(terminalLimit.MaxRate, Is.EqualTo(1.0), "real time below 500 m");
            Assert.That(terminalLimit.Reason, Is.EqualTo(WarpLimitReason.Landing));
        }

        /// <summary>
        /// The first time from <paramref name="from"/> at which the Sun, <paramref name="landing"/> seconds later, stands at
        /// <see cref="SunAtTouchdown"/> above the site and rising (scan in 10 min steps over a synodic month, then bisection).
        /// </summary>
        static double MorningEpoch(TestSimulation sim, double from, double landing)
        {
            double Elevation(double t) => sim.SiteReadouts.SunElevation(Moon, SiteLatitude, SiteLongitude, t + landing) - SunAtTouchdown;
            double a = from, fa = Elevation(a);
            for (double b = from + 600.0; b < from + 31 * 86400.0; b += 600.0)
            {
                double fb = Elevation(b);
                if (fa < 0 && fb >= 0)
                {
                    for (int i = 0; i < 40; i++)
                    {
                        double m = 0.5 * (a + b);
                        if (Elevation(m) < 0) a = m; else b = m;
                    }

                    return b;
                }

                a = b;
                fa = fb;
            }

            return from;
        }

        static double DescentPropellant(TestSimulation sim, VehicleState vehicle, int section) =>
            sim.Propellant.Available(vehicle, section, TestParts.Lox) + sim.Propellant.Available(vehicle, section, TestVehicles.Ch4);

        static double Periapsis(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            return a * (1 - System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a))));
        }
    }
}

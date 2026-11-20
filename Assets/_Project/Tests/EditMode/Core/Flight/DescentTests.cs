using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// DESCENT's analytic checks (flight-dynamics brief §D, §G): the ZEM/ZEV law in a constant-gravity vacuum reaches its target
    /// state exactly in the stated time (closed form) and is its own closed-loop trajectory; TERMINAL holds the commanded descent
    /// rate (−1.5, then −1.0 m/s below 15 m) and cuts the engine at the first pad contact; the engage refusals name their reason.
    /// </summary>
    public sealed class DescentTests
    {
        static readonly BodyId Moon = TestBodies.Moon;
        static readonly GeodeticCoordinate Site = new GeodeticCoordinate(0.0, 0.4, 0.0);

        /// <summary>
        /// Constant g, the law a = 6·ZEM/T² − 2·ZEV/T and its rate ȧ: flown open loop a(τ) = a₀ + ȧτ, the closed form
        /// r(T) = r₀ + v₀T + ½gT² + ½a₀T² + ȧT³/6, v(T) = v₀ + gT + a₀T + ½ȧT² is the target exactly; and the law re-evaluated at
        /// τ = T/3 on that trajectory (with T − τ to go) gives a₀ + ȧτ (closed-loop consistent).
        /// </summary>
        [Test]
        public void ZEM_ZEV_reaches_the_target_state_exactly_in_the_stated_time()
        {
            var g = new Vector3d(0, 0, -1.6242);
            var r0 = new Vector3d(-480e3, 3e3, 15e3);
            var v0 = new Vector3d(1690, -4, -2);
            var rT = new Vector3d(-4e3, 0, 2e3);
            var vT = new Vector3d(50, 0, -30);
            const double T = 540.0;
            Vector3d a0 = ZemZev.Acceleration(r0, v0, rT, vT, g, T);
            Vector3d rate = ZemZev.Rate(r0, v0, rT, vT, g, T);

            Vector3d rEnd = r0 + v0 * T + g * (0.5 * T * T) + a0 * (0.5 * T * T) + rate * (T * T * T / 6.0);
            Vector3d vEnd = v0 + g * T + a0 * T + rate * (0.5 * T * T);
            Assert.That((rEnd - rT).Magnitude, Is.LessThan(1e-9 * r0.Magnitude), "position at t_go");
            Assert.That((vEnd - vT).Magnitude, Is.LessThan(1e-9 * v0.Magnitude), "velocity at t_go");

            const double tau = T / 3.0;
            Vector3d rTau = r0 + v0 * tau + g * (0.5 * tau * tau) + a0 * (0.5 * tau * tau) + rate * (tau * tau * tau / 6.0);
            Vector3d vTau = v0 + g * tau + a0 * tau + rate * (0.5 * tau * tau);
            Vector3d again = ZemZev.Acceleration(rTau, vTau, rT, vT, g, T - tau);
            Assert.That((again - (a0 + rate * tau)).Magnitude, Is.LessThan(1e-9 * a0.Magnitude), "the law is its own trajectory");

            // The free-fall form is the same law: in a uniform field the free fall is r + vT + ½gT².
            Vector3d general = ZemZev.FromFreeFall(rT, vT, r0 + v0 * T + g * (0.5 * T * T), v0 + g * T, T);
            Assert.That((general - a0).Magnitude, Is.LessThan(1e-12 * a0.Magnitude));
        }

        /// <summary>
        /// TERMINAL on the powered test lander over a flat Moon: from 40 m at −3 m/s it settles on −1.5 m/s, then −1.0 m/s below 15 m
        /// radar altitude, nulls a 1 m/s drift, cuts the engine at the first pad contact, and completes Landed.
        /// </summary>
        [Test]
        public void Terminal_holds_the_commanded_rate_and_cuts_the_engine_at_contact()
        {
            TestSimulation sim = TestSimulation.OverTerrain(new PlaneTerrain(Moon, TestBodies.MoonRadius, Site, 0.0), TestLander.Catalog());
            Vector3d up = sim.Frames.SurfacePosition(Moon, Site, sim.Universe.Time).Normalized;
            Vector3d east = Vector3d.Cross(sim.Frames.AngularVelocity(Moon).Normalized, up).Normalized;
            VehicleState lander = TestLander.Place(sim, TestLander.Powered(0), Moon, Site, QuaternionD.Identity, 40.0, up * -3.0 + east * 1.0);
            sim.Input(lander, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            FlightProgramState program = lander.Program;
            program.Engage(FlightProgramId.Descent, null);
            program.BreakStamp = lander.StructuralBreaks;
            program.Descent = new DescentMemory
            {
                Phase = ProgramPhase.DescentTerminal, Body = Moon, SiteLatitude = Site.Latitude, SiteLongitude = Site.Longitude,
                SaturatedSince = double.NaN, ContactTime = double.NaN, SensedLast = lander.SensedDeltaV,
            };

            double upper = double.NaN, lower = double.NaN, drift = double.NaN, contactThrottle = double.NaN;
            int cutSteps = -1;
            sim.StepUntil(() =>
            {
                sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout s);
                if (double.IsNaN(upper) && s.RadarAltitude < 20 && s.RadarAltitude > 16) upper = s.VerticalSpeed;
                if (double.IsNaN(lower) && s.RadarAltitude < 1.0 && program.Descent.Phase == ProgramPhase.DescentTerminal) { lower = s.VerticalSpeed; drift = s.HorizontalSpeed; }
                if (program.Descent.Phase == ProgramPhase.DescentContact && cutSteps < 0)
                {
                    cutSteps = 0;
                    sim.Inputs.TryRead(lander.Id, out ControlInput command);
                    contactThrottle = command.Throttle;
                }

                return program.Outcome != ProgramOutcome.None;
            }, 6000);

            TestContext.WriteLine($"v_z {upper:F3} m/s at 16–20 m {lower:F3} m/s under 1 m (drift {drift:F3} m/s); throttle at contact {contactThrottle}; {program.Outcome}");
            Assert.That(upper, Is.EqualTo(-1.5).Within(0.02), "−1.5 m/s above 15 m");
            Assert.That(lower, Is.EqualTo(-1.0).Within(0.05), "−1.0 m/s below 15 m");
            Assert.That(drift, Is.LessThan(1.0), "the 1 m/s drift damped (this lander steers by its gimbal alone, slowly: the LongRun lander nulls it to < 0.01 m/s)");
            Assert.That(contactThrottle, Is.EqualTo(0.0), "engine cut at contact");
            Assert.That(program.Outcome, Is.EqualTo(ProgramOutcome.Landed));
        }

        [Test]
        public void Descent_refuses_with_its_reason()
        {
            // An atmosphere: the Earth.
            TestSimulation earth = TestSimulation.Earth(TestLander.Catalog());
            VehicleState inLeo = earth.Spawn(TestLander.Powered(0), new Vector3d(TestBodies.EarthRadius + 200e3, 0, 0), new Vector3d(0, 7784, 0),
                QuaternionD.Identity, Situation.Flying);
            Assert.That(earth.Computer.Availability(inLeo.Id, FlightProgramId.Descent).Kind, Is.EqualTo(ProgramRefusalKind.NotAirless));

            // A 100 km circular lunar orbit: periapsis too high, with the numbers.
            TestSimulation moon = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog());
            double r = TestBodies.MoonRadius + 100e3;
            VehicleState high = moon.Factory.Create(TestLander.Powered(0), new VehiclePlacement(Moon,
                new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.MoonMu / r), 0)), QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            ProgramRefusal refusal = moon.Computer.Availability(high.Id, FlightProgramId.Descent);
            Assert.That(refusal.Kind, Is.EqualTo(ProgramRefusalKind.PeriapsisTooHigh));
            Assert.That(refusal.Value1, Is.EqualTo(100e3).Within(1.0));
            Assert.That(refusal.Value2, Is.EqualTo(moon.DescentSettings.EngagePeriapsisAltitude));

            // No legs: the bare pod, low over the Moon.
            VehicleState pod = moon.Factory.Create(TestParts.SingleStage(), new VehiclePlacement(Moon,
                new StateVector(new Vector3d(TestBodies.MoonRadius + 5e3, 0, 0), Vector3d.Zero), QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            Assert.That(moon.Computer.Availability(pod.Id, FlightProgramId.Descent).Kind, Is.EqualTo(ProgramRefusalKind.NoLegs));

            // EXEC without a plan.
            Assert.That(moon.Computer.Availability(high.Id, FlightProgramId.Execute).Kind, Is.EqualTo(ProgramRefusalKind.NoManoeuvre));
        }
    }
}

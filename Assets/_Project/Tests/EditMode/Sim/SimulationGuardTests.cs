using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// Conservation, parity and determinism guards over the whole Core loop (rules §11.3, §11.5, §12): the integrator, the
    /// rails ↔ physics handoff, warp parity, conservation on rails, SOI crossings, the surface hold and the warp limit.
    /// </summary>
    public sealed class SimulationGuardTests
    {
        const double EarthMu = 3.986004418e14;
        const double EarthRadius = 6.371e6;

        [Test]
        public void Circular_orbit_under_RK4_at_the_fixed_step_conserves_energy_and_radius_over_one_orbit()
        {
            var sim = TestSimulation.PointMass(EarthMu);
            double r = 6.771e6; // 400 km
            double speed = System.Math.Sqrt(EarthMu / r);
            double period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / EarthMu);
            VehicleState vehicle = sim.Spawn(TestParts.PodOnly(), new Vector3d(r, 0, 0), new Vector3d(0, speed, 0), QuaternionD.Identity, Situation.Flying);
            sim.KeepOffRails(vehicle); // the integrator is under test, not the analytic coast
            double energy0 = 0.5 * speed * speed - EarthMu / r;

            double worstRadius = 0;
            double worstEnergy = 0;
            int steps = (int)System.Math.Round(period / sim.Settings.FixedStep);
            for (int i = 0; i < steps; i++)
            {
                sim.Steps(1);
                double radius = vehicle.Position.Magnitude;
                double energy = 0.5 * vehicle.Velocity.SqrMagnitude - EarthMu / radius;
                worstRadius = System.Math.Max(worstRadius, System.Math.Abs(radius - r));
                worstEnergy = System.Math.Max(worstEnergy, System.Math.Abs((energy - energy0) / energy0));
            }

            TestContext.WriteLine($"one orbit ({steps} steps): radius error {worstRadius} m, relative energy error {worstEnergy}");
            // RK4's local error at h = 0.02 s against a 5,500 s orbit is ~(h/T)^5: the bounds leave room for rounding only.
            Assert.That(worstRadius, Is.LessThan(1e-5), "radius within 0.01 mm");
            Assert.That(worstEnergy, Is.LessThan(1e-12), "specific energy");
            Assert.That(Vector3d.Distance(vehicle.Position, new Vector3d(r, 0, 0)), Is.LessThan(speed * sim.Settings.FixedStep),
                "back at the start after one period (within one step's travel)");
        }

        [Test]
        public void Torque_free_tumbling_conserves_angular_momentum_and_kinetic_energy()
        {
            // An asymmetric body (three distinct, off-axis principal moments) spun near its intermediate axis.
            var blueprint = new VehicleBlueprint("Tumbler", new[]
            {
                TestParts.Root(0, "cyl-a"),
                new PartPlacement(1, "cyl-b", 0, "top", "bottom", new Vector3d(0, 0, -3), QuaternionD.AxisAngle(Vector3d.UnitX, System.Math.PI / 2)),
                new PartPlacement(2, "cyl-a", 0, "top", "bottom", new Vector3d(2.5, 0.5, -1), QuaternionD.AxisAngle(Vector3d.UnitY, 0.4)),
            }, new BlueprintStage[0]);
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.Factory.Create(blueprint, new VehiclePlacement(
                TestSimulation.Body, new StateVector(Vector3d.Zero, Vector3d.Zero), QuaternionD.Identity,
                new Vector3d(0.05, 1.5, 0.08), Situation.Flying));

            Matrix3d inertia = sim.Mass.Get(vehicle).Inertia;
            Vector3d l0 = vehicle.Attitude.Rotate(inertia * vehicle.AngularVelocity);
            double e0 = 0.5 * Vector3d.Dot(vehicle.AngularVelocity, inertia * vehicle.AngularVelocity);

            double worstL = 0;
            double worstE = 0;
            for (int i = 0; i < 3000; i++) // 60 s, several tumbles
            {
                sim.Steps(1);
                Vector3d l = vehicle.Attitude.Rotate(inertia * vehicle.AngularVelocity);
                double e = 0.5 * Vector3d.Dot(vehicle.AngularVelocity, inertia * vehicle.AngularVelocity);
                worstL = System.Math.Max(worstL, (l - l0).Magnitude / l0.Magnitude);
                worstE = System.Math.Max(worstE, System.Math.Abs(e - e0) / e0);
            }

            TestContext.WriteLine($"60 s tumble: relative |ΔL| {worstL}, relative ΔE {worstE}");
            Assert.That(worstL, Is.LessThan(1e-8), "inertial angular momentum (1.6e-5 without the Magnus term)");
            Assert.That(worstE, Is.LessThan(1e-9), "rotational kinetic energy");
        }

        /// <summary>
        /// A full two-stage flight from the pad under Earth gravity: stability assist, staging, a prograde hold. Inputs
        /// change only at even step counts so frame patterns that take steps in pairs see the same inputs.
        /// </summary>
        static TestSimulation Fly(double[] framePattern, int steps)
        {
            var sim = TestSimulation.PointMass(EarthMu);
            VehicleState vehicle = sim.Spawn(TestParts.TwoStage(), new Vector3d(0, 0, EarthRadius), new Vector3d(0, 465, 0),
                QuaternionD.AxisAngle(Vector3d.UnitY, 0.05), Situation.Prelaunch);

            int frame = 0;
            while (sim.Universe.StepCount < steps)
            {
                long n = sim.Universe.StepCount;
                int stages = n >= 300 ? 2 : n >= 10 ? 1 : 0;
                AttitudeMode mode = n >= 400 ? AttitudeMode.Prograde : AttitudeMode.StabilityAssist;
                sim.ProgramInput(vehicle, n >= 500 ? 0.6 : 1.0, mode, Vector3d.Zero, stages);
                sim.Coordinator.Advance(framePattern[frame++ % framePattern.Length]);
            }

            return sim;
        }

        [Test]
        public void Two_runs_with_the_same_inputs_are_bit_identical()
        {
            TestSimulation a = Fly(new[] { 0.02 }, 600);
            TestSimulation b = Fly(new[] { 0.02 }, 600);

            Assert.That(a.Universe.Vehicles.Count, Is.EqualTo(2), "the scenario staged");
            Assert.That(StateHash.Of(b.Universe), Is.EqualTo(StateHash.Of(a.Universe)));
        }

        [Test]
        public void Frame_timing_does_not_change_the_state_reached_after_the_same_steps()
        {
            TestSimulation steady = Fly(new[] { 0.02 }, 600);
            TestSimulation uneven = Fly(new[] { 0.013, 0.027, 0.004, 0.036 }, 600);

            Assert.That(uneven.Universe.StepCount, Is.EqualTo(steady.Universe.StepCount));
            Assert.That(StateHash.Of(uneven.Universe), Is.EqualTo(StateHash.Of(steady.Universe)));
        }

        // ───────────── Rails, handoff, warp, SOI and surface guards (T5) ─────────────

        const double Frame = 1.0 / 60.0;

        /// <summary>A pod on a circular orbit about the Earth at <paramref name="altitude"/>, inclined 30° to the ecliptic axes.</summary>
        static VehicleState CircularPod(TestSimulation sim, double altitude)
        {
            double r = TestBodies.EarthRadius + altitude;
            double speed = System.Math.Sqrt(EarthMu / r);
            var velocity = new Vector3d(0, speed * System.Math.Cos(0.5236), speed * System.Math.Sin(0.5236));
            return sim.Spawn(TestParts.PodOnly(), new Vector3d(r, 0, 0), velocity, QuaternionD.Identity, Situation.Flying);
        }

        static double RelativeError(Vector3d actual, Vector3d expected) => Vector3d.Distance(actual, expected) / expected.Magnitude;

        /// <summary>Advances at <paramref name="rate"/> in 1/60 s frames until exactly <paramref name="until"/> (the last frame is shortened).</summary>
        static void WarpUntil(TestSimulation sim, double rate, double until)
        {
            sim.Clock.RequestWarpRate(rate);
            for (int i = 0; i < 10_000_000 && sim.Universe.Time < until; i++)
            {
                sim.Coordinator.Advance(System.Math.Min(Frame, (until - sim.Universe.Time) / rate));
            }
        }

        [Test]
        public void Handoff_parity_the_regime_change_never_touches_the_state_and_the_path_matches_Kepler_through_both_handoffs()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState pod = CircularPod(sim, 400000);
            StateVector start = pod.State;
            double t0 = sim.Universe.Time;

            sim.Steps(50);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting), "no thrust, above the atmosphere: on rails");

            // The handoff itself, both ways, at one instant: label only.
            StateVector before = pod.State;
            QuaternionD attitude = pod.Attitude;
            sim.KeepOffRails(pod);
            sim.Handoff.Update(sim.Universe, sim.Universe.Time);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Flying));
            Assert.That(pod.State, Is.EqualTo(before), "on → off: state unchanged");
            Assert.That(pod.Attitude, Is.EqualTo(attitude));
            sim.Inputs.Write(pod.Id, default);
            sim.Handoff.Update(sim.Universe, sim.Universe.Time);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting));
            Assert.That(pod.State, Is.EqualTo(before), "off → on: state unchanged");

            // Then through the loop: 50 steps on rails, 50 integrated, 50 on rails.
            sim.KeepOffRails(pod);
            sim.Steps(50);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Flying));
            sim.Inputs.Write(pod.Id, default);
            sim.Steps(50);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting));

            StateVector kepler = sim.OrbitMath.Propagate(start, EarthMu, sim.Universe.Time - t0);
            Assert.That(RelativeError(pod.Position, kepler.Position), Is.LessThan(1e-9), "position");
            Assert.That(RelativeError(pod.Velocity, kepler.Velocity), Is.LessThan(1e-9), "velocity");
            Assert.That(sim.Events.Situations.FindAll(e => e.Vehicle == pod.Id).Count, Is.EqualTo(5), "Flying→Coasting, then two round trips");
        }

        [Test]
        public void Warp_parity_one_orbit_in_fixed_steps_at_1x_matches_rails_jumps_at_100000x_which_match_Kepler()
        {
            double r = TestBodies.EarthRadius + 400000;
            double period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / EarthMu);
            int steps = (int)System.Math.Round(period / 0.02);

            TestSimulation integrated = TestSimulation.Earth();
            VehicleState a = CircularPod(integrated, 400000);
            StateVector start = a.State;
            integrated.KeepOffRails(a); // RK4 at the fixed step
            integrated.Steps(steps);
            double elapsed = integrated.Universe.Time;

            TestSimulation railed = TestSimulation.Earth();
            VehicleState b = CircularPod(railed, 400000);
            WarpUntil(railed, 100000, elapsed);
            Assert.That(railed.Clock.WarpRate, Is.EqualTo(100000));
            Assert.That(railed.Universe.StepCount, Is.LessThan(20), "a handful of analytic jumps");
            Assert.That(b.Situation, Is.EqualTo(Situation.Coasting));

            StateVector kepler = railed.OrbitMath.Propagate(start, EarthMu, railed.Universe.Time);
            double railError = RelativeError(b.Position, kepler.Position);
            double parity = Vector3d.Distance(a.Position, b.Position);
            TestContext.WriteLine($"one orbit ({steps} steps): rails vs Kepler {railError:E2} relative; RK4 vs rails {parity * 1000:F3} mm; Δt {railed.Universe.Time - elapsed:E2} s");
            Assert.That(railed.Universe.Time, Is.EqualTo(elapsed).Within(1e-6));
            Assert.That(railError, Is.LessThan(1e-9), "on rails = Kepler");
            Assert.That(RelativeError(b.Velocity, kepler.Velocity), Is.LessThan(1e-9));
            Assert.That(parity, Is.LessThan(1e-2), "RK4 at 0.02 s over one orbit agrees with the analytic jumps to 1 cm");
        }

        [Test]
        public void On_rails_energy_and_angular_momentum_are_conserved_over_1000_orbits_at_100000x()
        {
            TestSimulation sim = TestSimulation.Earth();
            double rp = TestBodies.EarthRadius + 300000, ra = TestBodies.EarthRadius + 2000000;
            double a = 0.5 * (rp + ra);
            double vp = System.Math.Sqrt(EarthMu * (2 / rp - 1 / a));
            VehicleState pod = sim.Spawn(TestParts.PodOnly(), new Vector3d(rp, 0, 0), new Vector3d(0, vp * 0.8, vp * 0.6), QuaternionD.Identity, Situation.Flying);
            double period = 2 * System.Math.PI * System.Math.Sqrt(a * a * a / EarthMu);

            double e0 = 0.5 * pod.Velocity.SqrMagnitude - EarthMu / pod.Position.Magnitude;
            Vector3d h0 = Vector3d.Cross(pod.Position, pod.Velocity);
            double worstE = 0, worstH = 0;
            sim.Clock.RequestWarpRate(100000);
            int frames = 0;
            while (sim.Universe.Time < 1000 * period)
            {
                sim.Coordinator.Advance(Frame);
                frames++;
                double e = 0.5 * pod.Velocity.SqrMagnitude - EarthMu / pod.Position.Magnitude;
                worstE = System.Math.Max(worstE, System.Math.Abs((e - e0) / e0));
                worstH = System.Math.Max(worstH, (Vector3d.Cross(pod.Position, pod.Velocity) - h0).Magnitude / h0.Magnitude);
            }

            TestContext.WriteLine($"1000 orbits in {frames} frames: relative |ΔE| {worstE:E2}, |Δh| {worstH:E2}");
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting));
            Assert.That(worstE, Is.LessThan(1e-10));
            Assert.That(worstH, Is.LessThan(1e-10));
        }

        [Test]
        public void Determinism_the_scripted_ascent_twice_gives_bit_identical_final_states()
        {
            var first = new AscentMission();
            var second = new AscentMission();
            Assert.That(first.Fly(1500), Is.True);
            Assert.That(second.Fly(1500), Is.True);

            Assert.That(second.Sim.Universe.StepCount, Is.EqualTo(first.Sim.Universe.StepCount));
            Assert.That(second.Sim.Universe.Vehicles.Count, Is.GreaterThanOrEqualTo(2), "staged (the spent stage may break up re-entering)");
            Assert.That(StateHash.Of(second.Sim.Universe), Is.EqualTo(StateHash.Of(first.Sim.Universe)));
        }

        /// <summary>
        /// A Hohmann-like transfer from a 300 km periapsis to the Moon's position at <paramref name="arrival"/>, in the Moon's
        /// orbit plane; returns the start state and sets <paramref name="departure"/>.
        /// </summary>
        static StateVector Translunar(TestSimulation sim, double arrival, out double departure)
        {
            StateVector moon = new KeplerEphemeris(sim.Catalog, sim.OrbitMath).StateRelativeToParent(TestBodies.Moon, arrival);
            double rp = TestBodies.EarthRadius + 300000, ra = moon.Position.Magnitude;
            double a = 0.5 * (rp + ra);
            departure = arrival - System.Math.PI * System.Math.Sqrt(a * a * a / EarthMu);
            Vector3d periapsis = -moon.Position.Normalized;
            Vector3d along = Vector3d.Cross(Vector3d.Cross(moon.Position, moon.Velocity).Normalized, periapsis);
            return new StateVector(periapsis * rp, along * System.Math.Sqrt(EarthMu * (2 / rp - 1 / a)));
        }

        static (TestSimulation sim, VehicleState pod) Translunar(double arrival)
        {
            TestSimulation sim = TestSimulation.Earth();
            StateVector start = Translunar(sim, arrival, out double departure);
            sim.Universe.Restore(departure, 0, 0);
            VehicleState pod = sim.Spawn(TestParts.PodOnly(), start.Position, start.Velocity, QuaternionD.Identity, Situation.Flying);
            return (sim, pod);
        }

        static (TestSimulation sim, VehicleState pod) CoastIntoTheMoonsSphere(double rate)
        {
            (TestSimulation sim, VehicleState pod) = Translunar(5 * TestBodies.Day);
            sim.Clock.RequestWarpRate(rate);
            for (int i = 0; i < 1_000_000 && sim.Events.ReferenceChanges.Count == 0; i++)
            {
                sim.Coordinator.Advance(Frame);
            }

            return (sim, pod);
        }

        [Test]
        public void SOI_a_translunar_coast_enters_the_Moons_sphere_at_the_same_time_and_state_at_any_warp_and_off_rails()
        {
            (TestSimulation fast, VehicleState fastPod) = CoastIntoTheMoonsSphere(100000);
            (TestSimulation slow, VehicleState slowPod) = CoastIntoTheMoonsSphere(1000);

            foreach (TestSimulation sim in new[] { fast, slow })
            {
                Assert.That(sim.Events.ReferenceChanges.Count, Is.EqualTo(1), "published once");
                Assert.That(sim.Events.ReferenceChanges[0].From, Is.EqualTo(TestBodies.Earth));
                Assert.That(sim.Events.ReferenceChanges[0].To, Is.EqualTo(TestBodies.Moon));
                Assert.That(sim.Clock.RequestedWarpRate, Is.EqualTo(1), "the active vehicle's boundary drops warp to ×1");
            }

            Assert.That(fastPod.ReferenceBody, Is.EqualTo(TestBodies.Moon));
            double crossing = fast.Events.ReferenceChanges[0].Time;
            Assert.That(slow.Events.ReferenceChanges[0].Time, Is.EqualTo(crossing).Within(1e-5), "same instant at ×1 000");

            // Off rails: arrive analytically about two minutes early (off the step grid, so the crossing falls inside a step),
            // then integrate at the fixed step through it.
            const double lead = 120.0137;
            (TestSimulation stepped, VehicleState steppedPod) = Translunar(5 * TestBodies.Day);
            stepped.Clock.RequestWarpRate(10);
            stepped.Coordinator.Advance((crossing - lead - stepped.Universe.Time) / 10);
            Assert.That(stepped.Universe.Time, Is.EqualTo(crossing - lead).Within(1e-6));
            stepped.Clock.RequestWarpRate(1);
            stepped.KeepOffRails(steppedPod);
            stepped.StepUntil(() => stepped.Events.ReferenceChanges.Count > 0, 10000);
            Assert.That(steppedPod.Situation, Is.EqualTo(Situation.Flying));
            Assert.That(stepped.Events.ReferenceChanges.Count, Is.EqualTo(1));
            double steppedCrossing = stepped.Events.ReferenceChanges[0].Time;
            Assert.That(steppedCrossing - crossing, Is.InRange(0.0, 0.02 + 1e-9), "found at the end of the step that crossed");

            // Compare states in the Moon's frame at a common instant (the analytic ones coasted on to it).
            double t = stepped.Universe.Time;
            StateVector fastThere = fast.Gravity.Coast(TestBodies.Moon, fastPod.State, fast.Universe.Time, t - fast.Universe.Time);
            StateVector slowThere = slow.Gravity.Coast(TestBodies.Moon, slowPod.State, slow.Universe.Time, t - slow.Universe.Time);
            double warpParity = Vector3d.Distance(fastThere.Position, slowThere.Position);
            double stepParity = Vector3d.Distance(fastThere.Position, steppedPod.Position);
            double velocityParity = Vector3d.Distance(fastThere.Velocity, steppedPod.Velocity);
            TestContext.WriteLine($"SOI entry at t = {crossing:F3} s: ×100 000 vs ×1 000 {warpParity * 1000:F3} mm; vs off-rails stepping " +
                                  $"{stepParity * 1000:F3} mm, {velocityParity * 1000:F3} mm/s (crossing found {steppedCrossing - crossing:F4} s later)");
            Assert.That(warpParity, Is.LessThan(1e-3), "×100 000 vs ×1 000: 1 mm");
            Assert.That(stepParity, Is.LessThan(1e-2), "rails vs off-rails stepping: 1 cm");
            Assert.That(velocityParity, Is.LessThan(1e-3), "1 mm/s");
            Assert.That(steppedPod.ReferenceBody, Is.EqualTo(TestBodies.Moon));
        }

        [Test]
        public void Surface_hold_after_one_sidereal_day_at_100000x_the_pad_vehicle_is_back_at_the_same_inertial_point_and_place()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState vehicle = sim.SpawnOnPad(TestVehicles.TwoStageLauncher(), TestVehicles.Cape);
            Vector3d start = sim.Reader(vehicle).ReferencePosition;
            QuaternionD startAttitude = vehicle.Attitude;
            GeodeticCoordinate place = sim.Frames.ToGeodetic(TestBodies.Earth, start, 0);

            WarpUntil(sim, 100000, TestBodies.EarthSiderealDay);
            Assert.That(sim.Clock.WarpRate, Is.EqualTo(100000), "a held vehicle with nothing firing is on rails");
            Assert.That(sim.Universe.Time, Is.EqualTo(TestBodies.EarthSiderealDay).Within(1e-6));

            GeodeticCoordinate now = sim.Frames.ToGeodetic(TestBodies.Earth, sim.Reader(vehicle).ReferencePosition, sim.Universe.Time);
            double drift = Vector3d.Distance(sim.Reader(vehicle).ReferencePosition, start);
            TestContext.WriteLine($"after one sidereal day: {drift:E2} m from the start ({drift / start.Magnitude:E2} relative)");
            Assert.That(drift / start.Magnitude, Is.LessThan(1e-6));
            Assert.That(now.Latitude, Is.EqualTo(place.Latitude).Within(1e-12));
            Assert.That(now.Longitude, Is.EqualTo(place.Longitude).Within(1e-12));
            Assert.That(now.Altitude, Is.EqualTo(place.Altitude).Within(1e-6));
            Assert.That(QuaternionAngle(vehicle.Attitude, startAttitude), Is.LessThan(1e-9), "attitude turned with the Earth and back");
            Assert.That(Vector3d.Distance(vehicle.Velocity, sim.Frames.RotationVelocityAt(TestBodies.Earth, vehicle.Position)), Is.LessThan(1e-9), "v = ω × r");
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Prelaunch));
        }

        static double QuaternionAngle(QuaternionD a, QuaternionD b) =>
            2 * System.Math.Acos(System.Math.Min(1, System.Math.Abs(a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W)));

        [Test]
        public void Warp_limit_thrusting_or_inside_the_atmosphere_caps_at_physics_warp_with_the_reason()
        {
            TestSimulation thrusting = TestSimulation.Earth();
            VehicleState burner = thrusting.Spawn(TestParts.SingleStage(), new Vector3d(TestBodies.EarthRadius + 400000, 0, 0),
                new Vector3d(0, 7670, 0), QuaternionD.Identity, Situation.Flying);
            thrusting.Input(burner, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            thrusting.Steps(1);
            thrusting.Clock.RequestWarpRate(100000);
            WarpLimit limit = thrusting.WarpLimits.Current();
            Assert.That(limit.MaxRate, Is.EqualTo(4));
            Assert.That(limit.Reason, Is.EqualTo(WarpLimitReason.EngineFiring));
            Assert.That(limit.Vehicle, Is.EqualTo(burner.Id));
            thrusting.Coordinator.Advance(Frame);
            Assert.That(thrusting.Clock.WarpRate, Is.EqualTo(4), "the coordinator enforces the same limit");
            Assert.That(thrusting.Events.Warps[thrusting.Events.Warps.Count - 1].To, Is.EqualTo(4), "WarpRateChanged carries the effective rate");

            TestSimulation low = TestSimulation.Earth();
            VehicleState glider = CircularPod(low, 100000);
            limit = low.WarpLimits.Current();
            Assert.That(limit.MaxRate, Is.EqualTo(4));
            Assert.That(limit.Reason, Is.EqualTo(WarpLimitReason.InAtmosphere));
            Assert.That(limit.Body, Is.EqualTo(TestBodies.Earth));
            Assert.That(limit.Vehicle, Is.EqualTo(glider.Id));

            TestSimulation high = TestSimulation.Earth();
            CircularPod(high, 400000);
            Assert.That(high.WarpLimits.Current().MaxRate, Is.EqualTo(high.Settings.MaxWarpRate));
            Assert.That(high.WarpLimits.Current().Reason, Is.EqualTo(WarpLimitReason.None));
        }

        [Test]
        public void Warp_limit_a_program_holding_attitude_in_the_air_gives_the_air_as_the_reason_and_turning_above_it()
        {
            // UX gate S4: ENTRY flies its attitude through the atmosphere; the warp line read `turning to the held attitude` to splashdown.
            // In the air the reason is the air (the same physics-warp rate); above it a program's turn stays `turning`.
            TestSimulation low = TestSimulation.Earth();
            VehicleState glider = CircularPod(low, 100000);
            low.Inputs.TryRead(glider.Id, out Spatium.Core.Flight.ControlInput input);
            low.Inputs.Write(glider.Id, input.HoldingActively());
            WarpLimit limit = low.WarpLimits.Current();
            Assert.That(limit.MaxRate, Is.EqualTo(4));
            Assert.That(limit.Reason, Is.EqualTo(WarpLimitReason.InAtmosphere));

            TestSimulation high = TestSimulation.Earth();
            VehicleState coaster = CircularPod(high, 400000);
            high.Inputs.TryRead(coaster.Id, out input);
            high.Inputs.Write(coaster.Id, input.HoldingActively());
            Assert.That(high.WarpLimits.Current().Reason, Is.EqualTo(WarpLimitReason.Turning));
        }

        [Test]
        public void Warp_limit_a_coasting_vehicle_falling_into_the_atmosphere_drops_to_1x_at_the_boundary_not_after_it()
        {
            TestSimulation sim = TestSimulation.Earth();
            double rp = TestBodies.EarthRadius + 100000, ra = TestBodies.EarthRadius + 400000;
            double a = 0.5 * (rp + ra);
            double va = System.Math.Sqrt(EarthMu * (2 / ra - 1 / a));
            VehicleState pod = sim.Spawn(TestParts.PodOnly(), new Vector3d(ra, 0, 0), new Vector3d(0, va, 0), QuaternionD.Identity, Situation.Flying);
            double top = TestBodies.EarthRadius + 140000;
            Assert.That(sim.OrbitMath.TryGetTimeToRadius(pod.State, EarthMu, top, RadialDirection.Inward, out double toTop), Is.True);

            sim.Clock.RequestWarpRate(100000);
            int frames = 0;
            while (sim.Clock.RequestedWarpRate > 1 && frames++ < 1000)
            {
                sim.Coordinator.Advance(Frame);
            }

            WarpRateChanged drop = sim.Events.Warps[sim.Events.Warps.Count - 1];
            TestContext.WriteLine($"dropped after {frames} frames at t = {sim.Universe.Time:F6} s (analytic {toTop:F6} s), altitude {(pod.Position.Magnitude - TestBodies.EarthRadius):F4} m");
            Assert.That(drop.From, Is.EqualTo(100000));
            Assert.That(drop.To, Is.EqualTo(1));
            Assert.That(drop.Time, Is.EqualTo(toTop).Within(1e-6), "at the boundary");
            Assert.That(sim.Universe.Time, Is.EqualTo(toTop).Within(1e-6), "the frame stopped there");
            Assert.That(pod.Position.Magnitude - top, Is.EqualTo(0).Within(1e-3), "at the top of the atmosphere, not inside it");
            Assert.That(pod.Situation, Is.EqualTo(Situation.Flying), "taken off rails at the boundary");
            Assert.That(sim.WarpLimits.Current().Reason, Is.EqualTo(WarpLimitReason.InAtmosphere));
        }
    }
}

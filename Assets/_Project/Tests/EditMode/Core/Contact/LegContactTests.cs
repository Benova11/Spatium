using Spatium.Core.Terrain;
using System;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Random;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>
    /// Contact v1 on legs (M4 brief §D, §G, §H) against closed forms: the damped-oscillator leg drop, bottoming, dissipation,
    /// the friction angle, the static tip angle, the Landed hold under warp, lift-off and the 50 Hz stability bound.
    /// </summary>
    public sealed class LegContactTests
    {
        static readonly BodyId Moon = TestBodies.Moon;
        static readonly GeodeticCoordinate Site = new GeodeticCoordinate(0.0, 0.4, 0.0);
        const double Degrees = System.Math.PI / 180.0;

        static double SurfaceGravity => TestBodies.MoonMu / (TestBodies.MoonRadius * TestBodies.MoonRadius);

        static TestSimulation Flat(double ballast = 0, ContactSettings contact = null) =>
            TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(ballast), contact);

        static TestSimulation Slope(double slope, PartCatalog parts, ContactSettings contact = null) =>
            TestSimulation.OverTerrain(new PlaneTerrain(Moon, TestBodies.MoonRadius, Site, slope), parts, contact);

        /// <summary>Contact that never settles into the hold (the free contact dynamics under test), with friction μ.</summary>
        static ContactSettings Unheld(double friction)
        {
            ContactLaws d = ContactLaws.Default;
            return new ContactSettings(new SurfaceContactTable(new[] { new SurfaceContactLimits(SurfaceKind.Land, 4, 12), new SurfaceContactLimits(SurfaceKind.Water, 11, 15), new SurfaceContactLimits(SurfaceKind.Pad, 4, 12) }), new ContactLaws(d.HullStiffness, d.HullDampingRatio, d.BumpStopStiffness, d.BumpStopDampingRatio, friction,
                d.MaxContactFrequency, d.StickFrequency, d.StickDampingRatio), new SettlingRule(0.05, 0.005, 1e9, 2.0, 0.05), TouchdownLimits.Default, 100.0);
        }

        /// <summary>
        /// Upright over the site, pads 10 µm into the ground (the sphere curves 3.5 µm under a pad 3.5 m out), sinking at
        /// <paramref name="sink"/>: contact starts at a step boundary, as in the 1-DOF reference.
        /// </summary>
        static VehicleState Drop(TestSimulation sim, VehicleBlueprint blueprint, double sink)
        {
            Vector3d up = sim.Frames.SurfacePosition(Moon, Site, sim.Universe.Time).Normalized;
            return TestLander.Place(sim, blueprint, Moon, Site, QuaternionD.Identity, -1e-5, up * -sink);
        }

        /// <summary>
        /// The 1-DOF reference (brief §D): m s̈ = m g − n(k s + c ṡ), s(0) = 0, ṡ(0) = v₀. With ω = √(nk/m), ζ = nc/(2√(nkm)),
        /// ω_d = ω√(1 − ζ²), s_eq = mg/(nk) and x = s − s_eq = e^(−ζωt)(A cos ω_d t + B sin ω_d t), A = −s_eq,
        /// B = (v₀ + ζωA)/ω_d; the peak is the first zero of ẋ: tan ω_d t = (Bω_d − ζωA)/(Aω_d + ζωB).
        /// </summary>
        static double PeakStroke(double mass, int legs, double v0, out double settled)
        {
            double k = legs * TestLander.LegStiffness, c = legs * TestLander.LegDamping;
            double omega = System.Math.Sqrt(k / mass), zeta = c / (2 * System.Math.Sqrt(k * mass));
            double omegaD = omega * System.Math.Sqrt(1 - zeta * zeta);
            settled = mass * SurfaceGravity / k;
            double a = -settled, b = (v0 + zeta * omega * a) / omegaD;
            double t = System.Math.Atan2(b * omegaD - zeta * omega * a, a * omegaD + zeta * omega * b) / omegaD;
            if (t <= 0) t += System.Math.PI / omegaD;
            return settled + System.Math.Exp(-zeta * omega * t) * (a * System.Math.Cos(omegaD * t) + b * System.Math.Sin(omegaD * t));
        }

        static double Tilt(TestSimulation sim, VehicleState vehicle) => Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), vehicle.Position);

        [Test]
        public void A_3_m_s_drop_on_four_legs_matches_the_damped_oscillator_and_settles_at_mg_over_4k()
        {
            TestSimulation sim = Flat();
            VehicleState lander = Drop(sim, TestLander.Blueprint(0), 3.0);
            double mass = sim.Mass.Get(lander).Mass;
            double reference = PeakStroke(mass, 4, 3.0, out double settled);

            double peakStroke = 0, peakForce = 0;
            int steps = sim.StepUntil(() =>
            {
                GroundContact contact = lander.GroundContact;
                for (int i = 0; i < contact.Count; i++)
                {
                    peakStroke = System.Math.Max(peakStroke, contact[i].Compression);
                    peakForce = System.Math.Max(peakForce, contact[i].NormalLoad);
                }

                return lander.Situation == Situation.Landed;
            }, 500);

            double settledStroke = lander.GroundContact[0].Compression;
            TestContext.WriteLine($"mass {mass:F0} kg: peak stroke {peakStroke:F4} m (closed form {reference:F4}), peak leg force {peakForce / 1e3:F2} kN, " +
                $"settled {settledStroke:F4} m (mg/4k {settled:F4}), landed after {steps * 0.02:F2} s");
            Assert.That(reference, Is.EqualTo(0.416).Within(0.001), "the brief's 1-DOF value");
            Assert.That(peakStroke, Is.EqualTo(reference).Within(3).Percent);
            Assert.That(peakForce, Is.EqualTo(TestLander.LegDamping * 3.0).Within(1).Percent, "c·v at contact");
            Assert.That(settledStroke, Is.EqualTo(settled).Within(1e-3));
            Assert.That(lander.GroundContact.Count, Is.EqualTo(4));
            Assert.That(steps * 0.02, Is.LessThan(6.0));

            TouchdownReport report = lander.Touchdown.LastReport;
            Assert.That(sim.Events.Touchdowns.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Assessed.Count, Is.EqualTo(1));
            Assert.That(report.SinkRate, Is.EqualTo(3.0).Within(0.01));
            Assert.That(report.Exceeded & ~TouchdownLimit.SinkRate, Is.EqualTo(TouchdownLimit.None), "at most the sink limit, which 3.0 m/s sits on");
            Assert.That(report.Outcome, Is.Not.EqualTo(TouchdownOutcome.Tipped));
            Assert.That(report.Legs.Count, Is.EqualTo(4));
            Assert.That(report.Legs[0].PeakCompression, Is.EqualTo(peakStroke).Within(1e-12));
            Assert.That(report.Legs[0].Bottomed, Is.False);
        }

        /// <summary>
        /// "Two legs first" (brief §D: the 2-leg case takes the whole sink, 0.646 m stroke at 2.5 m/s): at 2.8 m/s on level ground the
        /// lander is within the 3.0 m/s limit when its four pads meet the ground together, and over the 2.5 m/s limit when a 5° lean
        /// brings two pads down 0.15 s before the others (fewer than three within the 0.1 s window).
        /// </summary>
        [Test]
        public void Coming_down_on_two_legs_first_is_judged_against_the_sloped_sink_limit()
        {
            TestSimulation level = Flat();
            VehicleState upright = Drop(level, TestLander.Blueprint(0), 2.8);
            level.StepUntil(() => upright.Situation == Situation.Landed, 500);
            TouchdownReport together = upright.Touchdown.LastReport;
            Assert.That(together.FirstPads, Is.EqualTo(4));
            Assert.That(together.TwoLegsFirst, Is.False);
            Assert.That(together.Exceeded.HasFlag(TouchdownLimit.SinkRate), Is.False, "2.8 m/s on four legs: within 3.0");

            TestSimulation sim = Flat();
            Vector3d up = sim.Frames.SurfacePosition(Moon, Site, sim.Universe.Time).Normalized;
            VehicleState leaning = TestLander.Place(sim, TestLander.Blueprint(0), Moon, Site, QuaternionD.AxisAngle(Vector3d.UnitX, 5 * Degrees), 0.22, up * -2.8);
            sim.StepUntil(() => leaning.Situation == Situation.Landed, 500);
            TouchdownReport report = leaning.Touchdown.LastReport;
            TestContext.WriteLine($"leaning 5°: sink {report.SinkRate:F2} m/s, pads first {report.FirstPads}, exceeded {report.Exceeded}, outcome {report.Outcome}");
            Assert.That(report.FirstPads, Is.EqualTo(2));
            Assert.That(report.TwoLegsFirst, Is.True);
            Assert.That(report.SinkRate, Is.GreaterThan(TouchdownLimits.Default.MaxSinkRateSloped).And.LessThan(TouchdownLimits.Default.MaxSinkRate));
            Assert.That(report.Exceeded.HasFlag(TouchdownLimit.SinkRate), Is.True, "over the 2.5 m/s two-legs-first limit");
        }

        [Test]
        public void A_leg_loaded_past_its_rating_makes_a_hard_landing_and_does_not_break()
        {
            // 4.5 m/s on four legs: c·v = 168.75 kN at contact, over the 150 kN rating.
            TestSimulation sim = Flat();
            VehicleState lander = Drop(sim, TestLander.Blueprint(0), 4.5);
            sim.StepUntil(() => lander.Situation == Situation.Landed, 500);
            TouchdownReport report = lander.Touchdown.LastReport;
            Assert.That(report.Legs[0].PeakLoad, Is.GreaterThan(TestLander.LegMaxLoad));
            Assert.That(report.Legs[0].Overloaded, Is.True);
            Assert.That(report.Exceeded.HasFlag(TouchdownLimit.LegOverloaded), Is.True);
            Assert.That(report.Outcome, Is.EqualTo(TouchdownOutcome.HardLanding));
            Assert.That(lander.Parts.Count, Is.EqualTo(6), "legs stay on (breaking is a later task)");
        }

        [Test]
        public void On_two_legs_2_5_m_s_stays_in_the_stroke_and_3_m_s_bottoms_out()
        {
            TestSimulation sim = Flat();
            VehicleState soft = Drop(sim, TestLander.TwoLegged(), 2.5);
            double mass = sim.Mass.Get(soft).Mass;
            double reference = PeakStroke(mass, 2, 2.5, out _);
            double peak = 0;
            for (int i = 0; i < 40; i++)
            {
                sim.Steps(1);
                for (int p = 0; p < soft.GroundContact.Count; p++)
                {
                    peak = System.Math.Max(peak, soft.GroundContact[p].Compression);
                }
            }

            TestContext.WriteLine($"2 legs, 2.5 m/s: peak {peak:F4} m (closed form {reference:F4}; brief 0.646)");
            Assert.That(peak, Is.EqualTo(reference).Within(3).Percent);

            TestSimulation hard = Flat();
            VehicleState bottomed = Drop(hard, TestLander.TwoLegged(), 3.0);
            Assert.That(PeakStroke(hard.Mass.Get(bottomed).Mass, 2, 3.0, out _), Is.GreaterThan(TestLander.LegStroke), "the closed form passes the stroke (brief: 0.748 m)");
            bool bottomedOut = false;
            for (int i = 0; i < 40; i++)
            {
                hard.Steps(1);
                for (int p = 0; p < bottomed.GroundContact.Count; p++)
                {
                    bottomedOut |= bottomed.GroundContact[p].Bottomed;
                }
            }

            Assert.That(bottomedOut, Is.True);
            Assert.That(bottomed.Situation, Is.Not.EqualTo(Situation.Destroyed), "the bump stop holds it");
        }

        /// <summary>
        /// Mechanical energy in the Moon's frame: ½M|v_rel|² + ½ω_rel·Jω_rel − Mμ/r − ½M|ω_B×r|² + Σ ½k s² over the pads;
        /// <paramref name="pads"/> counts the pads in the ground.
        /// </summary>
        static double Energy(TestSimulation sim, VehicleState vehicle, out int pads)
        {
            pads = 0;
            MassProperties mass = sim.Mass.Get(vehicle);
            Vector3d spin = sim.Frames.AngularVelocity(Moon);
            Vector3d vRel = vehicle.Velocity - Vector3d.Cross(spin, vehicle.Position);
            Vector3d wRel = vehicle.AngularVelocity - vehicle.Attitude.Inverse.Rotate(spin);
            double r = vehicle.Position.Magnitude;
            double energy = 0.5 * mass.Mass * vRel.SqrMagnitude + 0.5 * Vector3d.Dot(wRel, mass.Inertia * wRel)
                - mass.Mass * TestBodies.MoonMu / r - 0.5 * mass.Mass * Vector3d.Cross(spin, vehicle.Position).SqrMagnitude;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (!sim.Gear.TryGetLeg(vehicle.Parts[i], out LandingLegModuleDefinition leg, out _))
                {
                    continue;
                }

                Vector3d pad = vehicle.Parts[i].Position + vehicle.Parts[i].Rotation.Rotate(leg.FootPosition);
                Vector3d at = vehicle.Position + vehicle.Attitude.Rotate(pad - mass.CentreOfMass);
                double depth = System.Math.Max(0, TestBodies.MoonRadius - at.Magnitude);
                energy += 0.5 * leg.SpringStiffness * depth * depth;
                pads += depth > 0 ? 1 : 0;
            }

            return energy;
        }

        [Test]
        public void Energy_never_increases_in_contact_over_random_drops()
        {
            var random = new Pcg32(42, 7);
            // Frictionless: the normal spring-dampers alone (brief §H: explicit force, dissipative while ζ ≥ ω·dt/4). Friction's stick
            // springs store a little energy and give it back, so with friction the check is over the drop, not step by step.
            double worst = double.NegativeInfinity;
            for (int drop = 0; drop < 12; drop++)
            {
                TestSimulation sim = Flat(0, Unheld(drop % 2 == 0 ? 0.0 : ContactLaws.Default.Friction));
                bool frictionless = drop % 2 == 0;
                double sink = 0.5 + 2.0 * random.NextDouble();
                double drift = random.NextDouble();
                double heading = 2 * System.Math.PI * random.NextDouble();
                double tilt = 4 * Degrees * random.NextDouble();
                QuaternionD local = sim.Frames.LocalFrameToInertial(Moon, Site, 0);
                Vector3d up = local.Rotate(Vector3d.UnitZ);
                Vector3d horizontal = local.Rotate(new Vector3d(System.Math.Cos(heading), System.Math.Sin(heading), 0));
                QuaternionD attitude = QuaternionD.AxisAngle(new Vector3d(-System.Math.Sin(heading), System.Math.Cos(heading), 0), tilt);
                VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(0), Moon, Site, attitude, 0.3, up * -sink + horizontal * drift);

                // A pad entering the ground mid-step was free of force for that step: its spring energy ½k s² appears unpaid (at
                // most ½k(v·dt)², the explicit scheme's entry error). Every step whose pads stay in the ground must not add energy.
                double previous = Energy(sim, lander, out int padsBefore), start = previous;
                for (int i = 0; i < 250; i++)
                {
                    sim.Steps(1);
                    double now = Energy(sim, lander, out int padsAfter);
                    if (frictionless && padsBefore > 0 && padsAfter == padsBefore)
                    {
                        worst = System.Math.Max(worst, now - previous);
                    }

                    previous = now;
                    padsBefore = padsAfter;
                }

                TestContext.WriteLine($"drop {drop} (μ {(frictionless ? 0 : ContactLaws.Default.Friction)}): sink {sink:F2} m/s, drift {drift:F2} m/s, tilt {tilt / Degrees:F1}°: ΔE {previous - start:F0} J");
                Assert.That(previous, Is.LessThan(start));
            }

            TestContext.WriteLine($"largest one-step rise: {worst:E2} J");
            Assert.That(worst, Is.LessThan(1.0), "J per step: no step adds energy beyond rounding");
        }

        [Test]
        public void Friction_holds_on_a_slope_below_the_friction_angle_and_slides_above_it()
        {
            // A low centre of mass (20 t of ballast under the core): it slides long before it could tip.
            double frictionAngle = System.Math.Atan(ContactLaws.Default.Friction) / Degrees;
            foreach (double slope in new[] { frictionAngle - 6, frictionAngle + 5 })
            {
                var plane = new PlaneTerrain(Moon, TestBodies.MoonRadius, Site, slope * Degrees);
                TestSimulation sim = TestSimulation.OverTerrain(plane, TestLander.Catalog(20000));
                VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(-1.8), Moon, Site, QuaternionD.AxisAngle(Vector3d.UnitY, slope * Degrees), 0.01, Vector3d.Zero);
                sim.Steps(250);
                Vector3d start = BodyFixed(sim, lander);
                double speedEarly = SurfaceSpeed(sim, lander);
                sim.Steps(250);
                // Along the slope (the legs' compression moves it into the plane, not along it).
                Vector3d shift = BodyFixed(sim, lander) - start;
                double moved = (shift - plane.Normal * Vector3d.Dot(shift, plane.Normal)).Magnitude;
                double acceleration = (SurfaceSpeed(sim, lander) - speedEarly) / 5.0;
                TestContext.WriteLine($"slope {slope:F1}° (friction angle {frictionAngle:F1}°): {lander.Situation}, moved {moved:E2} m from 5 to 10 s, tilt {Tilt(sim, lander) / Degrees:F1}°");
                if (slope < frictionAngle)
                {
                    Assert.That(lander.Situation, Is.EqualTo(Situation.Landed));
                    Assert.That(moved, Is.LessThan(1e-6), "it sticks: no creep from 5 s to 10 s");
                }
                else
                {
                    Assert.That(lander.Situation, Is.EqualTo(Situation.Flying));
                    // Sliding: a = g(sin θ − μ cos θ).
                    double expected = SurfaceGravity * (System.Math.Sin(slope * Degrees) - ContactLaws.Default.Friction * System.Math.Cos(slope * Degrees));
                    TestContext.WriteLine($"  sliding at {acceleration:F4} m/s² (g(sinθ − μcosθ) = {expected:F4})");
                    Assert.That(acceleration, Is.EqualTo(expected).Within(3).Percent);
                    Assert.That(Tilt(sim, lander) / Degrees, Is.EqualTo(slope).Within(3), "slides upright, does not tip");
                }
            }
        }

        static Vector3d BodyFixed(TestSimulation sim, VehicleState vehicle) =>
            sim.Frames.BodyFixedToInertial(Moon, sim.Universe.Time).Inverse.Rotate(sim.Reader(vehicle).ReferencePosition);

        /// <summary>
        /// The springs' lean (T10 astrodynamics review), on the specified legs: 15 t of ballast 6 m up on a 10° slope leans a further
        /// Δθ = m·g·h·sin α/(2kR_p² − m·g·h·cos α) — 1.31° on this lander, so it settles at 11.31° ± 0.2° with its uphill legs still
        /// loaded — and the tip read-out is the compliant one: α + Δθ(α) = atan(margin/h).
        /// </summary>
        [Test]
        public void On_a_slope_the_legs_lean_it_by_the_spring_moment_and_the_tip_read_out_counts_it()
        {
            PartCatalog parts = TestLander.Catalog(15000);
            TestSimulation probe = Slope(0, parts);
            VehicleState sample = TestLander.Place(probe, TestLander.Blueprint(6.0), Moon, Site, QuaternionD.Identity, 1.0, Vector3d.Zero);
            double margin = TestLander.PadRadius * System.Math.Cos(45 * Degrees);
            double height = probe.Mass.Get(sample).CentreOfMass.Z + TestLander.PadDepth;
            double weightMoment = TestLander.Mass * SurfaceGravity * height;
            double stiffness = 2 * TestLander.LegStiffness * TestLander.PadRadius * TestLander.PadRadius;
            double rigid = System.Math.Atan(margin / height);
            double slope = 10 * Degrees;
            double expectedTilt = slope + weightMoment * System.Math.Sin(slope) / (stiffness - weightMoment * System.Math.Cos(slope));
            TestContext.WriteLine($"rigid tip {rigid / Degrees:F2}°, lean at 10° {(expectedTilt - slope) / Degrees:F2}°, compliant tip {probe.Stability.TipLimit(sample, probe.Universe.Time) / Degrees:F2}°");
            Assert.That(expectedTilt / Degrees, Is.EqualTo(11.31).Within(0.02), "the review's number for this lander");

            // The read-out: the slope α_c whose total lean reaches the rigid angle.
            double tip = probe.Stability.TipLimit(sample, probe.Universe.Time);
            double lean = weightMoment * System.Math.Sin(tip) / (stiffness - weightMoment * System.Math.Cos(tip));
            Assert.That((tip + lean) / Degrees, Is.EqualTo(rigid / Degrees).Within(1e-3), "the read-out uses the vehicle's own mass and g at its height");
            Assert.That(probe.Stability.RigidTipLimit(sample, probe.Universe.Time), Is.EqualTo(rigid).Within(1e-9));

            TestSimulation sim = Slope(slope, parts, Unheld(ContactLaws.Default.Friction));
            VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(6.0), Moon, Site, QuaternionD.AxisAngle(Vector3d.UnitY, slope), 0.01, Vector3d.Zero);
            sim.Steps(1500);
            int loaded = 0;
            for (int i = 0; i < lander.GroundContact.Count; i++)
            {
                loaded += lander.GroundContact[i].Element == ContactElement.Leg && lander.GroundContact[i].NormalLoad > 0 ? 1 : 0;
            }

            TestContext.WriteLine($"settled tilt {Tilt(sim, lander) / Degrees:F2}° (expected {expectedTilt / Degrees:F2}°), pads loaded {loaded}");
            Assert.That(Tilt(sim, lander) / Degrees, Is.EqualTo(expectedTilt / Degrees).Within(0.2));
            Assert.That(loaded, Is.EqualTo(4), "the uphill legs still carry load");
        }

        /// <summary>
        /// The hold's hysteresis (S4 review finding 2): landed on its legs with the engine holding T/W 1.01, the lander stays in one
        /// state — no lift-off, no re-settling, no SituationChanged flicker (the old rule lifted off at any net upward force and
        /// re-settled a second later, every second).
        /// </summary>
        [Test]
        public void Landed_at_a_thrust_to_weight_of_1_01_it_stays_in_one_state()
        {
            TestSimulation sim = Flat();
            VehicleState lander = Drop(sim, TestLander.Powered(0), 1.0);
            sim.Input(lander, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.StepUntil(() => lander.Situation == Situation.Landed, 500);
            int changes = sim.Events.Situations.Count;

            double throttle = 1.01 * sim.Mass.Get(lander).Mass * (TestBodies.MoonMu / lander.Position.SqrMagnitude) / TestParts.EngineS2Thrust;
            sim.Input(lander, throttle, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1000);
            TestContext.WriteLine($"throttle {throttle:F4}; {sim.Events.Situations.Count - changes} situation changes in 20 s, {lander.Situation}");
            Assert.That(sim.Events.Situations.Count - changes, Is.EqualTo(0), "no flicker");
            Assert.That(lander.Situation, Is.EqualTo(Situation.Landed));
        }

        [Test]
        public void Landed_it_stays_put_on_the_turning_Moon_through_an_hour_of_warp_and_lifts_off_under_thrust()
        {
            TestSimulation sim = Flat();
            VehicleState lander = Drop(sim, TestLander.Powered(0), 1.0);
            sim.StepUntil(() => lander.Situation == Situation.Landed, 500);
            Vector3d anchored = BodyFixed(sim, lander);
            double settled = lander.GroundContact[0].Compression;

            sim.Clock.RequestWarpRate(1000);
            double end = sim.Universe.Time + 3600;
            while (sim.Universe.Time < end)
            {
                sim.Coordinator.Advance(0.05);
            }

            sim.Clock.RequestWarpRate(1);
            double drift = (BodyFixed(sim, lander) - anchored).Magnitude;
            TestContext.WriteLine($"after {sim.Universe.Time:F0} s: drift {drift:E2} m, {lander.Situation}");
            Assert.That(lander.Situation, Is.EqualTo(Situation.Landed));
            Assert.That(drift, Is.LessThan(1e-3));
            Assert.That(lander.GroundContact[0].Compression, Is.EqualTo(settled), "the legs stay as they settled");

            sim.Input(lander, 1.0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.StepUntil(() => lander.Situation == Situation.Flying, 200);
            sim.Steps(150);
            double height = sim.Frames.ToGeodetic(Moon, sim.Reader(lander).ReferencePosition, sim.Universe.Time).Altitude - TestLander.PadDepth;
            TestContext.WriteLine($"3 s after lift-off the pads are {height:F2} m up");
            Assert.That(height, Is.GreaterThan(2.0));
            Assert.That(lander.GroundContact.Count, Is.EqualTo(0));
        }

        [Test]
        public void Resting_on_legs_or_hull_at_50_Hz_nothing_grows_over_60_s()
        {
            ContactSettings noLanding = Unheld(ContactLaws.Default.Friction);
            TestSimulation sim = Slope(10 * Degrees, TestLander.Catalog(0), noLanding);
            VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(0), Moon, Site, QuaternionD.AxisAngle(Vector3d.UnitY, 10 * Degrees), 0.0, Vector3d.Zero);

            TestSimulation hull = TestSimulation.OverTerrain(TestSimulation.FlatGround(), null, noLanding);
            QuaternionD local = hull.Frames.LocalFrameToInertial(Moon, Site, 0);
            Vector3d origin = hull.Frames.SurfacePosition(Moon, new GeodeticCoordinate(Site.Latitude, Site.Longitude, 1.0), 0);
            VehicleState pod = hull.Factory.Create(TestParts.PodOnly(), new VehiclePlacement(Moon,
                new StateVector(origin, hull.Frames.RotationVelocityAt(Moon, origin)), local, local.Inverse.Rotate(hull.Frames.AngularVelocity(Moon)), Situation.Flying));

            double early = 0, late = 0;
            for (int i = 0; i < 3000; i++)
            {
                sim.Steps(1);
                hull.Steps(1);
                double speed = System.Math.Max(SurfaceSpeed(sim, lander), SurfaceSpeed(hull, pod));
                if (i >= 500 && i < 1000) early = System.Math.Max(early, speed);
                if (i >= 2500) late = System.Math.Max(late, speed);
            }

            TestContext.WriteLine($"largest surface speed 10–20 s: {early:E2} m/s, 50–60 s: {late:E2} m/s");
            Assert.That(lander.Situation, Is.EqualTo(Situation.Flying));
            Assert.That(late, Is.LessThanOrEqualTo(System.Math.Max(early, 1e-6)));
            Assert.That(late, Is.LessThan(1e-4), "at rest");
        }

        static double SurfaceSpeed(TestSimulation sim, VehicleState vehicle) =>
            (vehicle.Velocity - sim.Frames.RotationVelocityAt(Moon, vehicle.Position)).Magnitude;
    }
}

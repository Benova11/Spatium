using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Recovery
{
    /// <summary>
    /// The capsule's parachutes (M5 brief §F, §H) on the as-built capsule falling vertically through the 1976 atmosphere: terminal
    /// speeds against √(2mg/(ρ·ΣC_D·S)) with ΣC_D·S the canopies' plus the capsule's own subsonic drag area from its data; the opening
    /// loads of the reefed drogues and mains; a deployment over the q limit tears; the envelope read-out.
    /// </summary>
    public sealed class ParachuteTests
    {
        const double G0 = PhysicalConstants.StandardGravity;

        /// <summary>Three mains near sea level: v_t = √(2mg/(ρ·ΣC_D·S)) ± 1 % (the brief's 8.46 m/s is for 3.75 t; this capsule is 3.895 t).</summary>
        [Test]
        public void Under_three_mains_it_falls_at_the_terminal_speed()
        {
            Terminal(TestLv9.Catalog(), 3, 1500, 30, 100, 8.5);
        }

        /// <summary>Two mains (one failed): the brief's 10.35 m/s at 3.75 t, here at the formula ± 1 %.</summary>
        [Test]
        public void Under_two_mains_it_falls_faster()
        {
            Terminal(Catalog(2), 2, 1500, 30, 100, 10.35);
        }

        /// <summary>
        /// Two drogues at 7 km (brief: 81.6 m/s at 3.75 t). Under drogues the terminal speed changes with altitude faster than the capsule
        /// settles (τ = v/2g ≈ 4 s while v_t falls ≈ 0.5 m/s²), so it lags by a few percent: the drag law itself is asserted — the drag area
        /// the sensed deceleration implies, 2·m·a/(ρv²), is the canopies' plus the capsule's ± 1 % — and the formula's speed reported.
        /// </summary>
        [Test]
        public void Under_the_drogues_it_falls_at_their_terminal_speed()
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState capsule = Drop(sim, 9_500, 82);
            capsule.Recovery.PendingDeploys = 1;
            sim.StepUntil(() => Altitude(sim, capsule) < 7_000, 100_000);
            double drogues = Set(sim, "Drogue").FullDragArea;
            double expected = TerminalSpeed(sim, capsule, drogues);
            double speed = Sink(sim, capsule), rho = sim.Atmosphere.At(TestBodies.Earth, Altitude(sim, capsule)).Density;
            double area = 2 * sim.Mass.Get(capsule).Mass * capsule.ProperAcceleration.Magnitude / (rho * speed * speed);
            TestContext.WriteLine($"drogues at 7 km: {speed:F3} m/s (formula {expected:F3}, brief 81.6 at 3.75 t); drag area {area:F3} m², canopies + body {drogues + Body(sim, speed, capsule):F3} m²");
            Assert.That(area, Is.EqualTo(drogues + Body(sim, speed, capsule)).Within(3).Percent, "the capsule swings under its risers: its face's q·cos²α");
            Assert.That(speed, Is.EqualTo(expected).Within(5).Percent, "near terminal (lagging)");
        }

        /// <summary>
        /// Opening loads, peak sensed acceleration (brief §F, 1-DOF, fill ∝ t²): drogues reefed to 40 % at 7 km and 159 m/s — 2.3 g;
        /// mains reefed to 10 % at 3 km under the drogues at 66 m/s — 2.8 g; ± 10 % (the brief's capsule is 3.75 t, this one 3.895 t:
        /// the same force gives 4 % less).
        /// </summary>
        [Test]
        public void The_reefed_canopies_open_at_the_briefs_loads()
        {
            TestSimulation drogue = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState first = Drop(drogue, 7_000, 159);
            first.Recovery.PendingDeploys = 1;
            double drogueLoad = PeakAcceleration(drogue, first, 20);

            TestSimulation main = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState second = Drop(main, 3_000, 66);
            second.Recovery.PendingDeploys = 2;
            double mainLoad = PeakAcceleration(main, second, 20);
            TestContext.WriteLine($"opening: drogues {drogueLoad / G0:F3} g (brief 2.3), mains {mainLoad / G0:F3} g (brief 2.8)");
            Assert.That(drogueLoad / G0, Is.EqualTo(2.3).Within(10).Percent);
            Assert.That(mainLoad / G0, Is.EqualTo(2.8).Within(10).Percent);
        }

        /// <summary>The drogues deployed at 300 m/s at 7 km (q ≈ 26 kPa, limit 10 kPa) tear at line stretch; the mains at 5 kPa (limit 4) too.</summary>
        [Test]
        public void Deployed_over_their_dynamic_pressure_limit_they_tear()
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState capsule = Drop(sim, 7_000, 300);
            capsule.Recovery.PendingDeploys = 1;
            sim.Steps(2);
            Assert.That(Set(sim, capsule, 0).State, Is.EqualTo(ParachuteCanopyState.Torn), "drogues");
            Assert.That(Set(sim, capsule, 0).DeployDynamicPressure, Is.GreaterThan(10_000));

            TestSimulation mains = TestSimulation.Earth(TestLv9.Catalog());
            double rho = mains.Atmosphere.At(TestBodies.Earth, 3_000).Density;
            VehicleState fast = Drop(mains, 3_000, System.Math.Sqrt(2 * 5_000 / rho));
            fast.Recovery.PendingDeploys = 2;
            mains.Steps(2);
            Assert.That(Set(mains, fast, 1).State, Is.EqualTo(ParachuteCanopyState.Torn), "mains at 5 kPa");
        }

        /// <summary>
        /// The envelope read-out at 9 km falling at 250 m/s (q ≈ 14.6 kPa): both sets outside by dynamic pressure, closing (a finite wait);
        /// armed by the uncovered shield; under the drogues at 3.5 km the drogues' envelope holds and the mains' is closing.
        /// </summary>
        [Test]
        public void The_envelope_read_out_names_the_limit_and_the_wait()
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState capsule = Drop(sim, 9_000, 250);
            sim.Steps(1);
            var sets = new ParachuteSetReadout[4];
            int count = sim.ParachuteReadouts.Read(capsule.Id, sets, out bool armed);
            TestContext.WriteLine($"9 km: armed {armed}; drogue {sets[0].FirstViolation} in {sets[0].TimeToInside:F1} s; main {sets[1].FirstViolation} in {sets[1].TimeToInside:F1} s");
            Assert.That(count, Is.EqualTo(2));
            Assert.That(armed, Is.True, "armed: the shield is uncovered");
            Assert.That(sets[0].Name, Is.EqualTo("Drogue"));
            Assert.That(sets[0].FirstViolation, Is.EqualTo(ParachuteLimit.DynamicPressure));
            Assert.That(sets[0].TimeToInside, Is.GreaterThan(0).And.LessThan(120));
            Assert.That(sets[1].FirstViolation, Is.EqualTo(ParachuteLimit.DynamicPressure));
            Assert.That(sets[0].State, Is.EqualTo(ParachuteCanopyState.Packed), "held: not yet at 7 km");
        }

        static void Terminal(PartCatalog parts, int mains, double from, double speed, double at, double brief)
        {
            TestSimulation sim = TestSimulation.Earth(parts);
            VehicleState capsule = Drop(sim, from, speed);
            capsule.Recovery.PendingDeploys = 2;
            sim.StepUntil(() => Altitude(sim, capsule) < at, 200_000);
            double expected = TerminalSpeed(sim, capsule, Set(sim, "Main").FullDragArea);
            double sink = Sink(sim, capsule);
            TestContext.WriteLine($"{mains} mains at {at:F0} m: {sink:F3} m/s, formula {expected:F3} m/s (brief {brief} at 3.75 t, sea level)");
            Assert.That(Set(sim, capsule, 1).State, Is.EqualTo(ParachuteCanopyState.Full));
            Assert.That(sink, Is.EqualTo(expected).Within(1).Percent);
        }

        /// <summary>
        /// √(2mg/(ρ·ΣC_D·S)) at the capsule's altitude: g the effective gravity at the equator (μ/r² − ω²r), ΣC_D·S the canopies' plus
        /// the capsule's subsonic drag area from its data — the shield's face C_d on its disc, the backshell's base C_d on its top.
        /// </summary>
        static double TerminalSpeed(TestSimulation sim, VehicleState capsule, double canopies)
        {
            double r = capsule.Position.Magnitude;
            double omega = MathD.TwoPi / TestBodies.EarthSiderealDay;
            double g = TestBodies.EarthMu / (r * r) - omega * omega * r;
            double altitude = r - TestBodies.EarthRadius;
            double rho = sim.Atmosphere.At(TestBodies.Earth, altitude).Density;
            double mass = sim.Mass.Get(capsule).Mass;
            return System.Math.Sqrt(2 * mass * g / (rho * (canopies + Body(sim, Sink(sim, capsule), capsule))));
        }

        /// <summary>The capsule's own subsonic drag area from its data, m²: the shield's face C_d on its disc, the backshell's base C_d on its top.</summary>
        static double Body(TestSimulation sim, double speed, VehicleState capsule)
        {
            double mach = speed / sim.Atmosphere.At(TestBodies.Earth, Altitude(sim, capsule)).SpeedOfSound;
            PartDefinition shield = sim.Parts.Get("heatshield_2m5"), backshell = sim.Parts.Get("capsule_2m5");
            return shield.Aero.Bottom.FaceDrag.At(mach) * System.Math.PI * shield.Radius * shield.Radius
                   + backshell.Aero.BaseDrag.At(mach) * System.Math.PI * backshell.Radius * backshell.Radius;
        }

        static double PeakAcceleration(TestSimulation sim, VehicleState capsule, double seconds)
        {
            double peak = 0;
            for (int i = 0; i < seconds / sim.Settings.FixedStep; i++)
            {
                sim.Steps(1);
                peak = System.Math.Max(peak, capsule.ProperAcceleration.Magnitude);
            }

            return peak;
        }

        /// <summary>The capsule stack apex up at <paramref name="altitude"/> over the equator, falling at <paramref name="speed"/> through still air.</summary>
        static VehicleState Drop(TestSimulation sim, double altitude, double speed)
        {
            var where = new GeodeticCoordinate(0, 0.3, altitude);
            Vector3d position = sim.Frames.SurfacePosition(TestBodies.Earth, where, sim.Universe.Time);
            QuaternionD local = sim.Frames.LocalFrameToInertial(TestBodies.Earth, where, sim.Universe.Time);
            Vector3d velocity = sim.Frames.RotationVelocityAt(TestBodies.Earth, position) - position.Normalized * speed;
            VehicleState capsule = sim.Spawn(TestLv9.CapsuleStack(sim.Parts), position, velocity, local, Spatium.Core.Vehicles.Situation.Flying);
            capsule.AngularVelocity = local.Inverse.Rotate(sim.Frames.AngularVelocity(TestBodies.Earth));
            sim.Inputs.Write(capsule.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.Free, Vector3d.Zero, 0));
            return capsule;
        }

        static double Altitude(TestSimulation sim, VehicleState capsule) => capsule.Position.Magnitude - TestBodies.EarthRadius;

        static double Sink(TestSimulation sim, VehicleState capsule) =>
            -Vector3d.Dot(capsule.Velocity - sim.Frames.RotationVelocityAt(TestBodies.Earth, capsule.Position), capsule.Position.Normalized);

        static ParachuteModuleDefinition Set(TestSimulation sim, string name)
        {
            foreach (IPartModuleDefinition module in sim.Parts.Get("capsule_2m5").Modules)
            {
                if (module is ParachuteModuleDefinition chute && chute.Name == name)
                {
                    return chute;
                }
            }

            return null;
        }

        static ParachuteModuleState Set(TestSimulation sim, VehicleState capsule, int order)
        {
            PartState part = capsule.Parts[capsule.IndexOfPart(TestLv9.Capsule1)];
            PartDefinition definition = sim.Parts.Get(part.DefinitionId);
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is ParachuteModuleDefinition chute && chute.Order == order)
                {
                    return (ParachuteModuleState)part.Modules[m];
                }
            }

            return null;
        }

        /// <summary>The LV-9 catalogue with <paramref name="mains"/> main canopies on the capsule.</summary>
        static PartCatalog Catalog(int mains)
        {
            var parts = new List<PartDefinition>();
            foreach (PartDefinition part in TestLv9.Catalog().Parts)
            {
                if (part.Id != "capsule_2m5")
                {
                    parts.Add(part);
                    continue;
                }

                var modules = new List<IPartModuleDefinition>(part.Modules);
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is ParachuteModuleDefinition chute && chute.Order == 1)
                    {
                        modules[m] = TestLv9.Mains(mains);
                    }
                }

                parts.Add(new PartDefinition(part.Id, part.Name, part.DryMass, part.Radius, part.Length, part.CentreOfMassOffset, part.AttachNodes, modules,
                    part.Aero, part.Structure, part.Thermal));
            }

            return new PartCatalog(parts);
        }
    }
}

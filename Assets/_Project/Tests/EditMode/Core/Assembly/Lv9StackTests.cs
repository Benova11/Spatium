using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// LV-9 with the lunar stack (the hand copy of the shipping assets, <see cref="TestLv9"/>) against the reference-mission
    /// spec §2: its parts meet node to node, its masses roll up to the spec's table, and Core's design analysis — what the
    /// hall shows — gives the spec's lift-off thrust-to-weight and per-stage Δv. The hall opens it (blueprint → design →
    /// blueprint keeps every placement, radial parts' turns included).
    /// </summary>
    public sealed class Lv9StackTests
    {
        const double Tonne = 1000;

        [Test]
        public void The_parts_meet_node_to_node()
        {
            PartCatalog catalog = TestLv9.Catalog();
            BlueprintNodeTests.AssertNodesMeet(catalog, TestLv9.Lv9(catalog));
        }

        /// <summary>
        /// Spec §2.3–2.4: spacecraft 67.75 t at TLI (C 3.90, R 15.64, D 48.21); stages S1 362 t dry + 4,429 t, S2 99 t dry +
        /// 1,208 t, interstage 8 t, adapter 5 t, shroud 6 t; lift-off 6,387 t. Differences, by design: the third stage carries
        /// LV-1's tanks at their geometric capacity (175.9 t, not the spec's round 187 t) and no <c>adapter_payload_3m7</c>
        /// (13.85 t dry, not 14.85). Tolerance: 0.1 % on the spacecraft and the 9 m stages, 0.5 % on the lift-off mass.
        /// </summary>
        [Test]
        public void The_masses_roll_up_to_the_spec_table()
        {
            PartCatalog catalog = TestLv9.Catalog();
            VehicleBlueprint lv9 = TestLv9.Lv9(catalog);
            var sums = new Dictionary<string, double>();
            double total = 0;
            foreach (PartPlacement p in lv9.Parts)
            {
                PartDefinition part = catalog.Get(p.PartId);
                double wet = part.DryMass;
                foreach (IPartModuleDefinition module in part.Modules)
                {
                    if (module is TankModuleDefinition tank)
                    {
                        wet += tank.Capacity;
                    }
                }

                string group = Group(p.InstanceId);
                sums[group] = (sums.TryGetValue(group, out double s) ? s : 0) + wet;
                total += wet;
            }

            foreach (KeyValuePair<string, double> g in sums)
            {
                TestContext.WriteLine($"{g.Key,-12} {g.Value / Tonne,9:F2} t");
            }

            TestContext.WriteLine($"lift-off     {total / Tonne,9:F2} t ({lv9.Parts.Count} parts)");
            Assert.That(sums["capsule"], Is.EqualTo(3895).Within(0.1).Percent, "capsule + heat shield (spec 3,900 incl. rounding)");
            Assert.That(sums["return"], Is.EqualTo(15638).Within(0.1).Percent, "return stage");
            Assert.That(sums["descent"], Is.EqualTo(48213).Within(0.1).Percent, "descent stage");
            Assert.That(sums["S1"], Is.EqualTo(362 * Tonne + 4429 * Tonne).Within(0.1).Percent, "first stage (spec 362 + 4,429 t)");
            Assert.That(sums["S2"], Is.EqualTo(99 * Tonne + 1208 * Tonne).Within(0.1).Percent, "second stage (spec 99 + 1,208 t)");
            Assert.That(sums["S3"], Is.EqualTo(13850 + TestVehicles.Lv1BoosterTankPropellant + TestVehicles.Lv1UpperPropellant + TestSystems.S3Rcs).Within(0.01).Percent,
                "third stage: LV-1's tanks at their geometric capacity, no payload adapter; M6: + 150 kg MMH/NTO");
            Assert.That(total, Is.EqualTo(6387 * Tonne).Within(0.5).Percent, "lift-off mass (spec 6,387 t)");
        }

        /// <summary>
        /// The hall's numbers (Core's <see cref="IDesignAnalysis"/>): lift-off T/W 1.32 (spec), Δv in vacuum per propulsive stage
        /// against the spec's S1 4,060 / S2 4,910 m/s (±2 %); the third stage's full load (its insertion share plus TLI).
        /// </summary>
        [Test]
        public void The_design_analysis_gives_the_spec_thrust_to_weight_and_stage_delta_v()
        {
            var rig = new AssemblyRig(TestLv9.Catalog());
            VehicleDesign design = rig.Converter.FromBlueprint(TestLv9.Lv9(TestLv9.Catalog()));
            DesignReadout readout = rig.Analysis.Analyse(design, MissionTargetDefinition.None);
            StagePerformance performance = readout.Performance;
            TestContext.WriteLine($"parts {readout.PartCount}, height {readout.Geometry.Height:F1} m, wet {performance.MassWet / Tonne:F1} t, lift-off T/W {performance.LiftOffTwr:F3}");
            var propulsive = new List<StageReadout>();
            foreach (StageReadout stage in performance.Stages)
            {
                TestContext.WriteLine($"stage {stage.Index}: Δv vac {stage.DeltaVVacuum:F0} m/s, as configured {stage.DeltaV:F0}, T/W {stage.TwrIgnition:F2}→{stage.TwrBurnout:F2}, " +
                                      $"burn {stage.BurnTime:F0} s, {stage.MassAtIgnition / Tonne:F1} → {stage.MassAtBurnout / Tonne:F1} t");
                if (stage.IsPropulsive)
                {
                    propulsive.Add(stage);
                }
            }

            Assert.That(performance.LiftOffTwr, Is.EqualTo(1.32).Within(0.02), "lift-off T/W (spec 1.32)");
            Assert.That(readout.Geometry.Height, Is.EqualTo(169).Within(5), "height (spec ≈ 169 m)");
            Assert.That(propulsive.Count, Is.EqualTo(5), "S1, S2, S3, descent, return");
            Assert.That(propulsive[0].DeltaVVacuum, Is.EqualTo(4060).Within(2).Percent, "S1 Δv (spec 4,060)");
            // The spec's S2 carries the shroud through its burn; the stack drops it early in the burn as flown (+43 m/s).
            Assert.That(propulsive[1].DeltaVVacuum, Is.EqualTo(4910 + 43).Within(2).Percent, "S2 Δv (spec 4,910, shroud dropped in the burn)");
        }

        /// <summary>
        /// The hall's maximum diameter is the stack's — its widest part, the 9 m thrust structures' measured skirt (radius 4.9738 m)
        /// — not the reach of the spacecraft's stowed solar wings, antenna and legs (their deployed cylinders put it at 17.1 m):
        /// the stowed rule the air's shadowing uses.
        /// </summary>
        [Test]
        public void The_max_diameter_is_the_stack_not_its_stowed_appendages()
        {
            var rig = new AssemblyRig(TestLv9.Catalog());
            DesignReadout readout = rig.Analysis.Analyse(rig.Converter.FromBlueprint(TestLv9.Lv9(TestLv9.Catalog())), MissionTargetDefinition.None);
            Assert.That(readout.Geometry.MaxDiameter, Is.EqualTo(2 * 4.9738).Within(1e-6), "the 9 m stages' thrust-structure skirt");
        }

        [Test]
        public void The_hall_opens_it_with_every_placement_kept()
        {
            var rig = new AssemblyRig(TestLv9.Catalog());
            VehicleBlueprint shipped = TestLv9.Lv9(TestLv9.Catalog());
            VehicleBlueprint derived = rig.Converter.ToBlueprint(rig.Converter.FromBlueprint(shipped));
            Assert.That(derived.Parts.Count, Is.EqualTo(shipped.Parts.Count));
            var byId = new Dictionary<int, PartPlacement>();
            foreach (PartPlacement p in derived.Parts)
            {
                byId[p.InstanceId] = p;
            }

            foreach (PartPlacement expected in shipped.Parts)
            {
                PartPlacement actual = byId[expected.InstanceId];
                Assert.That(Vector3d.Distance(actual.Position, expected.Position), Is.LessThan(1e-3), expected.PartId + " #" + expected.InstanceId);
                Assert.That(Vector3d.Angle(actual.Rotation.Rotate(Vector3d.UnitX), expected.Rotation.Rotate(Vector3d.UnitX)), Is.LessThan(1e-6), expected.PartId + " #" + expected.InstanceId);
            }
        }

        /// <summary>
        /// The payload marker (LV-9's: the ascent ends at the third-stage ignition, activation 6) crosses blueprint → design →
        /// blueprint, and staging upkeep keeps it; LV-1 has none (every stage is the ascent's).
        /// </summary>
        [Test]
        public void The_payload_marker_round_trips_through_the_hall()
        {
            var rig = new AssemblyRig(TestLv9.Catalog());
            VehicleDesign lv9 = rig.Converter.FromBlueprint(TestLv9.Lv9(TestLv9.Catalog()));
            Assert.That(lv9.AscentStageLimit, Is.EqualTo(TestLv9.AscentStageLimit), "blueprint → design");
            Assert.That(rig.Converter.ToBlueprint(lv9).AscentStageLimit, Is.EqualTo(TestLv9.AscentStageLimit), "design → blueprint");
            Assert.That(rig.StagingOperations.Normalise(lv9).AscentStageLimit, Is.EqualTo(TestLv9.AscentStageLimit), "staging upkeep keeps it");
            Assert.That(rig.Converter.FromBlueprint(TestVehicles.Lv1()).AscentStageLimit, Is.EqualTo(VehicleBlueprint.AllStages), "LV-1 flies all its stages");
        }

        static string Group(int id) =>
            id == TestLv9.Capsule1 || id == TestLv9.HeatShield ? "capsule"
            : id == TestLv9.Service3 || id == TestLv9.ReturnEngine || (id >= TestLv9.FirstWing && id < TestLv9.FirstLeg) ? "return"
            : id == TestLv9.Lander || id == TestLv9.DescentEngine || (id >= TestLv9.FirstLeg && id < TestLv9.FirstS2Tank) ? "descent"
            : id == TestLv9.Decoupler || id == TestLv9.S3TopTank || id == TestLv9.S3Tank || id == TestLv9.S3Engine ? "S3"
            : id == TestLv9.ShroudId ? "shroud"
            : id == TestLv9.Adapter ? "adapter"
            : id == TestLv9.Interstage ? "interstage"
            : id == TestLv9.S2Mount || (id >= TestLv9.FirstS2Tank && id < TestLv9.FirstS1Tank) ? "S2"
            : "S1";
    }
}

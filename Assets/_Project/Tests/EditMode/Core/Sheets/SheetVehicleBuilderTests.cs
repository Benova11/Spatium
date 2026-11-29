using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using Spatium.Core.Sheets;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Core.Sheets
{
    /// <summary>
    /// The shipped sheet → vehicle generator (S7 T4): LV-1 written as a sheet is the hand-built LV-1; the tank and stage rules; the plain
    /// refusals; and the same sheet giving the same design bit for bit.
    /// </summary>
    public sealed class SheetVehicleBuilderTests
    {
        static RocketSheet Lv1Sheet => new RocketSheet("LV-1", new[]
        {
            new SheetStage(3.7, 48.0, "engine_booster", 9), new SheetStage(3.7, 6.0, "engine_vacuum", 1),
        }, TestVehicles.Lv1Payload, TestSheets.Fairing);

        /// <summary>
        /// LV-1 as a sheet (3.7 m: 48 m of tank on nine boosters, the 6 m upper stage on one vacuum engine, 15.35 t) on the stock parts is
        /// the hand-built blueprint (<see cref="TestVehicles.Lv1"/>, its positions typed in from the art's nodes): the same parts in the same
        /// places, and the same stage list. The payload's carrier is the design's own part (its mass is the sheet's payload), so it is
        /// the hand-built one under the design's key.
        /// </summary>
        [Test]
        public void LV1_as_a_sheet_is_the_hand_built_LV1()
        {
            VehicleBlueprint built = TestSheets.Build(TestSheets.StockBuilder(), Lv1Sheet).Blueprint;
            VehicleBlueprint hand = TestVehicles.Lv1();
            Assert.That(built.Parts.Count, Is.EqualTo(hand.Parts.Count));
            for (int i = 0; i < hand.Parts.Count; i++)
            {
                PartPlacement a = hand.Parts[i], b = built.Parts[i];
                Assert.That(Template(b.PartId), Is.EqualTo(a.PartId), $"part {i}");
                Assert.That(b.PartId, b.InstanceId == SheetVehicleBuilder.PayloadInstance ? Does.Match("^payload_mass_sim@[0-9a-f]{16}-2$") : Is.EqualTo(a.PartId), $"part {i}");
                Assert.That(b.AttachNodeId + ">" + b.ParentAttachNodeId, Is.EqualTo(a.AttachNodeId + ">" + a.ParentAttachNodeId), $"part {i} ({a.PartId})");
                Assert.That((b.Position - a.Position).Magnitude, Is.LessThan(1e-3), $"part {i} ({a.PartId}) at {b.Position.Z:F4}, hand-built {a.Position.Z:F4}");
            }

            Assert.That(built.Stages.Count, Is.EqualTo(hand.Stages.Count));
            for (int s = 0; s < hand.Stages.Count; s++)
            {
                Assert.That(built.Stages[s].PartInstanceIds.Count, Is.EqualTo(hand.Stages[s].PartInstanceIds.Count), $"stage {s}");
                Assert.That(Kind(built, built.Stages[s].PartInstanceIds[0]), Is.EqualTo(Kind(hand, hand.Stages[s].PartInstanceIds[0])), $"stage {s}");
            }
        }

        /// <summary>The catalogue part a flown part id was made from ("template@key-instance" → "template").</summary>
        static string Template(string partId) => partId.IndexOf('@') < 0 ? partId : partId.Substring(0, partId.IndexOf('@'));

        static string Kind(VehicleBlueprint blueprint, int instance)
        {
            foreach (PartPlacement p in blueprint.Parts)
            {
                if (p.InstanceId == instance)
                {
                    return p.PartId;
                }
            }

            return null;
        }

        /// <summary>
        /// The mass statement against the parts' own figures: three 16 m tanks' and the 6 m tank's propellant by the tank rule
        /// (<see cref="TankGeometry.Capacity"/>); the booster's inert mass 3 × 9.0 t + the 2.5 t thrust structure + 9 × 0.47 t + the 1.5 t
        /// interstage; the upper stage's 4.0 t + 0.55 t + its 150 kg of thruster propellant + the 1.0 t adapter that rides with it; and the
        /// engines' 9 × 850 kN at 327/300 s and 930 kN at 363 s.
        /// </summary>
        [Test]
        public void The_mass_statement_is_the_sum_of_the_parts()
        {
            SheetMassStatement mass = TestSheets.Build(TestSheets.StockBuilder(), Lv1Sheet).Mass;
            Assert.That(mass.Stages.Count, Is.EqualTo(2));
            Assert.That(mass.Stages[0].Propellant, Is.EqualTo(3 * TankGeometry.Capacity(1.85, 16.0, 832.6)).Within(1e-6));
            Assert.That(mass.Stages[1].Propellant, Is.EqualTo(TankGeometry.Capacity(1.85, 6.0, 832.6)).Within(1e-6));
            Assert.That(mass.Stages[0].InertMass, Is.EqualTo(3 * 9000 + 2500 + 9 * 470 + 1500).Within(1e-6));
            Assert.That(mass.Stages[1].InertMass, Is.EqualTo(4000 + 550 + 150 + 1000).Within(1e-6));
            Assert.That(mass.PayloadMass, Is.EqualTo(15350));
            Assert.That(mass.FairingMass, Is.EqualTo(1900));
            Assert.That(mass.Stages[0].VacuumThrust, Is.EqualTo(9 * 850000.0));
            Assert.That(mass.Stages[0].SeaLevelThrust, Is.EqualTo(9 * 850000.0 * 300 / 327).Within(1e-6));
            Assert.That(mass.Stages[1].VacuumThrust, Is.EqualTo(930000.0));
            Assert.That(mass.Stages[1].VacuumIsp, Is.EqualTo(363));
            Assert.That(mass.LiftOffMass, Is.EqualTo(mass.Stages[0].InertMass + mass.Stages[0].Propellant + mass.Stages[1].InertMass + mass.Stages[1].Propellant + 15350 + 1900).Within(1e-6));
        }

        /// <summary>A 38 m booster tank is two 16 m sections under the 6 m one; a 22 m upper-stage tank is a 16 m section over the 6 m engine tank.</summary>
        [Test]
        public void A_tank_is_made_from_the_fewest_sections_shorter_above_longer()
        {
            var sheet = new RocketSheet(null, new[] { new SheetStage(3.7, 38.0, "engine_booster", 8), new SheetStage(3.7, 22.0, "engine_vacuum", 1) }, 12000, TestSheets.Fairing);
            VehicleBlueprint blueprint = TestSheets.Build(TestSheets.StockBuilder(), sheet).Blueprint;
            var stack = new List<string>();
            var heights = new List<double>();
            foreach (PartPlacement p in blueprint.Parts)
            {
                if (p.InstanceId >= SheetVehicleBuilder.FirstStackInstance && !p.PartId.StartsWith("engine_", StringComparison.Ordinal))
                {
                    stack.Add(p.PartId);
                    heights.Add(p.Position.Z);
                }
            }

            Assert.That(stack, Is.EqualTo(new[]
            {
                "tank_3m7_l16", "tank_3m7_l6_upper", "interstage_3m7", "tank_3m7_l6_upper", "tank_3m7_l16", "tank_3m7_l16", "mount_3m7_9",
            }));
            Assert.That(heights, Is.Ordered.Descending, "listed from the top down");
        }

        /// <summary>
        /// A 9 m rocket with a 3.7 m third stage: the stage list fires the boosters, the pad's release, the interstage, the second stage, the
        /// fairing, then the 9 m → 3.7 m transition as the separation and the third stage's engine; a two-stage 9 m rocket keeps the
        /// transition under its payload (nothing fires it).
        /// </summary>
        [Test]
        public void The_stage_list_follows_the_stack()
        {
            var three = new RocketSheet(null, new[]
            {
                new SheetStage(9.0, 32.0, "engine_heavy", 16), new SheetStage(9.0, 16.0, "engine_heavy", 4), new SheetStage(3.7, 22.0, "engine_vacuum", 1),
            }, 100000, TestSheets.Fairing);
            VehicleBlueprint blueprint = TestSheets.Build(TestSheets.StockBuilder(), three).Blueprint;
            var fired = new List<string>();
            foreach (BlueprintStage stage in blueprint.Stages)
            {
                fired.Add(stage.PartInstanceIds.Count + "×" + Kind(blueprint, stage.PartInstanceIds[0]));
            }

            Assert.That(fired, Is.EqualTo(new[] { "16×engine_heavy", "1×mount_9m_34", "1×interstage_9m", "4×engine_heavy", "1×fairing_3m7", "1×adapter_9m_3m7", "1×engine_vacuum" }));

            var two = new RocketSheet(null, new[] { new SheetStage(9.0, 32.0, "engine_heavy", 16), new SheetStage(9.0, 16.0, "engine_heavy", 4) }, 60000, TestSheets.Fairing);
            blueprint = TestSheets.Build(TestSheets.StockBuilder(), two).Blueprint;
            int transition = -1;
            foreach (PartPlacement p in blueprint.Parts)
            {
                transition = p.PartId == "adapter_9m_3m7" ? p.InstanceId : transition;
            }

            Assert.That(transition, Is.GreaterThan(0), "the payload section sits on a transition");
            foreach (BlueprintStage stage in blueprint.Stages)
            {
                Assert.That(stage.PartInstanceIds, Has.None.EqualTo(transition));
            }
        }

        [TestCase(3.7, 48.0, "engine_booster", 7, 3.7, 6.0, "engine_vacuum", 1, "takes 1, 4, 5, 8 or 9 engines, not 7")]
        [TestCase(3.7, 20.0, "engine_booster", 9, 3.7, 6.0, "engine_vacuum", 1, "tank of 20 m is not made from")]
        [TestCase(3.7, 48.0, "engine_booster", 9, 3.7, 6.0, "engine_vacuum", 2, "takes one engine, not 2")]
        [TestCase(5.0, 48.0, "engine_booster", 9, 3.7, 6.0, "engine_vacuum", 1, "no parts for a 5 m stage")]
        [TestCase(3.7, 48.0, "engine_warp", 9, 3.7, 6.0, "engine_vacuum", 1, "no engine 'engine_warp'")]
        [TestCase(3.7, 48.0, "engine_booster", 9, 9.0, 8.0, "engine_heavy", 3, "no adapter from 3.7 m to 9 m")]
        [TestCase(3.7, 48.0, "engine_booster", 9, 3.7, 6.0, "engine_dry", 1, "the engine 'engine_dry' lists no propellants")]
        public void A_sheet_the_parts_cannot_build_is_refused_in_plain_words(double d1, double l1, string e1, int n1, double d2, double l2, string e2, int n2, string reason)
        {
            var sheet = new RocketSheet(null, new[] { new SheetStage(d1, l1, e1, n1), new SheetStage(d2, l2, e2, n2) }, 10000, TestSheets.Fairing);
            Assert.That(WithDryEngine().TryBuild(sheet, out SheetVehicle vehicle, out string problem), Is.False);
            Assert.That(vehicle, Is.Null);
            Assert.That(problem, Does.Contain(reason));
        }

        /// <summary>
        /// The shipped builder over the test catalogue plus "engine_dry": the vacuum engine with a mixture it draws nothing of (its one
        /// propellant at a share of 0), whose stage would burn an unbounded mass.
        /// </summary>
        static SheetVehicleBuilder WithDryEngine()
        {
            var parts = new List<PartDefinition>(TestLv9.Catalog().Parts);
            PartDefinition engine = parts.Find(p => p.Id == "engine_vacuum");
            var modules = new List<IPartModuleDefinition>();
            foreach (IPartModuleDefinition module in engine.Modules)
            {
                modules.Add(module is EngineModuleDefinition e
                    ? new EngineModuleDefinition(e.VacuumThrust, e.VacuumIsp, e.SeaLevelIsp, e.MinThrottle, new[] { new PropellantRatio(e.Propellants[0].Resource, 0) },
                        e.GimbalRange, e.Restarts, e.SpoolTime)
                    : module);
            }

            parts.Add(new PartDefinition("engine_dry", engine.Name, engine.DryMass, engine.Radius, engine.Length, engine.CentreOfMassOffset, engine.AttachNodes, modules,
                engine.Aero, engine.Structure, engine.Thermal));
            return new SheetVehicleBuilder(new PartCatalog(parts), SheetPartsTable.Stock(), new LoadSizedStructure(TestSheets.StructureSettings));
        }

        /// <summary>
        /// Part ids across designs (gate-4 S3): all 49 spike designs, sized and on the stock parts, with their catalogues merged into one
        /// — no id names two different parts (mass or limits), the catalogue's own parts are untouched in every design, and every part a
        /// design made its own (the payload's carrier included) carries that design's key, which no other design shares. Before the key
        /// two designs each flew an "interstage_3m7@12" with different limits.
        /// </summary>
        [Test]
        public void Two_designs_never_share_a_part_id_with_different_properties()
        {
            var merged = new Dictionary<string, string>();
            var owner = new Dictionary<string, string>();
            var stock = new Dictionary<string, string>();
            foreach (PartDefinition p in TestLv9.Catalog().Parts)
            {
                stock[p.Id] = Properties(p);
            }

            int own = 0;
            foreach (SpikeDesigns.Entry e in SpikeDesigns.All())
            {
                foreach (SheetVehicle vehicle in new[] { TestSheets.Build(e.Design), TestSheets.BuildStock(e.Design) })
                {
                    string key = null;
                    foreach (PartDefinition p in vehicle.Parts.Parts)
                    {
                        string properties = Properties(p);
                        if (merged.TryGetValue(p.Id, out string held))
                        {
                            Assert.That(properties, Is.EqualTo(held), $"#{e.Index}: '{p.Id}' names two different parts");
                        }

                        merged[p.Id] = properties;
                        if (stock.TryGetValue(p.Id, out string catalogued))
                        {
                            Assert.That(properties, Is.EqualTo(catalogued), $"#{e.Index}: the catalogue's '{p.Id}' was changed");
                            continue;
                        }

                        Assert.That(p.Id, Does.Match("^[a-z0-9_]+@[0-9a-f]{16}-[0-9]+$"), $"#{e.Index}");
                        string partKey = p.Id.Substring(p.Id.IndexOf('@') + 1, 16);
                        Assert.That(key ?? partKey, Is.EqualTo(partKey), $"#{e.Index}: one key per design");
                        key = partKey;
                        own++;
                    }

                    string payload = Kind(vehicle.Blueprint, SheetVehicleBuilder.PayloadInstance);
                    Assert.That(payload, Does.StartWith("payload_mass_sim@" + key), $"#{e.Index}: the payload's carrier is the design's own part");
                    Assert.That(vehicle.Parts.Get(payload).DryMass, Is.EqualTo(e.Design.Payload), $"#{e.Index}");

                    // The sized and the stock build of one sheet are different designs too: the key covers what the structure rule made of it.
                    Assert.That(owner.ContainsKey(key), Is.False, $"#{e.Index} shares its key with {(owner.TryGetValue(key, out string other) ? other : "")}");
                    owner[key] = "#" + e.Index.ToString(CultureInfo.InvariantCulture);
                }
            }

            Assert.That(owner.Count, Is.EqualTo(98));
            Assert.That(own, Is.GreaterThanOrEqualTo(49 + 49 * 4), "the payload carrier on the stock parts; with it the fairing, the adapter and a separation joint when sized");
        }

        static string Properties(PartDefinition d)
        {
            string B(double v) => BitConverter.DoubleToInt64Bits(v).ToString("x16", CultureInfo.InvariantCulture);
            return B(d.DryMass) + B(d.Structure.MaxCompression) + B(d.Structure.MaxTension) + B(d.Structure.MaxShear) + B(d.Structure.MaxBending) + B(d.Structure.MaxTorsion) +
                   B(d.Structure.PressurePreload);
        }

        /// <summary>
        /// The same sheet built twice (two builders, sized structure) is the same design in every bit: placements, part ids (the design's
        /// key with them), stages, masses and limits.
        /// </summary>
        [Test]
        public void The_same_sheet_is_the_same_design_bit_for_bit()
        {
            foreach (int index in new[] { 7, 25, 38, 47 })
            {
                SheetDesign design = SpikeDesigns.Get(index).Design;
                Assert.That(Fingerprint(TestSheets.Build(design)), Is.EqualTo(Fingerprint(TestSheets.Build(design))), $"design #{index}");
            }
        }

        static string Fingerprint(SheetVehicle vehicle)
        {
            string B(double v) => BitConverter.DoubleToInt64Bits(v).ToString("x16", CultureInfo.InvariantCulture);
            var text = new StringBuilder(vehicle.Name);
            foreach (PartPlacement p in vehicle.Blueprint.Parts)
            {
                PartDefinition d = vehicle.Parts.Get(p.PartId);
                text.Append('|').Append(p.InstanceId).Append(' ').Append(p.PartId).Append(' ').Append(p.ParentInstanceId).Append(' ').Append(p.AttachNodeId).Append(' ')
                    .Append(p.ParentAttachNodeId).Append(' ').Append(B(p.Position.X)).Append(B(p.Position.Y)).Append(B(p.Position.Z)).Append(' ').Append(B(d.DryMass))
                    .Append(B(d.Structure.MaxCompression)).Append(B(d.Structure.MaxTension)).Append(B(d.Structure.MaxShear)).Append(B(d.Structure.MaxBending))
                    .Append(B(d.Structure.MaxTorsion)).Append(B(d.Structure.PressurePreload));
            }

            foreach (BlueprintStage stage in vehicle.Blueprint.Stages)
            {
                text.Append('|').Append(string.Join(",", stage.PartInstanceIds));
            }

            foreach (SheetStageMass stage in vehicle.Mass.Stages)
            {
                text.Append('|').Append(B(stage.InertMass)).Append(B(stage.Propellant)).Append(B(stage.VacuumThrust));
            }

            return text.Append('|').Append(B(vehicle.Mass.PayloadMass)).Append(B(vehicle.Mass.FairingMass)).ToString();
        }
    }
}

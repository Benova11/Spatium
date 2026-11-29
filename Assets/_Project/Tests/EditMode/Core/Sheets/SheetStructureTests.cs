using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Sheets;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Core.Sheets
{
    /// <summary>
    /// Structure that sizes to its load (S7 T4), against the rule written out by hand (<see cref="SheetStructureSettings"/>): the design
    /// compression from the mass carried, the wall from NASA SP-8007's buckling allowable, the mass from the wall — and that the mass grows
    /// with the load. The constants here are typed in from the rule's sources, not read from the code.
    /// </summary>
    public sealed class SheetStructureTests
    {
        const double G0 = 9.80665, PeakG = 4.0, MaxQG = 2.5, MaxQ = 55000.0, Margin = 1.5;
        const double E = 73e9, Allowable = 250e6, Density = 2700.0, Fittings = 1.3;

        /// <summary>SP-8007: N_c = min(γ·0.605·E·t/r, σ_allow)·2πrt, γ = 1 − 0.901·(1 − e^(−√(r/t)/16)) (an unpressurised shell).</summary>
        static double Buckling(double r, double t)
        {
            double gamma = 1 - 0.901 * (1 - System.Math.Exp(-System.Math.Sqrt(r / t) / 16));
            return System.Math.Min(gamma * 0.605 * E * t / r, Allowable) * 2 * System.Math.PI * r * t;
        }

        static SheetDesign NineMetre(double payload) => new SheetDesign
        {
            Family = 90, StageCount = 2, S1Tanks = 6, S1Engines = 22, S2Tanks = 2, S2Engine = "engine_heavy", S2Engines = 4, Payload = payload,
        };

        static SheetStructureEntry Entry(SheetVehicle vehicle, int instance)
        {
            foreach (SheetStructureEntry entry in vehicle.Structure)
            {
                if (entry.InstanceId == instance)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>
        /// The payload adapter (3.7 m, 1.2 m long, 1.0 t on a wall sized for 1.2 MN) under 90, 134 and 180 t on a 9 m rocket (loads at which
        /// the acceleration case governs, not max q). It carries the
        /// payload, the fairing and itself at 4 g: N_d = 1.5 × M × 4 g₀ (5.4 MN of load at 134 t — the stock adapter failed at 1.2 MN on the
        /// pad). Its wall buckles at exactly that by SP-8007; its mass is the stock tonne plus 1.3 × 2,700 kg/m³ × 2π·1.85·1.2 m² × the wall
        /// it gained; and a heavier payload makes a heavier adapter.
        /// </summary>
        [Test]
        public void The_payload_adapter_grows_with_the_payload_by_the_rule()
        {
            double last = 0;
            foreach (double payload in new[] { 90000.0, 134390.0, 180000.0 })
            {
                SheetVehicle vehicle = TestSheets.Build(NineMetre(payload));
                SheetStructureEntry adapter = Entry(vehicle, SheetVehicleBuilder.AdapterInstance);
                double fairing = Entry(vehicle, SheetVehicleBuilder.FairingInstance).DryMass;
                double carried = payload + fairing + adapter.DryMass;
                double design = Margin * carried * PeakG * G0;
                Assert.That(adapter.DesignCompression, Is.EqualTo(design).Within(1e-9 * design), $"{payload / 1000:F0} t: the design compression");
                Assert.That(adapter.Part.Structure.MaxCompression, Is.EqualTo(design).Within(1e-6 * design), "the part fails where it was designed to");
                Assert.That(Buckling(1.85, adapter.Wall), Is.EqualTo(design).Within(1e-6 * design), "the wall buckles at the design compression");

                Assert.That(Buckling(1.85, adapter.StockWall), Is.EqualTo(1.2e6).Within(1.2), "the stock adapter's wall is the one for its 1.2 MN");
                double shell = Fittings * Density * 2 * System.Math.PI * 1.85 * 1.2;
                Assert.That(shell, Is.LessThan(1000 / adapter.StockWall), "the shell's own metal is the rate (the stock tonne is mostly avionics)");
                Assert.That(adapter.DryMass, Is.EqualTo(1000 + shell * (adapter.Wall - adapter.StockWall)).Within(1e-6));
                Assert.That(adapter.DryMass, Is.GreaterThan(last), "more load, more mass");
                last = adapter.DryMass;
            }

            Assert.That(last, Is.InRange(1200, 1350), "180 t: the stock tonne has become about 1.3 t");
        }

        /// <summary>
        /// The fairing is sized by the max-q case: its own mass at 2.5 g, the drag q·0.5·πr² and the nose's normal force F = q·α·2·πr² at
        /// 3° on its 9 m arm, N_d = 1.5 × (m·a + D + 2·F·L/r); the vehicle's lateral acceleration relieves under 1 % of the moment (a 2 t
        /// fairing on a rocket of hundreds of tonnes), which is the tolerance. q 55 kPa, r 1.85 m: D = 296 kN, F = 62 kN, 2FL/r = 602 kN.
        /// </summary>
        [Test]
        public void The_fairing_is_sized_for_the_nose_load_at_max_q()
        {
            SheetVehicle vehicle = TestSheets.Build(SpikeDesigns.Get(7).Design);
            SheetStructureEntry fairing = Entry(vehicle, SheetVehicleBuilder.FairingInstance);
            double area = System.Math.PI * 1.85 * 1.85;
            double drag = MaxQ * 0.5 * area;
            double nose = MaxQ * (3.0 * MathD.DegreesToRadians) * 2.0 * area;
            double design = Margin * (fairing.DryMass * MaxQG * G0 + drag + 2 * nose * 9.0 / 1.85);
            Assert.That(drag, Is.EqualTo(296e3).Within(1e3));
            Assert.That(nose, Is.EqualTo(62e3).Within(1e3));
            Assert.That(fairing.DesignCompression, Is.EqualTo(design).Within(0.01 * design));
            Assert.That(Buckling(1.85, fairing.Wall), Is.EqualTo(fairing.DesignCompression).Within(1e-6 * design));
            Assert.That(fairing.DryMass, Is.GreaterThan(fairing.StockDryMass), "the stock fairing (0.85 MN) was not sized for 3° at 55 kPa");
        }

        /// <summary>
        /// Every part of the stack below the payload section holds the peak-acceleration case with the margin, by sums made here over the
        /// blueprint's tree: the mass it carries is the vehicle's less everything hanging below it; its compression limit is at least
        /// 1.5 × (that mass at 4 g, or the thrust under it if that is less) less its pressure preload. On designs whose stock joints failed
        /// (a three-stage 3.7 m rocket, 9 m rockets under 134 and 214 t) and on one whose stock parts suffice.
        /// </summary>
        [TestCase(7)]
        [TestCase(25)]
        [TestCase(38)]
        [TestCase(46)]
        [TestCase(47)]
        public void Every_joint_holds_what_is_above_it_at_the_acceleration_limit(int index)
        {
            SheetVehicle vehicle = TestSheets.Build(SpikeDesigns.Get(index).Design);
            var children = new Dictionary<int, List<PartPlacement>>();
            var wet = new Dictionary<int, double>();
            double total = 0;
            foreach (PartPlacement p in vehicle.Blueprint.Parts)
            {
                PartDefinition d = vehicle.Parts.Get(p.PartId);
                double mass = d.DryMass;
                foreach (IPartModuleDefinition module in d.Modules)
                {
                    mass += module is TankModuleDefinition tank ? tank.Capacity : 0;
                }

                wet[p.InstanceId] = mass;
                total += mass;
                if (!children.TryGetValue(p.ParentInstanceId, out List<PartPlacement> list))
                {
                    children[p.ParentInstanceId] = list = new List<PartPlacement>();
                }

                list.Add(p);
            }

            double Below(int id)
            {
                double mass = 0;
                if (children.TryGetValue(id, out List<PartPlacement> list))
                {
                    foreach (PartPlacement child in list)
                    {
                        mass += wet[child.InstanceId] + Below(child.InstanceId);
                    }
                }

                return mass;
            }

            int checkedParts = 0;
            foreach (SheetStructureEntry entry in vehicle.Structure)
            {
                if (entry.InstanceId < SheetVehicleBuilder.FirstStackInstance || entry.Role == SheetPartRole.Engine)
                {
                    continue;
                }

                double carried = total - Below(entry.InstanceId);
                double load = System.Math.Min(carried * PeakG * G0, entry.Load.ThrustBelow);
                PartDefinition part = entry.Part;
                Assert.That(part.Structure.MaxCompression, Is.GreaterThanOrEqualTo(Margin * (load - part.Structure.PressurePreload) * (1 - 1e-9)),
                    $"#{index} part {entry.InstanceId} ({entry.TemplateId}) carrying {carried / 1000:F1} t");
                checkedParts++;
            }

            Assert.That(checkedParts, Is.GreaterThan(4));
        }

        /// <summary>
        /// LV-1 as a sheet keeps its stock tanks (their 12.5 and 17.7 MN cover the rule's loads) and gains about a third of a tonne, nearly all
        /// of it the fairing's; the 9 m rocket under 134 t gets a lighter interstage and transition than the stock ones, which were sized for
        /// LV-9's heavier stack — mass follows load both ways.
        /// </summary>
        [Test]
        public void Stock_parts_stay_where_they_suffice_and_light_loads_shed_mass()
        {
            SheetVehicle lv1 = TestSheets.Build(SpikeDesigns.Get(7).Design);
            double gained = 0;
            foreach (SheetStructureEntry entry in lv1.Structure)
            {
                gained += entry.DryMass - entry.StockDryMass;
                if (entry.Role == SheetPartRole.Tank || entry.Role == SheetPartRole.Mount || entry.Role == SheetPartRole.Engine)
                {
                    Assert.That(entry.IsStock, Is.True, entry.TemplateId);
                }
            }

            Assert.That(gained, Is.InRange(200, 450));

            SheetVehicle heavy = TestSheets.Build(SpikeDesigns.Get(38).Design);
            foreach (SheetStructureEntry entry in heavy.Structure)
            {
                if (entry.Role == SheetPartRole.Interstage || entry.Role == SheetPartRole.Transition)
                {
                    Assert.That(entry.DryMass, Is.LessThan(entry.StockDryMass), entry.TemplateId);
                    Assert.That(entry.Wall, Is.LessThan(entry.StockWall), entry.TemplateId);
                }
            }
        }
    }
}

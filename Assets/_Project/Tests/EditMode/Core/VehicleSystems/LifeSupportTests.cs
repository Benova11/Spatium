using NUnit.Framework;
using Spatium.Core.LifeSupport;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>Life support against the M6 brief's §9 reference values (area 2): linear pools, the CO₂ clock.</summary>
    public sealed class LifeSupportTests
    {
        const double Plenty = 1e6;

        static SystemsRig Cabin(double oxygenPrimary, double oxygenReserve, double lithiumHydroxide)
        {
            return new SystemsRig(
                new CommandModuleDefinition(Vector3d.Zero, 2, 20),
                TestSystems.Cabin(),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Oxygen, oxygenPrimary, SupplyOrder.Primary),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Oxygen, oxygenReserve, SupplyOrder.Reserve),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Water, Plenty, SupplyOrder.Primary),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Food, Plenty, SupplyOrder.Primary),
                new ConsumableStoreModuleDefinition(LifeSupportResources.LithiumHydroxide, lithiumHydroxide, SupplyOrder.Primary));
        }

        /// <summary>Brief §9: 27 kg of O₂ (22 service + 5 capsule reserve) for 2 crew at 0.84 kg/crew-day is empty at 16.07 d (1.389e6 s, ±1 s); the reserve opens at 22 kg's end.</summary>
        [Test]
        public void Oxygen_is_a_linear_pool_with_the_reserve_opening_when_the_primary_is_empty()
        {
            SystemsRig rig = Cabin(22, 5, Plenty);
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            double t0 = rig.Sim.Universe.Time, rate = 2 * 0.84 / 86400;
            rig.Sim.Systems.Advance(v, t0, 20 * 86400.0);
            VehicleSystemEvent opened = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.ReserveOpened);
            VehicleSystemEvent empty = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.OxygenSupplyExhausted);
            Assert.That(opened.Time - t0, Is.EqualTo(22 / rate).Within(1.0));
            Assert.That(empty.Time - t0, Is.EqualTo(1.389e6).Within(1e3).And.EqualTo(27 / rate).Within(1.0), "brief: 16.07 d");
        }

        /// <summary>
        /// Brief §9 (S6 astrodynamics review W2: cabin free volume 3 m³): with CO₂ removal stopped (no LiOH) the cabin's CO₂ rises at
        /// ṁ·R·T/(M·V) = 1.61005 kPa/h and reaches each level p at (p − 0.4 kPa)·V·M/(R·T·ṁ) after the start — 1 / 2 / 4 kPa (the warnings;
        /// 2 kPa is also the impairment) and 8 kPa (incapacitation) at 1,341.57 / 3,577.52 / 8,049.42 / 16,993.21 s (4.7203 h); the crew is
        /// then lost. Reference values R 8.314462618, M_CO₂ 0.0440095, 295 K, 2 crew × 1.04 kg/d, V the definition's; 1e-9 relative.
        /// </summary>
        [Test]
        public void Without_removal_the_carbon_dioxide_clock_runs_to_incapacitation()
        {
            SystemsRig rig = Cabin(Plenty, 0, 0);
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            double t0 = rig.Sim.Universe.Time, produced = 2 * 1.04 / 86400, volume = TestSystems.Cabin().CabinVolume;
            double perPascal = 0.0440095 * volume / (8.314462618 * 295.0);
            double At(double pascals) => (pascals - 400) * perPascal / produced;
            rig.Sim.Systems.Advance(v, t0, 86400.0);
            VehicleSystemEvent lost = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.CrewLost);
            Assert.That(volume, Is.EqualTo(3.0), "the capsule's free volume");
            Assert.That(produced / perPascal * 3600 / 1000, Is.EqualTo(1.61005).Within(1e-5 * 1.61005), "review: rise 1.61005 kPa/h");
            Assert.That(lost.Time - t0, Is.EqualTo(At(8000)).Within(1e-9 * At(8000)), "8 kPa");
            Assert.That(lost.Time - t0, Is.EqualTo(16993.2).Within(0.05), "review: 16,993.2 s = 4.7203 h");
            Assert.That(lost.Cause, Is.EqualTo((int)CrewLossCause.CarbonDioxide));
            var levels = rig.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.CarbonDioxideLevel);
            Assert.That(levels.Count, Is.EqualTo(3));
            Assert.That(levels[0].Time - t0, Is.EqualTo(At(1000)).Within(1e-9 * At(1000)), "1 kPa");
            Assert.That(levels[1].Time - t0, Is.EqualTo(At(2000)).Within(1e-9 * At(2000)), "2 kPa");
            Assert.That(levels[2].Time - t0, Is.EqualTo(At(4000)).Within(1e-9 * At(4000)), "4 kPa");
            VehicleSystemEvent impaired = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.CrewImpaired);
            Assert.That(impaired.Time - t0, Is.EqualTo(At(2000)).Within(1e-9 * At(2000)), "impaired at 2 kPa");
            Assert.That(rig.Module<CabinModuleState>(v).Condition, Is.EqualTo(CrewCondition.Lost));
        }

        /// <summary>
        /// The O₂ clock (S6 astrodynamics review): the supply out, the crew breathes the cabin down at 2 × 0.82 kg/d — 0.65473 kPa/h at 8 m³,
        /// × 8/V (1.74596 kPa/h at 3 m³) — from 21 kPa, impaired at 15 kPa, lost at 10 kPa: (21 kPa − p)·V·M/(R·T·ṁ) after the start
        /// (6.3003 h to 10 kPa at 3 m³); M_O₂ 0.0319988. 1e-9 relative.
        /// </summary>
        [Test]
        public void With_the_oxygen_supply_out_the_cabin_is_breathed_down_to_incapacitation()
        {
            SystemsRig rig = Cabin(0, 0, Plenty);
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            double t0 = rig.Sim.Universe.Time, breathed = 2 * 0.82 / 86400, volume = TestSystems.Cabin().CabinVolume;
            double perPascal = 0.0319988 * volume / (8.314462618 * 295.0);
            double At(double pascals) => (21000 - pascals) * perPascal / breathed;
            rig.Sim.Systems.Advance(v, t0, 86400.0);
            Assert.That(breathed / perPascal * 3600 / 1000, Is.EqualTo(0.65473 * 8 / volume).Within(1e-5 * 0.65473 * 8 / volume), "review: 0.65473 kPa/h × 8/V");
            VehicleSystemEvent low = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.CabinOxygenLow);
            VehicleSystemEvent lost = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.CrewLost);
            Assert.That(low.Time - t0, Is.EqualTo(At(15000)).Within(1e-9 * At(15000)), "impaired at 15 kPa");
            Assert.That(lost.Time - t0, Is.EqualTo(At(10000)).Within(1e-9 * At(10000)), "lost at 10 kPa");
            Assert.That((lost.Time - t0) / 3600, Is.EqualTo(6.3003).Within(5e-5), "review: 6.3003 h at 3 m³");
            Assert.That(lost.Cause, Is.EqualTo((int)CrewLossCause.Hypoxia));
        }

        /// <summary>Without water (none aboard) the crew is impaired after a day and lost after three (brief §2; 1e-9 relative).</summary>
        [Test]
        public void Without_water_the_crew_is_lost_after_three_days()
        {
            var rig = new SystemsRig(
                new CommandModuleDefinition(Vector3d.Zero, 2, 20),
                TestSystems.Cabin(),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Oxygen, Plenty, SupplyOrder.Primary),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Food, Plenty, SupplyOrder.Primary),
                new ConsumableStoreModuleDefinition(LifeSupportResources.LithiumHydroxide, Plenty, SupplyOrder.Primary));
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            double t0 = rig.Sim.Universe.Time;
            rig.Sim.Systems.Advance(v, t0, 4 * 86400.0);
            VehicleSystemEvent impaired = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.CrewImpaired);
            VehicleSystemEvent lost = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.CrewLost);
            Assert.That(impaired.Time - t0, Is.EqualTo(86400.0).Within(1e-9 * 86400), "impaired after a day dry");
            Assert.That(lost.Time - t0, Is.EqualTo(3 * 86400.0).Within(1e-9 * 3 * 86400), "lost after three days dry");
            Assert.That(lost.Cause, Is.EqualTo((int)CrewLossCause.Dehydration));
        }
    }
}

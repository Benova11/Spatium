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
        /// Brief §9: with CO₂ removal stopped (no LiOH) the cabin's CO₂ rises from 0.4 to 8.0 kPa in Δp·V·M/(R·T·ṁ) = 12.59 h (V 8 m³, 295 K,
        /// 2 crew × 1.04 kg/d; 1e-9 relative), passing 1 / 2 / 4 kPa at 1.0 / 2.6 / 6.0 h (brief §2); the crew is then lost.
        /// </summary>
        [Test]
        public void Without_removal_the_carbon_dioxide_clock_runs_to_incapacitation()
        {
            SystemsRig rig = Cabin(Plenty, 0, 0);
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            double t0 = rig.Sim.Universe.Time, produced = 2 * 1.04 / 86400;
            double perPascal = PhysicalConstants.CarbonDioxideMolarMass * 8.0 / (PhysicalConstants.GasConstant * 295.0);
            rig.Sim.Systems.Advance(v, t0, 86400.0);
            VehicleSystemEvent lost = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.CrewLost);
            Assert.That(lost.Time - t0, Is.EqualTo((8000 - 400) * perPascal / produced).Within(1e-9).Percent);
            Assert.That((lost.Time - t0) / 3600, Is.EqualTo(12.59).Within(0.005), "brief: 12.59 h");
            Assert.That(lost.Cause, Is.EqualTo((int)CrewLossCause.CarbonDioxide));
            var levels = rig.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.CarbonDioxideLevel);
            Assert.That(levels.Count, Is.EqualTo(3));
            Assert.That((levels[0].Time - t0) / 3600, Is.EqualTo(1.0).Within(0.05), "1 kPa");
            Assert.That((levels[1].Time - t0) / 3600, Is.EqualTo(2.6).Within(0.06), "2 kPa (the brief's 2.6 h is 1.6 kPa / 0.604 kPa/h = 2.65 h, rounded down)");
            Assert.That((levels[2].Time - t0) / 3600, Is.EqualTo(6.0).Within(0.05), "4 kPa");
            Assert.That(rig.Module<CabinModuleState>(v).Condition, Is.EqualTo(CrewCondition.Lost));
        }
    }
}

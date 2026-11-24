using System.Collections.Generic;
using Spatium.Core.LifeSupport;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The M6 living-vehicle data as the content builders author it (M6 brief §1–§5 and the producer's data decisions), copied for the
    /// headless loop: <b>the home of these numbers is <c>EditorTools/Content/LunarCatalogueBuilder</c></b> (and <c>VehicleContentBuilder</c>
    /// for the LV-1 upper-stage tank); the Unity-side asset-mirror tests catch drift.
    /// </summary>
    public static class TestSystems
    {
        public static readonly ResourceId Mmh = new ResourceId("mmh"), Nto = new ResourceId("nto");

        /// <summary>MMH/NTO at O/F 1.65 by mass: the shares.</summary>
        public const double NtoShare = 1.65 / 2.65, MmhShare = 1.0 / 2.65;

        /// <summary>RCS I_sp steady 285 s, pulsed 200 s, minimum pulse 30 ms (brief §5).</summary>
        public const double RcsIsp = 285, RcsPulsedIsp = 200, RcsMinimumPulse = 0.030, RcsThrust = 220;

        /// <summary>RCS propellant loads, kg (brief §5; producer: S2 300, S3 150; RM §9: service 400, capsule 60).</summary>
        public const double S2Rcs = 300, S3Rcs = 150, ServiceRcs = 400, CapsuleRcs = 60;

        /// <summary>Consumables, kg (RM §4.5, brief §2 Rec.: LiOH 42 + 3.2).</summary>
        public const double ServiceOxygen = 22, ServiceWater = 72, ServiceFood = 44, ServiceLiOH = 42, CapsuleOxygen = 5, CapsuleWater = 10, CapsuleLiOH = 3.2;

        /// <summary>Batteries, J (RM §9: service 6 kWh, capsule 4.5 kWh) and their charge limits, W (brief §1: 5 kW, 3 kW).</summary>
        public const double ServiceBattery = 6 * 3.6e6, CapsuleBattery = 4.5 * 3.6e6, ServiceBatteryPower = 5000, CapsuleBatteryPower = 3000;

        /// <summary>The capsule's twelve 220 N thrusters as three blocks on a ring of 0.9 m at +0.5 m on its axis (part frame).</summary>
        public const double CapsuleRingRadius = 0.9, CapsuleRingHeight = 0.5;

        public static RcsPropulsion Propulsion(SupplyOrder order) =>
            new RcsPropulsion(RcsIsp, RcsPulsedIsp, RcsMinimumPulse, new[] { new PropellantRatio(Mmh, MmhShare), new PropellantRatio(Nto, NtoShare) }, order);

        /// <summary>The MMH and NTO tanks of a host holding <paramref name="kg"/> (unpressurised for the structure: small, self-pressurised).</summary>
        public static IPartModuleDefinition[] RcsTanks(double kg) => new IPartModuleDefinition[]
        {
            new TankModuleDefinition(Mmh, kg * MmhShare, 0), new TankModuleDefinition(Nto, kg * NtoShare, 0),
        };

        /// <summary>The capsule's cabin (brief §2: 3 m³ free volume (S6 review W2), 295 K, BVAD per crew-day 0.84 O₂ supply / 0.82 metabolic, 1.04 CO₂, 3.0 water, 1.8 food; LiOH 1.6/1.04).</summary>
        public static LifeSupportModuleDefinition Cabin() =>
            new LifeSupportModuleDefinition(3.0, 295.0, 0.84 / 86400, 0.82 / 86400, 1.04 / 86400, 3.0 / 86400, 1.8 / 86400, 1.6 / 1.04, 2 * 1.04 / 86400);

        /// <summary>S-band omni (0 dBi, all round) of <paramref name="watts"/> RF.</summary>
        public static AntennaModuleDefinition Omni(double watts) => new AntennaModuleDefinition(2.2e9, watts, 0, 0, System.Math.PI, Vector3d.UnitX, 0, 0);

        /// <summary>The high-gain antenna: 0.9 m dish, η 0.55, 20 W, hemispheric field of regard about the part's +X, 30 s deploy, 1 g limit.</summary>
        public static AntennaModuleDefinition HighGain() =>
            new AntennaModuleDefinition(2.2e9, 20, 0.9, 0.55, 0.5 * System.Math.PI, Vector3d.UnitX, 30, 1.0 * PhysicalConstants.StandardGravity);

        /// <summary>The solar wing: 6.0 m², 0.255, boom along the part's +X, 30 s deploy, 0.5 g limit.</summary>
        public static SolarPanelModuleDefinition Wing() => new SolarPanelModuleDefinition(6.0, 0.255, Vector3d.UnitX, 30, 0.5 * PhysicalConstants.StandardGravity);

        public static ElectricalLoadModuleDefinition Loads(params LoadEntry[] entries) => new ElectricalLoadModuleDefinition(entries);

        /// <summary>The capsule's load table (brief §1).</summary>
        public static ElectricalLoadModuleDefinition CapsuleLoads() => Loads(
            new LoadEntry(450, LoadCondition.Always, LoadPhase.Flight), new LoadEntry(150, LoadCondition.Always, LoadPhase.Recovered),
            new LoadEntry(250, LoadCondition.Crewed, LoadPhase.Flight), new LoadEntry(100, LoadCondition.Crewed, LoadPhase.Recovered),
            new LoadEntry(200, LoadCondition.Always, LoadPhase.Flight), new LoadEntry(200, LoadCondition.Entry, LoadPhase.Flight),
            new LoadEntry(140, LoadCondition.Always, LoadPhase.Recovered), new LoadEntry(60, LoadCondition.Always, LoadPhase.Any));

        /// <summary>The capsule's modules beyond its command module and parachutes.</summary>
        public static IEnumerable<IPartModuleDefinition> CapsuleSystems()
        {
            yield return new AttitudeThrusterModuleDefinition(3, RcsThrust, CapsuleRingRadius, CapsuleRingHeight, Propulsion(SupplyOrder.Reserve));
            foreach (IPartModuleDefinition tank in RcsTanks(CapsuleRcs))
            {
                yield return tank;
            }

            yield return new ConsumableStoreModuleDefinition(LifeSupportResources.Oxygen, CapsuleOxygen, SupplyOrder.Reserve);
            yield return new ConsumableStoreModuleDefinition(LifeSupportResources.Water, CapsuleWater, SupplyOrder.Reserve);
            yield return new ConsumableStoreModuleDefinition(LifeSupportResources.LithiumHydroxide, CapsuleLiOH, SupplyOrder.Reserve);
            yield return new BatteryModuleDefinition(CapsuleBattery, CapsuleBatteryPower);
            yield return Cabin();
            yield return CapsuleLoads();
            yield return Omni(5);
        }

        /// <summary>The service stage's modules beyond its methalox (the RCS host for its quads).</summary>
        public static IEnumerable<IPartModuleDefinition> ServiceSystems()
        {
            foreach (IPartModuleDefinition tank in RcsTanks(ServiceRcs))
            {
                yield return tank;
            }

            yield return new ConsumableStoreModuleDefinition(LifeSupportResources.Oxygen, ServiceOxygen, SupplyOrder.Primary);
            yield return new ConsumableStoreModuleDefinition(LifeSupportResources.Water, ServiceWater, SupplyOrder.Primary);
            yield return new ConsumableStoreModuleDefinition(LifeSupportResources.Food, ServiceFood, SupplyOrder.Primary);
            yield return new ConsumableStoreModuleDefinition(LifeSupportResources.LithiumHydroxide, ServiceLiOH, SupplyOrder.Primary);
            yield return new BatteryModuleDefinition(ServiceBattery, ServiceBatteryPower);
            yield return Loads(new LoadEntry(150, LoadCondition.Always, LoadPhase.Any), new LoadEntry(290, LoadCondition.Always, LoadPhase.Any));
            yield return Omni(20);
        }
    }
}

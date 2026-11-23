using System.Collections.Generic;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Vehicles.Data;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The living vehicle's data (M6 brief §1–§5; producer data decisions, Sprint 6 board): <b>the home of these numbers</b> — the parts' RCS
    /// propellant and thrusters, consumables, batteries, cabin, load tables, wings and antennas. The test mirror <c>TestSystems</c> copies them.
    /// </summary>
    static class LivingVehicleContent
    {
        /// <summary>MMH/NTO at O/F 1.65 by mass.</summary>
        public const double NtoShare = 1.65 / 2.65, MmhShare = 1.0 / 2.65;

        /// <summary>RCS loads, kg: S2 300 and S3 150 (producer), service 400 and capsule 60 (RM §9, now tanks instead of dry mass).</summary>
        public const double S2Rcs = 300, S3Rcs = 150, ServiceRcs = 400, CapsuleRcs = 60;

        /// <summary>The capsule's 3.2 kg and the service's 4 kg of LiOH the brief adds (§2 Rec.: 42 + 3.2), kg — in their dry mass.</summary>
        public const double CapsuleLiOH = 3.2, ServiceLiOH = 42, ServiceLiOHAdded = ServiceLiOH - 38;

        /// <summary>The capsule's twelve 220 N thrusters as three blocks on a ring of 0.9 m at +0.5 m on its axis.</summary>
        public const double CapsuleRingRadius = 0.9, CapsuleRingHeight = 0.5;

        public static List<PartModuleData> RcsTanks(double kg) => new List<PartModuleData>
        {
            new TankModuleData { resource = "mmh", capacity = kg * MmhShare, ullagePressure = 0 },
            new TankModuleData { resource = "nto", capacity = kg * NtoShare, ullagePressure = 0 },
        };

        public static AttitudeThrusterModuleData Thrusters(int blocks, double thrust, double radius, double height, SupplyOrder supply) => new AttitudeThrusterModuleData
        {
            blocks = blocks, thrustPerNozzle = thrust, ringRadius = radius, ringHeight = height, isp = 285, pulsedIsp = 200, minimumPulse = 0.030, supply = supply,
            propellants = new List<PropellantRatioData>
            {
                new PropellantRatioData { resource = "mmh", massFraction = MmhShare }, new PropellantRatioData { resource = "nto", massFraction = NtoShare },
            },
        };

        static LoadEntryData Load(double watts, LoadCondition condition, LoadPhase phase) => new LoadEntryData { watts = watts, condition = condition, phase = phase };

        /// <summary>The capsule's systems (brief §1 load table, §2, §3): sealed RCS, reserves, 4.5 kWh, cabin, loads, 5 W omni.</summary>
        public static IEnumerable<PartModuleData> Capsule()
        {
            yield return Thrusters(3, 220, CapsuleRingRadius, CapsuleRingHeight, SupplyOrder.Reserve);
            foreach (PartModuleData tank in RcsTanks(CapsuleRcs))
            {
                yield return tank;
            }

            yield return new ConsumableStoreModuleData { resource = "oxygen", capacity = 5, supply = SupplyOrder.Reserve };
            yield return new ConsumableStoreModuleData { resource = "water", capacity = 10, supply = SupplyOrder.Reserve };
            yield return new ConsumableStoreModuleData { resource = "lioh", capacity = CapsuleLiOH, supply = SupplyOrder.Reserve };
            yield return new BatteryModuleData { capacityKilowattHours = 4.5, maxPower = 3000 };
            // Free cabin volume, m³: the capsule's whole outer frustum (2.5 m base, 1.25 m top, 2.4 m long) is 6.87 m³ (S6 astrodynamics review W2).
            yield return new LifeSupportModuleData { cabinVolume = 3.0 };
            yield return new ElectricalLoadModuleData
            {
                loads = new List<LoadEntryData>
                {
                    Load(450, LoadCondition.Always, LoadPhase.Flight), Load(150, LoadCondition.Always, LoadPhase.Recovered),
                    Load(250, LoadCondition.Crewed, LoadPhase.Flight), Load(100, LoadCondition.Crewed, LoadPhase.Recovered),
                    Load(200, LoadCondition.Always, LoadPhase.Flight), Load(200, LoadCondition.Entry, LoadPhase.Flight),
                    Load(140, LoadCondition.Always, LoadPhase.Recovered), Load(60, LoadCondition.Always, LoadPhase.Any),
                },
            };
            yield return new AntennaModuleData { transmitPower = 5 };
        }

        /// <summary>The service stage's systems: the quads' MMH/NTO, the primary consumables, 6 kWh, its loads and a 20 W omni.</summary>
        public static IEnumerable<PartModuleData> Service()
        {
            foreach (PartModuleData tank in RcsTanks(ServiceRcs))
            {
                yield return tank;
            }

            yield return new ConsumableStoreModuleData { resource = "oxygen", capacity = 22 };
            yield return new ConsumableStoreModuleData { resource = "water", capacity = 72 };
            yield return new ConsumableStoreModuleData { resource = "food", capacity = 44 };
            yield return new ConsumableStoreModuleData { resource = "lioh", capacity = ServiceLiOH };
            yield return new BatteryModuleData { capacityKilowattHours = 6, maxPower = 5000 };
            yield return new ElectricalLoadModuleData { loads = new List<LoadEntryData> { Load(150, LoadCondition.Always, LoadPhase.Any), Load(290, LoadCondition.Always, LoadPhase.Any) } };
            yield return new AntennaModuleData { transmitPower = 20 };
        }

        public static ElectricalLoadModuleData LanderLoads() => new ElectricalLoadModuleData
        {
            loads = new List<LoadEntryData> { Load(80, LoadCondition.Always, LoadPhase.Any), Load(150, LoadCondition.Descent, LoadPhase.Any), Load(200, LoadCondition.Surface, LoadPhase.Any) },
        };

        public static ElectricalLoadModuleData EngineLoads() => new ElectricalLoadModuleData { loads = new List<LoadEntryData> { Load(800, LoadCondition.Firing, LoadPhase.Any) } };

        public static SolarPanelModuleData Wing() => new SolarPanelModuleData { area = 6.0, efficiency = 0.255, boomX = 1, deployTime = 30, loadLimitG = 0.5 };

        public static AntennaModuleData HighGain() => new AntennaModuleData
        {
            transmitPower = 20, apertureDiameter = 0.9, apertureEfficiency = 0.55, fieldOfRegardDegrees = 90, normalX = 1, deployTime = 30, loadLimitG = 1.0,
        };

        public static ElectricalLoadModuleData HighGainLoads() => new ElectricalLoadModuleData { loads = new List<LoadEntryData> { Load(120, LoadCondition.Deployed, LoadPhase.Any) } };
    }
}

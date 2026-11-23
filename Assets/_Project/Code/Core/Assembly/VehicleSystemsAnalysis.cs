using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Comms;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The hall's systems analysis of a design (UX living-vehicle §8; the vehicle as its blueprint, for a mission target).</summary>
    public interface IVehicleSystemsAnalysis
    {
        SystemsAnalysis Analyse(VehicleBlueprint blueprint, MissionTargetDefinition target);
    }

    /// <summary>
    /// The reference <see cref="IVehicleSystemsAnalysis"/>, from the parts' data alone (full stores, the brief's closed forms): wings square to the
    /// Sun at 1 AU; the cruise load (every Always, Crewed and Deployed entry in flight); the longest shadow at β 0 by Wertz's eclipse fraction;
    /// the generation that balances it, P_L·(1 + t_e/(t_s·η_c·η_d)); the bank stowed from lift-off (no Deployed loads); the capsule (the parts with a
    /// cabin) alone from the separation lead through the entry and the recovery wait; the pools at the BVAD rates for the crew; the RCS hosts; the
    /// best link at the target's farthest range to the best station.
    /// </summary>
    public sealed class VehicleSystemsAnalysis : IVehicleSystemsAnalysis
    {
        /// <summary>The endurance margin over a target's duration under which the hall advises (UX §8.2, §20.4: 30 %).</summary>
        public const double EnduranceMargin = 0.30;

        readonly IPartCatalog _parts;
        readonly IBodyCatalog _bodies;
        readonly PowerSettings _power;
        readonly CommsSettings _comms;

        public VehicleSystemsAnalysis(IPartCatalog parts, IBodyCatalog bodies, PowerSettings power, CommsSettings comms)
        {
            _parts = parts;
            _bodies = bodies;
            _power = power;
            _comms = comms;
        }

        public SystemsAnalysis Analyse(VehicleBlueprint blueprint, MissionTargetDefinition target)
        {
            var a = new SystemsAnalysis();
            if (blueprint == null || blueprint.Parts.Count == 0)
            {
                return a;
            }

            MissionTimeline timeline = target?.Timeline ?? MissionTimeline.None;
            double stowedLoad = 0, deployedLoad = 0, surfaceLoad = 0, capsuleCapacity = 0, capsuleFlight = 0, capsuleEntry = 0, capsuleRecovered = 0;
            LifeSupportModuleDefinition cabin = null;
            double oxygen = 0, water = 0, food = 0, lioh = 0;
            foreach (PartPlacement placement in blueprint.Parts)
            {
                var modules = _parts.Get(placement.PartId).Modules;
                bool cabinPart = Has<LifeSupportModuleDefinition>(modules);
                foreach (IPartModuleDefinition module in modules)
                {
                    switch (module)
                    {
                        case CommandModuleDefinition command:
                            a.Crew += command.CrewSeats;
                            break;
                        case LifeSupportModuleDefinition l:
                            cabin = cabin ?? l;
                            break;
                        case SolarPanelModuleDefinition wing:
                            a.WingsRated += wing.Output(_power.SolarConstant, 1);
                            break;
                        case BatteryModuleDefinition battery:
                            a.BatteryCapacity += battery.Capacity;
                            capsuleCapacity += cabinPart ? battery.Capacity : 0;
                            break;
                        case AntennaModuleDefinition antenna:
                            a.Omnis += antenna.ApertureDiameter > 0 ? 0 : 1;
                            a.Dishes += antenna.ApertureDiameter > 0 ? 1 : 0;
                            break;
                        case ConsumableStoreModuleDefinition store:
                            oxygen += store.Resource == LifeSupportResources.Oxygen ? store.Capacity : 0;
                            water += store.Resource == LifeSupportResources.Water ? store.Capacity : 0;
                            food += store.Resource == LifeSupportResources.Food ? store.Capacity : 0;
                            lioh += store.Resource == LifeSupportResources.LithiumHydroxide ? store.Capacity : 0;
                            break;
                        case ElectricalLoadModuleDefinition loads:
                            foreach (LoadEntry entry in loads.Entries)
                            {
                                bool flight = entry.Phase != LoadPhase.Recovered, always = entry.Condition == LoadCondition.Always || entry.Condition == LoadCondition.Crewed;
                                stowedLoad += flight && always ? entry.Watts : 0;
                                deployedLoad += flight && entry.Condition == LoadCondition.Deployed ? entry.Watts : 0;
                                surfaceLoad += flight && entry.Condition == LoadCondition.Surface ? entry.Watts : 0;
                                capsuleFlight += cabinPart && flight && always ? entry.Watts : 0;
                                capsuleEntry += cabinPart && flight && entry.Condition == LoadCondition.Entry ? entry.Watts : 0;
                                capsuleRecovered += cabinPart && entry.Phase != LoadPhase.Flight && always ? entry.Watts : 0;
                            }

                            break;
                    }
                }
            }

            Power(a, timeline, stowedLoad, stowedLoad + deployedLoad);
            Surface(a, timeline, stowedLoad + deployedLoad + surfaceLoad);
            Capsule(a, timeline, capsuleCapacity, capsuleFlight, capsuleEntry, capsuleRecovered);
            Life(a, cabin, oxygen, water, food, lioh);
            Rcs(a, blueprint);
            a.FarthestTier = Tier(blueprint, timeline.FarthestRange);
            Checks(a, timeline);
            return a;
        }

        void Power(SystemsAnalysis a, MissionTimeline timeline, double stowedLoad, double cruise)
        {
            a.CruiseLoad = cruise;
            double usable = (1 - _power.Floor) * a.BatteryCapacity;
            a.BatteryAlone = cruise > 0 ? usable * _power.DischargeEfficiency / cruise : double.PositiveInfinity;
            if (!timeline.ShadowBody.IsNone && _bodies.Contains(timeline.ShadowBody))
            {
                CelestialBodyDefinition body = _bodies.Get(timeline.ShadowBody);
                double h = timeline.ShadowAltitude, r = body.Radius + h, period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / body.GravitationalParameter);
                double eclipse = System.Math.Acos(System.Math.Sqrt(h * h + 2 * body.Radius * h) / r) / System.Math.PI * period;
                a.LongestShadow = eclipse;
                a.LongestShadowDrain = cruise * eclipse / _power.DischargeEfficiency;
                a.WorstOrbitGeneration = cruise * (1 + eclipse / ((period - eclipse) * _power.ChargeEfficiency * _power.DischargeEfficiency));
            }

            a.LowestStowedToTli = a.BatteryCapacity > 0 ? 1 - stowedLoad * timeline.StowedFromLiftOff / _power.DischargeEfficiency / a.BatteryCapacity : 1;
        }

        void Surface(SystemsAnalysis a, MissionTimeline timeline, double load)
        {
            if (!(timeline.SurfaceStay > 0))
            {
                return;
            }

            a.SurfaceLoad = load;
            a.SurfaceWorstGeneration = a.WingsRated * System.Math.Sin(timeline.SurfaceSunElevation);
            a.SurfaceBestGeneration = a.WingsRated;
            double deficit = load - a.SurfaceWorstGeneration;
            a.SurfaceEnduranceWorstHeading = deficit > 0 ? (1 - _power.Floor) * a.BatteryCapacity * _power.DischargeEfficiency / deficit : double.PositiveInfinity;
        }

        void Capsule(SystemsAnalysis a, MissionTimeline timeline, double capacity, double flight, double entry, double recovered)
        {
            if (!(capacity > 0) || timeline.RecoveryWait <= 0)
            {
                return;
            }

            double used = flight * (timeline.SeparationLead + timeline.EntryDuration) + entry * timeline.EntryDuration + recovered * timeline.RecoveryWait;
            a.CapsuleAfterRecovery = 1 - used / _power.DischargeEfficiency / capacity;
        }

        static void Life(SystemsAnalysis a, LifeSupportModuleDefinition cabin, double oxygen, double water, double food, double lioh)
        {
            if (cabin == null || a.Crew <= 0)
            {
                return;
            }

            double day = 86400.0 * a.Crew;
            a.OxygenDays = Days(oxygen, cabin.OxygenSupplyRate * day);
            a.WaterDays = Days(water, cabin.WaterRate * day);
            a.FoodDays = Days(food, cabin.FoodRate * day);
            a.LithiumHydroxideDays = Days(lioh, cabin.CarbonDioxideRate * cabin.LithiumHydroxidePerCarbonDioxide * day);
            double[] days = { a.OxygenDays, a.WaterDays, a.LithiumHydroxideDays };
            for (int i = 0; i < days.Length; i++)
            {
                if (days[i] < a.EnduranceDays)
                {
                    a.EnduranceDays = days[i];
                    a.FirstPool = i;
                }
            }
        }

        static double Days(double amount, double perDay) => perDay > 0 ? amount / perDay : double.PositiveInfinity;

        void Rcs(SystemsAnalysis a, VehicleBlueprint blueprint)
        {
            foreach (PartPlacement placement in blueprint.Parts)
            {
                foreach (IPartModuleDefinition module in _parts.Get(placement.PartId).Modules)
                {
                    if (!(module is AttitudeThrusterModuleDefinition thrusters) || thrusters.Propulsion.IsFree)
                    {
                        continue;
                    }

                    PartPlacement host = Holds(placement, thrusters.Propulsion) ? placement : Parent(blueprint, placement);
                    double kg = host != null && Holds(host, thrusters.Propulsion) ? Load(host, thrusters.Propulsion) : 0;
                    if (!(kg > 0))
                    {
                        a.Checks.Add(new SystemsCheck(SystemsCheckKind.ThrustersWithoutPropellant, 0, double.NaN, placement.InstanceId));
                    }
                    else if (!a.RcsHosts.Exists(h => h.PartInstanceId == host.InstanceId))
                    {
                        a.RcsHosts.Add(new RcsHostLoad(host.InstanceId, kg));
                    }
                }
            }
        }

        LinkTier Tier(VehicleBlueprint blueprint, double range)
        {
            if (!(range > 0))
            {
                return LinkTier.None;
            }

            double station = 0;
            foreach (CelestialBodyDefinition body in _bodies.Bodies)
            {
                foreach (GroundStationDefinition s in body.GroundStations)
                {
                    station = System.Math.Max(station, s.ApertureDiameter * System.Math.Sqrt(System.Math.Max(0, s.ApertureEfficiency)));
                }
            }

            double best = double.NegativeInfinity;
            foreach (PartPlacement placement in blueprint.Parts)
            {
                foreach (IPartModuleDefinition module in _parts.Get(placement.PartId).Modules)
                {
                    if (module is AntennaModuleDefinition antenna && station > 0)
                    {
                        double receive = LinkBudget.ApertureGain(station, 1.0, antenna.Frequency);
                        best = System.Math.Max(best, LinkBudget.CarrierToNoise(antenna.TransmitPower, antenna.Gain, receive, LinkBudget.FreeSpaceLoss(range, antenna.Frequency),
                            _comms.LossDecibels, _comms.SystemNoiseTemperature));
                    }
                }
            }

            return _comms.DataRate(best) >= _comms.HighRate ? LinkTier.High : best >= _comms.LowCarrierToNoise ? LinkTier.Low : LinkTier.None;
        }

        void Checks(SystemsAnalysis a, MissionTimeline timeline)
        {
            double duration = timeline.Duration / 86400;
            if (timeline.HasDuration && a.Crew > 0 && a.EnduranceDays < duration)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.EnduranceShort, a.EnduranceDays, duration));
            }
            else if (timeline.HasDuration && a.Crew > 0 && a.EnduranceDays < duration * (1 + EnduranceMargin))
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.EnduranceMarginLow, a.EnduranceDays - duration, duration));
            }

            if (a.WingsRated > 0 && a.WingsRated < a.WorstOrbitGeneration)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.GenerationShort, a.WingsRated, a.WorstOrbitGeneration));
            }

            if (a.WingsRated <= 0 && a.BatteryCapacity > 0 && timeline.HasDuration && timeline.Duration > a.BatteryAlone)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.NoGeneration, a.BatteryAlone, timeline.Duration));
            }

            double usable = (1 - _power.Floor) * a.BatteryCapacity;
            if (a.BatteryCapacity > 0 && a.LongestShadowDrain > usable)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.ShadowExceedsBattery, a.LongestShadowDrain, usable));
            }

            if (a.BatteryCapacity > 0 && a.LowestStowedToTli < _power.Restart)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.StowedToTliLow, a.LowestStowedToTli));
            }

            if (timeline.SurfaceStay > 0 && a.SurfaceEnduranceWorstHeading < timeline.SurfaceStay)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.SurfaceStayShort, a.SurfaceEnduranceWorstHeading, timeline.SurfaceStay));
            }

            if (a.CapsuleAfterRecovery < _power.Floor)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.CapsuleShortOfRecovery, a.CapsuleAfterRecovery));
            }

            if (a.Crew > 0 && a.Omnis + a.Dishes == 0)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.CrewedNoTransceiver, 0));
            }
            else if (a.Crew == 0 && timeline.FarthestRange > 0 && a.FarthestTier == LinkTier.None)
            {
                a.Checks.Add(new SystemsCheck(SystemsCheckKind.UncrewedNoLink, timeline.FarthestRange));
            }
        }

        bool Holds(PartPlacement part, RcsPropulsion propulsion)
        {
            foreach (IPartModuleDefinition module in _parts.Get(part.PartId).Modules)
            {
                if (module is TankModuleDefinition tank && propulsion.Ratios.Count > 0 && tank.Resource == propulsion.Ratios[0].Resource)
                {
                    return true;
                }
            }

            return false;
        }

        double Load(PartPlacement part, RcsPropulsion propulsion)
        {
            double kg = 0;
            foreach (IPartModuleDefinition module in _parts.Get(part.PartId).Modules)
            {
                foreach (PropellantRatio ratio in propulsion.Ratios)
                {
                    kg += module is TankModuleDefinition tank && tank.Resource == ratio.Resource ? tank.Capacity : 0;
                }
            }

            return kg;
        }

        static PartPlacement Parent(VehicleBlueprint blueprint, PartPlacement part)
        {
            foreach (PartPlacement p in blueprint.Parts)
            {
                if (p.InstanceId == part.ParentInstanceId)
                {
                    return p;
                }
            }

            return null;
        }

        static bool Has<T>(IReadOnlyList<IPartModuleDefinition> modules)
        {
            foreach (IPartModuleDefinition m in modules)
            {
                if (m is T)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

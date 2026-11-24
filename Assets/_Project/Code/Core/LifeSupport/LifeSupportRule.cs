using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.LifeSupport
{
    /// <summary>
    /// Life support as a closed form (M6 brief §2: every pool linear, exact across warp): over a segment the rates of
    /// <see cref="LifeSupportModel.Rates"/> hold; the segment ends where a store (primary, then the reserve) empties, the cabin's CO₂ meets
    /// its next warning level, the impairment level, the incapacitation level or the nominal level it is scrubbed down to, the cabin's O₂ meets the impaired or
    /// the incapacitation level, or the time without water reaches a day or three. The crew lost (CO₂ 8 kPa, O₂ 10 kPa, 3 days dry) ends
    /// the mission (<see cref="VehicleSystemEventKind.CrewLost"/>); food has no consequence within a slice mission.
    /// </summary>
    public sealed class LifeSupportRule : IVehicleSystemRule
    {
        readonly LifeSupportModel _model;

        public LifeSupportRule(LifeSupportModel model)
        {
            _model = model;
        }

        public bool ForecastsStops => true;

        LifeSupportSettings Settings => _model.Settings;

        public double NextBreak(in SystemSegment segment, double horizon)
        {
            VehicleState vehicle = segment.Vehicle;
            if (!_model.TryGetCabin(vehicle, out Cabin cabin))
            {
                return double.PositiveInfinity;
            }

            LifeRates r = _model.Rates(vehicle, in cabin);
            LifeSupportModuleDefinition d = cabin.Definition;
            CabinModuleState s = cabin.State;
            double next = double.PositiveInfinity;
            next = System.Math.Min(next, ToEmpty(vehicle, LifeSupportResources.Oxygen, r.OxygenDraw));
            next = System.Math.Min(next, ToEmpty(vehicle, LifeSupportResources.LithiumHydroxide, r.LithiumHydroxideDraw));
            next = System.Math.Min(next, ToEmpty(vehicle, LifeSupportResources.Water, r.WaterDraw));
            next = System.Math.Min(next, ToEmpty(vehicle, LifeSupportResources.Food, r.FoodDraw));
            if (r.CabinOxygen < 0)
            {
                next = System.Math.Min(next, ToLevel(cabin.OxygenMass, LifeSupportModel.OxygenMass(d, Settings.OxygenImpaired), r.CabinOxygen));
                next = System.Math.Min(next, ToLevel(cabin.OxygenMass, LifeSupportModel.OxygenMass(d, Settings.OxygenLost), r.CabinOxygen));
            }

            if (r.CabinCarbonDioxide > 0)
            {
                for (int i = 0; i < Settings.CarbonDioxideWarnings.Count; i++)
                {
                    next = System.Math.Min(next, ToLevel(cabin.CarbonDioxideMass, LifeSupportModel.CarbonDioxideMass(d, Settings.CarbonDioxideWarnings[i]), r.CabinCarbonDioxide));
                }

                next = System.Math.Min(next, ToLevel(cabin.CarbonDioxideMass, LifeSupportModel.CarbonDioxideMass(d, Settings.CarbonDioxideImpaired), r.CabinCarbonDioxide));
                next = System.Math.Min(next, ToLevel(cabin.CarbonDioxideMass, LifeSupportModel.CarbonDioxideMass(d, Settings.CarbonDioxideLost), r.CabinCarbonDioxide));
            }
            else if (r.CabinCarbonDioxide < 0)
            {
                next = System.Math.Min(next, ToLevel(cabin.CarbonDioxideMass, LifeSupportModel.CarbonDioxideMass(d, Settings.NominalCarbonDioxide), r.CabinCarbonDioxide));
            }

            if (Dry(in r, in cabin, vehicle))
            {
                next = System.Math.Min(next, ToLevel(s.DryTime, Settings.WaterImpaired, 1));
                next = System.Math.Min(next, ToLevel(s.DryTime, Settings.WaterLost, 1));
            }

            return next;
        }

        public void Advance(in SystemSegment segment, double dt, ISystemEventLog log)
        {
            VehicleState vehicle = segment.Vehicle;
            if (!_model.TryGetCabin(vehicle, out Cabin cabin))
            {
                return;
            }

            // The cabin is filled at its first advance (here only: reading never writes it).
            LifeSupportModel.Fill(in cabin);
            if (cabin.State.Condition == CrewCondition.Lost)
            {
                return;
            }

            LifeRates r = _model.Rates(vehicle, in cabin);
            CabinModuleState s = cabin.State;
            LifeSupportModuleDefinition d = cabin.Definition;
            double end = segment.Time + dt;
            if (vehicle.Situation == Situation.Prelaunch)
            {
                return;
            }

            int scrubbing = r.Scrubbing ? 1 : 0;
            if (s.Scrubbing == 1 && scrubbing == 0)
            {
                log.Add(new VehicleSystemEvent(segment.Time, vehicle.Id, VehicleSystemEventKind.CarbonDioxideRemovalStopped, 0, vehicle.Systems.BusUp ? 1 : 0));
            }

            s.Scrubbing = scrubbing;
            Consume(vehicle, LifeSupportResources.Oxygen, r.OxygenDraw * dt, VehicleSystemEventKind.OxygenSupplyExhausted, end, log);
            Consume(vehicle, LifeSupportResources.LithiumHydroxide, r.LithiumHydroxideDraw * dt, VehicleSystemEventKind.LithiumHydroxideExhausted, end, log);
            Consume(vehicle, LifeSupportResources.Water, r.WaterDraw * dt, VehicleSystemEventKind.WaterExhausted, end, log);
            Consume(vehicle, LifeSupportResources.Food, r.FoodDraw * dt, VehicleSystemEventKind.FoodExhausted, end, log);
            bool dry = Dry(in r, in cabin, vehicle);

            double co2Before = Snap(LifeSupportModel.CarbonDioxidePressure(d, s.CarbonDioxideMass));
            double o2Before = Snap(LifeSupportModel.OxygenPressure(d, s.OxygenMass));
            double dryBefore = s.DryTime;
            s.OxygenMass = System.Math.Max(0, s.OxygenMass + r.CabinOxygen * dt);
            double nominal = LifeSupportModel.CarbonDioxideMass(d, Settings.NominalCarbonDioxide);
            s.CarbonDioxideMass += r.CabinCarbonDioxide * dt;
            if (r.CabinCarbonDioxide < 0 && s.CarbonDioxideMass < nominal * (1 + 1e-9))
            {
                s.CarbonDioxideMass = nominal;
            }

            s.DryTime += dry ? dt : 0;
            double co2 = Snap(LifeSupportModel.CarbonDioxidePressure(d, s.CarbonDioxideMass));
            double o2 = Snap(LifeSupportModel.OxygenPressure(d, s.OxygenMass));
            double dryTime = Snap(s.DryTime);
            s.PeakCarbonDioxidePressure = System.Math.Max(s.PeakCarbonDioxidePressure, co2);
            Report(vehicle, s, co2Before, co2, o2Before, o2, dryBefore, dryTime, end, log);
        }

        void Report(VehicleState vehicle, CabinModuleState s, double co2Before, double co2, double o2Before, double o2, double dryBefore, double dry, double end,
            ISystemEventLog log)
        {
            for (int i = 0; i < Settings.CarbonDioxideWarnings.Count; i++)
            {
                double level = Settings.CarbonDioxideWarnings[i];
                if (co2Before < level && co2 >= level)
                {
                    log.Add(new VehicleSystemEvent(end, vehicle.Id, VehicleSystemEventKind.CarbonDioxideLevel, level));
                }
            }

            if (o2Before > Settings.OxygenImpaired && o2 <= Settings.OxygenImpaired)
            {
                log.Add(new VehicleSystemEvent(end, vehicle.Id, VehicleSystemEventKind.CabinOxygenLow, Settings.OxygenImpaired));
            }

            CrewLossCause lost = co2 >= Settings.CarbonDioxideLost ? CrewLossCause.CarbonDioxide
                : o2 <= Settings.OxygenLost ? CrewLossCause.Hypoxia
                : dry >= Settings.WaterLost ? CrewLossCause.Dehydration : CrewLossCause.None;
            if (lost != CrewLossCause.None)
            {
                s.Condition = CrewCondition.Lost;
                s.LossCause = lost;
                s.LostAt = end;
                log.Add(new VehicleSystemEvent(end, vehicle.Id, VehicleSystemEventKind.CrewLost, 0, (int)lost));
                return;
            }

            CrewLossCause impaired = co2 >= Settings.CarbonDioxideImpaired ? CrewLossCause.CarbonDioxide
                : o2 <= Settings.OxygenImpaired ? CrewLossCause.Hypoxia
                : dry >= Settings.WaterImpaired ? CrewLossCause.Dehydration : CrewLossCause.None;
            if (impaired != CrewLossCause.None && s.Condition == CrewCondition.Nominal)
            {
                s.Condition = CrewCondition.Impaired;
                log.Add(new VehicleSystemEvent(end, vehicle.Id, VehicleSystemEventKind.CrewImpaired, 0, (int)impaired));
            }
            else if (impaired == CrewLossCause.None && s.Condition == CrewCondition.Impaired)
            {
                s.Condition = CrewCondition.Nominal;
            }
        }

        void Consume(VehicleState vehicle, ResourceId resource, double mass, VehicleSystemEventKind exhausted, double end, ISystemEventLog log)
        {
            if (!(mass > 0))
            {
                return;
            }

            _model.Pools(vehicle, resource, out double primary, out double reserve);
            _model.Draw(vehicle, resource, mass);
            _model.Pools(vehicle, resource, out double primaryAfter, out double reserveAfter);
            if (primary > 0 && primaryAfter <= 0 && reserveAfter > 0)
            {
                log.Add(new VehicleSystemEvent(end, vehicle.Id, VehicleSystemEventKind.ReserveOpened, reserveAfter));
            }

            if (primary + reserve > 0 && primaryAfter + reserveAfter <= 0)
            {
                log.Add(new VehicleSystemEvent(end, vehicle.Id, exhausted));
            }
        }

        double ToEmpty(VehicleState vehicle, ResourceId resource, double rate)
        {
            if (!(rate > 0))
            {
                return double.PositiveInfinity;
            }

            _model.Pools(vehicle, resource, out double primary, out double reserve);
            return (primary > 0 ? primary : reserve) / rate;
        }

        bool Dry(in LifeRates r, in Cabin cabin, VehicleState vehicle) =>
            r.WaterDraw <= 0 && cabin.State.Condition != CrewCondition.Lost && vehicle.Situation != Situation.Prelaunch && cabin.Definition.WaterRate > 0;

        /// <summary>Time for <paramref name="value"/> to reach <paramref name="level"/> at <paramref name="rate"/> (+∞ if never, past or no motion).</summary>
        static double ToLevel(double value, double level, double rate)
        {
            if (rate == 0)
            {
                return double.PositiveInfinity;
            }

            double t = (level - value) / rate;
            return t > 1e-9 ? t : double.PositiveInfinity;
        }

        /// <summary>Rounds a value a hair from a round level onto it (a segment ends exactly at a level).</summary>
        static double Snap(double value)
        {
            double rounded = System.Math.Round(value);
            return System.Math.Abs(value - rounded) < 1e-6 * System.Math.Max(1, System.Math.Abs(value)) ? rounded : value;
        }
    }
}

using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.LifeSupport
{
    /// <summary>One life-support pool as read out (UX living-vehicle §15 <c>life.pools[]</c>): kg in total, in the primary (service) stores and the
    /// reserve (capsule) ones, whether the reserve is still closed, and seconds to empty at today's rate (+∞ when not drawn).</summary>
    public readonly struct PoolReadout
    {
        public PoolReadout(ResourceId resource, double total, double primary, double reserve, bool reserveClosed, double emptyIn)
        {
            Resource = resource;
            Total = total;
            Primary = primary;
            Reserve = reserve;
            ReserveClosed = reserveClosed;
            EmptyIn = emptyIn;
        }

        public ResourceId Resource { get; }
        public double Total { get; }
        public double Primary { get; }
        public double Reserve { get; }
        public bool ReserveClosed { get; }
        public double EmptyIn { get; }
    }

    /// <summary>
    /// The life-support read-out (UX §2.3, §15 <c>life.*</c>): the crew and its condition, the pools (O₂, water, LiOH, food), the cabin's O₂ and CO₂
    /// partial pressures (Pa) and whether CO₂ removal runs, the first of O₂, water and LiOH to run out (food apart: no consequence in a slice
    /// mission) and when, the next consequence ahead (kind, seconds), the CO₂ peak and the loss cause.
    /// </summary>
    public readonly struct LifeSupportReadout
    {
        public LifeSupportReadout(int crew, CrewCondition condition, CrewLossCause cause, IReadOnlyList<PoolReadout> pools, double oxygenPressure, double carbonDioxidePressure,
            bool removal, ResourceId firstEmpty, double firstEmptyIn, double peakCarbonDioxide, double carbonDioxideRate = 0, double oxygenRate = 0,
            double carbonDioxideRise = 0, double oxygenFall = 0)
        {
            CarbonDioxideRate = carbonDioxideRate;
            OxygenRate = oxygenRate;
            CarbonDioxideRise = carbonDioxideRise;
            OxygenFall = oxygenFall;
            Crew = crew;
            Condition = condition;
            Cause = cause;
            Pools = pools;
            OxygenPressure = oxygenPressure;
            CarbonDioxidePressure = carbonDioxidePressure;
            Removal = removal;
            FirstEmpty = firstEmpty;
            FirstEmptyIn = firstEmptyIn;
            PeakCarbonDioxide = peakCarbonDioxide;
        }

        public int Crew { get; }
        public CrewCondition Condition { get; }
        public CrewLossCause Cause { get; }
        public IReadOnlyList<PoolReadout> Pools { get; }
        public double OxygenPressure { get; }
        public double CarbonDioxidePressure { get; }
        public bool Removal { get; }
        public ResourceId FirstEmpty { get; }
        public double FirstEmptyIn { get; }
        public double PeakCarbonDioxide { get; }

        /// <summary>Cabin CO₂ and O₂ partial pressures' rates now, Pa/s (0 while held).</summary>
        public double CarbonDioxideRate { get; }

        public double OxygenRate { get; }

        /// <summary>
        /// The rates that follow a loss (UX §5.3 "CO2 then rises 0.6 kPa an hour", "cabin O2 then falls 0.65 kPa an hour"), Pa/s, ≥ 0: CO₂ with
        /// nothing removing it (the crew's production), O₂ with no supply (the crew's metabolism).
        /// </summary>
        public double CarbonDioxideRise { get; }

        public double OxygenFall { get; }
    }

    /// <summary>The life-support read-outs for the HUD, the map and the cockpit (UX §15).</summary>
    public interface ILifeSupportReadouts
    {
        bool TryGet(VehicleId vehicle, out LifeSupportReadout readout);
    }

    /// <summary>The reference <see cref="ILifeSupportReadouts"/>: the model's pools and rates now (every pool linear, brief §2).</summary>
    public sealed class LifeSupportReadouts : ILifeSupportReadouts
    {
        static readonly ResourceId[] Kinds = { LifeSupportResources.Oxygen, LifeSupportResources.Water, LifeSupportResources.LithiumHydroxide, LifeSupportResources.Food };

        readonly UniverseState _universe;
        readonly LifeSupportModel _model;

        public LifeSupportReadouts(UniverseState universe, LifeSupportModel model)
        {
            _universe = universe;
            _model = model;
        }

        public bool TryGet(VehicleId id, out LifeSupportReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || !_model.TryGetCabin(vehicle, out Cabin cabin))
            {
                return false;
            }

            LifeRates rates = _model.Rates(vehicle, in cabin);
            var pools = new PoolReadout[Kinds.Length];
            ResourceId first = default;
            double firstIn = double.PositiveInfinity;
            for (int k = 0; k < Kinds.Length; k++)
            {
                _model.Pools(vehicle, Kinds[k], out double primary, out double reserve);
                double rate = Rate(in rates, k);
                double emptyIn = rate > 0 ? (primary + reserve) / rate : double.PositiveInfinity;
                pools[k] = new PoolReadout(Kinds[k], primary + reserve, primary, reserve, primary > 0 && reserve > 0, emptyIn);
                if (k < 3 && emptyIn < firstIn)
                {
                    firstIn = emptyIn;
                    first = Kinds[k];
                }
            }

            CabinModuleState s = cabin.State;
            LifeSupportModuleDefinition d = cabin.Definition;
            readout = new LifeSupportReadout(cabin.Crew, s.Condition, s.LossCause, pools, LifeSupportModel.OxygenPressure(d, cabin.OxygenMass),
                LifeSupportModel.CarbonDioxidePressure(d, cabin.CarbonDioxideMass), rates.Scrubbing, first, firstIn, s.PeakCarbonDioxidePressure,
                LifeSupportModel.CarbonDioxidePressure(d, rates.CabinCarbonDioxide), LifeSupportModel.OxygenPressure(d, rates.CabinOxygen),
                LifeSupportModel.CarbonDioxidePressure(d, cabin.Crew * d.CarbonDioxideRate), LifeSupportModel.OxygenPressure(d, cabin.Crew * d.OxygenMetabolicRate));
            return true;
        }

        static double Rate(in LifeRates rates, int kind) =>
            kind == 0 ? rates.OxygenDraw : kind == 1 ? rates.WaterDraw : kind == 2 ? rates.LithiumHydroxideDraw : rates.FoodDraw;
    }
}

using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;

namespace Spatium.Core.LifeSupport
{
    /// <summary>
    /// A vehicle's crew cabin as the life-support model sees it: the cabin's O₂ and CO₂ masses as in force — the state's, or, before the rule
    /// first advanced over the cabin (the state's NaN), the nominal fill (S6 gate-4 N1: reading never writes the state).
    /// </summary>
    public readonly struct Cabin
    {
        public Cabin(int partIndex, LifeSupportModuleDefinition definition, CabinModuleState state, int crew, double oxygenMass, double carbonDioxideMass)
        {
            PartIndex = partIndex;
            Definition = definition;
            State = state;
            Crew = crew;
            OxygenMass = oxygenMass;
            CarbonDioxideMass = carbonDioxideMass;
        }

        public int PartIndex { get; }
        public LifeSupportModuleDefinition Definition { get; }
        public CabinModuleState State { get; }

        /// <summary>The cabin's O₂ mass in force, kg.</summary>
        public double OxygenMass { get; }

        /// <summary>The cabin's CO₂ mass in force, kg.</summary>
        public double CarbonDioxideMass { get; }

        /// <summary>Crew aboard: the seats of the command module on the cabin's part.</summary>
        public int Crew { get; }
    }

    /// <summary>The rates of one segment, kg/s (store draws positive; cabin changes signed).</summary>
    public readonly struct LifeRates
    {
        public LifeRates(double oxygenDraw, double cabinOxygen, double cabinCarbonDioxide, double lithiumHydroxideDraw, double waterDraw, double foodDraw,
            bool scrubbing)
        {
            OxygenDraw = oxygenDraw;
            CabinOxygen = cabinOxygen;
            CabinCarbonDioxide = cabinCarbonDioxide;
            LithiumHydroxideDraw = lithiumHydroxideDraw;
            WaterDraw = waterDraw;
            FoodDraw = foodDraw;
            Scrubbing = scrubbing;
        }

        public double OxygenDraw { get; }
        public double CabinOxygen { get; }
        public double CabinCarbonDioxide { get; }
        public double LithiumHydroxideDraw { get; }
        public double WaterDraw { get; }
        public double FoodDraw { get; }
        public bool Scrubbing { get; }
    }

    /// <summary>
    /// The life-support model (M6 brief §2), one home for the rule, the read-outs and the assembly analysis: finds the cabin and its crew,
    /// sums the stores (primary first, then the reserve that opens by itself), draws from them in that order, converts cabin masses to
    /// partial pressures (ideal gas, p = mRT/(MV)) and gives a segment's linear rates — O₂ from the supply (the cabin held) or, the supply
    /// out, from the cabin at the metabolic rate; CO₂ held at the nominal level by LiOH while the bus is up and LiOH lasts (a raised cabin
    /// scrubbed down at the scrub rate), else rising at the production rate; water and food drawn.
    /// </summary>
    public sealed class LifeSupportModel
    {
        readonly IPartCatalog _parts;
        readonly IVehiclePower _power;
        readonly LifeSupportSettings _settings;

        public LifeSupportModel(IPartCatalog parts, IVehiclePower power, LifeSupportSettings settings)
        {
            _parts = parts;
            _power = power;
            _settings = settings;
        }

        public LifeSupportSettings Settings => _settings;

        /// <summary>The vehicle's (first) cabin with a crew; false when it carries none. Pure: an unfilled cabin reads at the nominal fill.</summary>
        public bool TryGetCabin(VehicleState vehicle, out Cabin cabin)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                LifeSupportModuleDefinition definition = null;
                CabinModuleState state = null;
                int crew = 0;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is LifeSupportModuleDefinition d && part.Modules[m] is CabinModuleState s)
                    {
                        definition = d;
                        state = s;
                    }
                    else if (modules[m] is CommandModuleDefinition command)
                    {
                        crew += command.CrewSeats;
                    }
                }

                if (definition != null && crew > 0)
                {
                    bool unfilled = double.IsNaN(state.OxygenMass) || double.IsNaN(state.CarbonDioxideMass);
                    cabin = new Cabin(i, definition, state, crew, unfilled ? OxygenMass(definition, _settings.NominalOxygen) : state.OxygenMass,
                        unfilled ? CarbonDioxideMass(definition, _settings.NominalCarbonDioxide) : state.CarbonDioxideMass);
                    return true;
                }
            }

            cabin = default;
            return false;
        }

        /// <summary>Fills an unfilled cabin at the nominal partial pressures (the rule's advance only: the one writer).</summary>
        public static void Fill(in Cabin cabin)
        {
            cabin.State.OxygenMass = cabin.OxygenMass;
            cabin.State.CarbonDioxideMass = cabin.CarbonDioxideMass;
        }

        /// <summary>The primary and reserve amounts of <paramref name="resource"/> on the vehicle, kg.</summary>
        public void Pools(VehicleState vehicle, ResourceId resource, out double primary, out double reserve)
        {
            primary = 0;
            reserve = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is ConsumableStoreModuleDefinition store && store.Resource == resource && part.Modules[m] is StoreModuleState state)
                    {
                        if (store.Order == SupplyOrder.Primary)
                        {
                            primary += state.Amount;
                        }
                        else
                        {
                            reserve += state.Amount;
                        }
                    }
                }
            }
        }

        public double Total(VehicleState vehicle, ResourceId resource)
        {
            Pools(vehicle, resource, out double primary, out double reserve);
            return primary + reserve;
        }

        /// <summary>Draws <paramref name="mass"/> kg of <paramref name="resource"/>, primary stores first; returns what was drawn.</summary>
        public double Draw(VehicleState vehicle, ResourceId resource, double mass)
        {
            double left = Take(vehicle, resource, mass, SupplyOrder.Primary);
            left = Take(vehicle, resource, left, SupplyOrder.Reserve);
            return mass - left;
        }

        /// <summary>The segment's rates for <paramref name="cabin"/> on <paramref name="vehicle"/> (zero once the crew is lost or on the pad).</summary>
        public LifeRates Rates(VehicleState vehicle, in Cabin cabin)
        {
            if (cabin.State.Condition == CrewCondition.Lost || vehicle.Situation == Situation.Prelaunch)
            {
                return default;
            }

            LifeSupportModuleDefinition d = cabin.Definition;
            int n = cabin.Crew;
            bool oxygen = Total(vehicle, LifeSupportResources.Oxygen) > 0;
            bool scrubbing = _power.IsPowered(vehicle) && Total(vehicle, LifeSupportResources.LithiumHydroxide) > 0;
            double produced = n * d.CarbonDioxideRate;
            double nominal = CarbonDioxideMass(d, _settings.NominalCarbonDioxide);
            double removed = !scrubbing ? 0 : cabin.CarbonDioxideMass > nominal * (1 + 1e-12) ? n * d.ScrubRate : produced;
            return new LifeRates(oxygen ? n * d.OxygenSupplyRate : 0, oxygen ? 0 : -n * d.OxygenMetabolicRate, produced - removed,
                removed * d.LithiumHydroxidePerCarbonDioxide, Total(vehicle, LifeSupportResources.Water) > 0 ? n * d.WaterRate : 0,
                Total(vehicle, LifeSupportResources.Food) > 0 ? n * d.FoodRate : 0, scrubbing);
        }

        /// <summary>Cabin O₂ partial pressure, Pa.</summary>
        public static double OxygenPressure(LifeSupportModuleDefinition d, double mass) => Pressure(d, mass, PhysicalConstants.OxygenMolarMass);

        /// <summary>Cabin CO₂ partial pressure, Pa.</summary>
        public static double CarbonDioxidePressure(LifeSupportModuleDefinition d, double mass) => Pressure(d, mass, PhysicalConstants.CarbonDioxideMolarMass);

        public static double OxygenMass(LifeSupportModuleDefinition d, double pressure) => pressure * PhysicalConstants.OxygenMolarMass * d.CabinVolume /
                                                                                            (PhysicalConstants.GasConstant * d.CabinTemperature);

        public static double CarbonDioxideMass(LifeSupportModuleDefinition d, double pressure) => pressure * PhysicalConstants.CarbonDioxideMolarMass * d.CabinVolume /
                                                                                                  (PhysicalConstants.GasConstant * d.CabinTemperature);

        static double Pressure(LifeSupportModuleDefinition d, double mass, double molarMass) =>
            mass * PhysicalConstants.GasConstant * d.CabinTemperature / (molarMass * d.CabinVolume);

        double Take(VehicleState vehicle, ResourceId resource, double mass, SupplyOrder order)
        {
            for (int i = 0; i < vehicle.Parts.Count && mass > 0; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count && mass > 0; m++)
                {
                    if (modules[m] is ConsumableStoreModuleDefinition store && store.Resource == resource && store.Order == order &&
                        part.Modules[m] is StoreModuleState state && state.Amount > 0)
                    {
                        double taken = System.Math.Min(state.Amount, mass);
                        state.Amount -= taken;
                        mass -= taken;
                        if (state.Amount < 1e-9)
                        {
                            mass = System.Math.Max(0, mass - state.Amount);
                            state.Amount = 0;
                        }
                    }
                }
            }

            return mass;
        }
    }
}

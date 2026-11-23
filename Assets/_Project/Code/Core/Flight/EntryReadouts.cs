using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IEntryReadouts"/>: the vehicle's <see cref="EntryRecord"/>, its heat shield's module state and ablator
    /// tank, the part nearest its thermal limit, and the bank geometry (<see cref="BankGeometry"/>) of the current lift direction — the
    /// vehicle axis's component across v_rel, as <see cref="EntryAttitude"/> defines it. Allocation-free.
    /// </summary>
    public sealed class EntryReadouts : IEntryReadouts
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IFlightConditions _conditions;

        public EntryReadouts(UniverseState universe, IPartCatalog parts, IFlightConditions conditions)
        {
            _universe = universe;
            _parts = parts;
            _conditions = conditions;
        }

        public bool TryGet(VehicleId id, out EntryReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return false;
            }

            bool hasShield = false;
            double ablator = 0, initial = 0, surface = 0, surfaceLimit = 0, hottest = 0, hottestLimit = 0, ratio = -1;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                HeatShieldModuleDefinition shield = null;
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is HeatShieldModuleDefinition s && part.Modules[m] is HeatShieldModuleState state)
                    {
                        shield = s;
                        hasShield = true;
                        surface = state.SurfaceTemperature;
                        surfaceLimit = s.MaxTemperature;
                    }
                }

                for (int m = 0; shield != null && m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is TankModuleDefinition tank && tank.Resource == shield.Ablator && part.Modules[m] is TankModuleState amount)
                    {
                        ablator += amount.Amount;
                        initial += tank.Capacity;
                    }
                }

                if (shield == null && part.Temperature > 0 && part.Temperature / definition.Thermal.MaxTemperature > ratio)
                {
                    ratio = part.Temperature / definition.Thermal.MaxTemperature;
                    hottest = part.Temperature;
                    hottestLimit = definition.Thermal.MaxTemperature;
                }
            }

            FlightConditions flight = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            double bank = double.NaN, angle = 0, gamma = 0;
            Vector3d lift = Vector3d.Zero;
            if (flight.AirSpeed > 0)
            {
                Vector3d velocity = flight.AirVelocity / flight.AirSpeed;
                Vector3d axis = vehicle.Attitude.Rotate(Vector3d.UnitZ);
                Vector3d across = axis - velocity * Vector3d.Dot(axis, velocity);
                angle = System.Math.PI - flight.AngleOfAttack;
                gamma = System.Math.Asin(MathD.Clamp(Vector3d.Dot(vehicle.Position.Normalized, velocity), -1, 1));
                if (across.SqrMagnitude > 0)
                {
                    lift = across.Normalized;
                    bank = BankGeometry.BankOf(vehicle.Position, velocity, lift);
                }
            }

            EntryRecord record = vehicle.Entry;
            readout = new EntryReadout(vehicle.ProperAcceleration.Magnitude, record.PeakAcceleration, record.StagnationFlux, record.HeatLoad, record.PeakFlux,
                hasShield, ablator, initial, surface, surfaceLimit, hottest, hottestLimit, bank, vehicle.Commands.BankAngle, angle, gamma, lift,
                record.RadiativeFlux, record.RadiativeHeatLoad, record.PeakConvectiveFlux, record.PeakRadiativeFlux, record.PeakAccelerationTime);
            return true;
        }
    }
}

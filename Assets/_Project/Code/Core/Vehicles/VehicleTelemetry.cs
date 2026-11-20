using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Computes <see cref="VehicleTelemetrySnapshot"/>s from the live state, allocation-free once warm. Stage Δv and burn
    /// time consider the engines running now (<see cref="IVehicleModuleQuery.IsIgnited"/>), at full throttle, with vacuum
    /// Isp, on the propellant in their sections. The running engines' demand is gathered per (section, resource) pool in
    /// one pass over the parts, so a call is O(parts) — guidance and the HUD call it every frame.
    /// </summary>
    public sealed class VehicleTelemetry : IVehicleTelemetry
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IVehicleTopology _topology;
        readonly IPropellantSource _propellant;
        readonly IVehicleModuleQuery _modules;

        // Demand pools, one per (section, resource) the running engines draw on; grown on demand and reused.
        int[] _poolSection = new int[8];
        ResourceId[] _poolResource = new ResourceId[8];
        double[] _poolDemand = new double[8];
        int _pools;

        public VehicleTelemetry(
            UniverseState universe,
            IPartCatalog parts,
            IMassProperties mass,
            IVehicleTopology topology,
            IPropellantSource propellant,
            IVehicleModuleQuery modules)
        {
            _universe = universe;
            _parts = parts;
            _mass = mass;
            _topology = topology;
            _propellant = propellant;
            _modules = modules;
        }

        public bool TryGet(VehicleId id, out VehicleTelemetrySnapshot telemetry)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                telemetry = default;
                return false;
            }

            double mass = _mass.Get(vehicle).Mass;
            double thrust = 0;
            double fullThrust = 0;
            double fullMassFlow = 0;
            double shutdownImpulse = 0;
            int[] sections = _topology.Get(vehicle).Section;
            _pools = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is EngineModuleDefinition engine) || !(part.Modules[m] is EngineModuleState state))
                    {
                        continue;
                    }

                    thrust += state.CurrentThrust;
                    // Shutting down from the present throttle takes throttle × spool time, at half the thrust on average.
                    shutdownImpulse += 0.5 * state.CurrentThrust * state.Throttle * engine.SpoolTime;
                    if (!_modules.IsIgnited(state))
                    {
                        continue;
                    }

                    double flow = EnginePerformance.MassFlow(engine, 1);
                    fullThrust += engine.VacuumThrust;
                    fullMassFlow += flow;
                    for (int p = 0; p < engine.Propellants.Count; p++)
                    {
                        AddDemand(sections[i], engine.Propellants[p].Resource, flow * engine.Propellants[p].MassFraction);
                    }
                }
            }

            double gravity = vehicle.Forces.GravityAcceleration.Magnitude;
            double twr = thrust <= 0 ? 0 : gravity > 0 ? thrust / (mass * gravity) : double.PositiveInfinity;
            double burnTime = fullMassFlow > 0 ? BurnTime(vehicle) : 0;
            double deltaV = 0;
            if (fullMassFlow > 0 && burnTime > 0)
            {
                double burned = System.Math.Min(fullMassFlow * burnTime, mass);
                double exhaustVelocity = fullThrust / fullMassFlow;
                deltaV = burned < mass ? exhaustVelocity * System.Math.Log(mass / (mass - burned)) : double.PositiveInfinity;
            }

            telemetry = new VehicleTelemetrySnapshot(mass, thrust, fullThrust, gravity, twr, vehicle.ProperAcceleration.Magnitude, deltaV, burnTime, fullMassFlow,
                mass > 0 ? shutdownImpulse / mass : 0);
            return true;
        }

        /// <summary>Shortest time, at full throttle, until a pool the running engines draw on runs dry.</summary>
        double BurnTime(VehicleState vehicle)
        {
            double best = double.PositiveInfinity;
            for (int k = 0; k < _pools; k++)
            {
                if (_poolDemand[k] > 0)
                {
                    double time = _propellant.Available(vehicle, _poolSection[k], _poolResource[k]) / _poolDemand[k];
                    if (time < best)
                    {
                        best = time;
                    }
                }
            }

            return double.IsPositiveInfinity(best) ? 0 : best;
        }

        void AddDemand(int section, ResourceId resource, double demand)
        {
            for (int k = 0; k < _pools; k++)
            {
                if (_poolSection[k] == section && _poolResource[k] == resource)
                {
                    _poolDemand[k] += demand;
                    return;
                }
            }

            if (_pools == _poolDemand.Length)
            {
                System.Array.Resize(ref _poolSection, _pools * 2);
                System.Array.Resize(ref _poolResource, _pools * 2);
                System.Array.Resize(ref _poolDemand, _pools * 2);
            }

            _poolSection[_pools] = section;
            _poolResource[_pools] = resource;
            _poolDemand[_pools] = demand;
            _pools++;
        }
    }
}

using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Computes <see cref="VehicleTelemetrySnapshot"/>s from the live state, allocation-free. Stage Δv and burn time
    /// consider the engines running now, at full throttle, with vacuum Isp, on the propellant in their sections.
    /// </summary>
    public sealed class VehicleTelemetry : IVehicleTelemetry
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IVehicleTopology _topology;
        readonly IPropellantSource _propellant;

        public VehicleTelemetry(UniverseState universe, IPartCatalog parts, IMassProperties mass, IVehicleTopology topology, IPropellantSource propellant)
        {
            _universe = universe;
            _parts = parts;
            _mass = mass;
            _topology = topology;
            _propellant = propellant;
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
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is EngineModuleState state)
                    {
                        thrust += state.CurrentThrust;
                        if (state.Ignited)
                        {
                            fullThrust += engine.VacuumThrust;
                            fullMassFlow += MassFlow(engine);
                        }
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

            telemetry = new VehicleTelemetrySnapshot(mass, thrust, fullThrust, gravity, twr, vehicle.ProperAcceleration.Magnitude, deltaV, burnTime);
            return true;
        }

        static double MassFlow(EngineModuleDefinition engine) => EnginePerformance.MassFlow(engine, 1);

        /// <summary>Shortest time, at full throttle, until a propellant demanded by the running engines runs out.</summary>
        double BurnTime(VehicleState vehicle)
        {
            int[] sections = _topology.Get(vehicle).Section;
            double best = double.PositiveInfinity;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is EngineModuleDefinition engine) || !(part.Modules[m] is EngineModuleState state) || !state.Ignited)
                    {
                        continue;
                    }

                    // Per engine and propellant: the section's supply over every running engine's demand on that section.
                    for (int p = 0; p < engine.Propellants.Count; p++)
                    {
                        ResourceId resource = engine.Propellants[p].Resource;
                        double demand = SectionDemand(vehicle, sections, sections[i], resource);
                        if (demand > 0)
                        {
                            double time = _propellant.Available(vehicle, sections[i], resource) / demand;
                            if (time < best)
                            {
                                best = time;
                            }
                        }
                    }
                }
            }

            return double.IsPositiveInfinity(best) ? 0 : best;
        }

        double SectionDemand(VehicleState vehicle, int[] sections, int section, ResourceId resource)
        {
            double demand = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (sections[i] != section)
                {
                    continue;
                }

                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is EngineModuleState state && state.Ignited)
                    {
                        for (int p = 0; p < engine.Propellants.Count; p++)
                        {
                            if (engine.Propellants[p].Resource == resource)
                            {
                                demand += MassFlow(engine) * engine.Propellants[p].MassFraction;
                            }
                        }
                    }
                }
            }

            return demand;
        }
    }
}

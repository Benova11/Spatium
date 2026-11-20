using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// The reference <see cref="ICutOffForecast"/>. D(f), the Δv to come with the cut a share f into the coming step, is played
    /// forward per engine (lit or still spooling, not flamed out): the step at <see cref="EnginePerformance.CutStepMeanThrottle"/>
    /// from the running throttle θ_r = <see cref="EnginePerformance.Spooled"/>(θ, command), then the tail from the throttle it
    /// ends at, falling dt/T_spool a step (the spool rule is linear). Each step's Δv is ΣF·dt over the step's mean mass
    /// m − ½·Σṁ·dt, the mass falling step by step — the integration phase's own division. D is continuous and increasing in f,
    /// so the cut is found by bisection between D(0) and D(1) — only when a cheap bound says the cut can fall in this step.
    /// </summary>
    public sealed class CutOffForecaster : ICutOffForecast
    {
        /// <summary>A guard on the tail's length (a spool of 1,000 s at 0.02 s), steps.</summary>
        const int MaxTailSteps = 50000;

        /// <summary>Bisection steps on f (2⁻⁴⁰ of a step: far below the Δv's own rounding).</summary>
        const int Bisections = 40;

        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IAmbientConditions _ambient;

        public CutOffForecaster(UniverseState universe, IPartCatalog parts, IMassProperties mass, IAmbientConditions ambient)
        {
            _universe = universe;
            _parts = parts;
            _mass = mass;
            _ambient = ambient;
        }

        public CutOffPlan Plan(VehicleId id, double throttle, double time, double dt, double wanted)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || !(dt > 0))
            {
                return new CutOffPlan(1.0, 0.0, double.NaN);
            }

            double mass = _mass.Get(vehicle).Mass;
            double pressure = _ambient.PressureAt(vehicle.ReferenceBody, vehicle.Position, time);
            if (wanted > Bound(vehicle, throttle, mass, pressure, dt))
            {
                return new CutOffPlan(1.0, double.NaN, double.NaN);
            }

            double atStart = ToCome(vehicle, throttle, mass, pressure, dt, 0.0);
            double atEnd = ToCome(vehicle, throttle, mass, pressure, dt, 1.0);
            if (wanted >= atEnd)
            {
                return new CutOffPlan(1.0, atStart, atEnd);
            }

            if (wanted <= atStart)
            {
                return new CutOffPlan(0.0, atStart, atEnd);
            }

            double low = 0.0, high = 1.0;
            for (int i = 0; i < Bisections; i++)
            {
                double mid = 0.5 * (low + high);
                if (ToCome(vehicle, throttle, mass, pressure, dt, mid) < wanted)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            return new CutOffPlan(0.5 * (low + high), atStart, atEnd);
        }

        /// <summary>An upper bound on D(1): two whole steps at the running thrust plus the longest spool-down at it, over 0.9 of the mass.</summary>
        double Bound(VehicleState vehicle, double throttle, double mass, double pressure, double dt)
        {
            double impulse = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is EngineModuleState state && !state.FlamedOut)
                    {
                        double running = Running(engine, state, throttle, dt);
                        impulse += EnginePerformance.Thrust(engine, running, pressure) * (2 * dt + running * engine.SpoolTime);
                    }
                }
            }

            return mass > 0 ? impulse / (0.9 * mass) : 0.0;
        }

        /// <summary>D(f): the cut step with the cut at <paramref name="fraction"/>, then the spool-down step by step.</summary>
        double ToCome(VehicleState vehicle, double throttle, double mass, double pressure, double dt, double fraction)
        {
            double total = 0;
            for (int k = 0; k <= MaxTailSteps; k++)
            {
                double thrust = 0, flow = 0;
                for (int i = 0; i < vehicle.Parts.Count; i++)
                {
                    PartState part = vehicle.Parts[i];
                    PartDefinition definition = _parts.Get(part.DefinitionId);
                    for (int m = 0; m < definition.Modules.Count; m++)
                    {
                        if (!(definition.Modules[m] is EngineModuleDefinition engine) || !(part.Modules[m] is EngineModuleState state) || state.FlamedOut)
                        {
                            continue;
                        }

                        double mean = EnginePerformance.CutStepMeanThrottle(engine, Running(engine, state, throttle, dt), fraction, dt, out double end);
                        double level = k == 0 ? mean : engine.SpoolTime > 0 ? end - k * dt / engine.SpoolTime : 0.0;
                        if (level > 0)
                        {
                            thrust += EnginePerformance.Thrust(engine, level, pressure);
                            flow += EnginePerformance.MassFlow(engine, level);
                        }
                    }
                }

                if (k > 0 && !(thrust > 0) && !(flow > 0))
                {
                    break;
                }

                double meanMass = mass - 0.5 * flow * dt;
                total += thrust > 0 && meanMass > 0 ? thrust * dt / meanMass : 0.0;
                mass -= flow * dt;
            }

            return total;
        }

        /// <summary>The throttle the engine reaches this step if not cut (Propulsion's spool toward the limited command).</summary>
        static double Running(EngineModuleDefinition engine, EngineModuleState state, double throttle, double dt)
        {
            double target = state.Ignited && throttle > 0 ? EnginePerformance.LimitedThrottle(engine, throttle, state.ThrustLimit) : 0;
            return EnginePerformance.Spooled(engine, state.Throttle, target, dt);
        }
    }
}

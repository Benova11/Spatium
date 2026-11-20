using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// Runs every ignited engine for one step: spools throttle toward the command (raised to the engine's minimum when
    /// above zero), draws the step's propellant by mixture from the engine's section (<see cref="IPropellantSource"/>),
    /// and adds thrust along the gimballed engine axis at the engine's position to the force accumulator (force in BCI,
    /// torque about the centre of mass in the vehicle frame). If a propellant cannot cover the step the engine burns
    /// what is left, pro rata, then flames out. Mass is drawn here, before integration, and reported as
    /// <see cref="ForceAccumulator.MassExpelled"/> so integration can use the step's mean mass.
    /// </summary>
    public sealed class PropulsionPhase : ISimulationPhase
    {
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IVehicleTopology _topology;
        readonly IPropellantSource _propellant;
        readonly IAmbientConditions _ambient;
        readonly ISimulationEventSink _events;

        public PropulsionPhase(
            IPartCatalog parts,
            IMassProperties mass,
            IVehicleTopology topology,
            IPropellantSource propellant,
            IAmbientConditions ambient,
            ISimulationEventSink events)
        {
            _parts = parts;
            _mass = mass;
            _topology = topology;
            _propellant = propellant;
            _ambient = ambient;
            _events = events;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int v = 0; v < universe.Vehicles.Count; v++)
            {
                VehicleState vehicle = universe.Vehicles[v];
                if (vehicle.Situation != Situation.Destroyed)
                {
                    StepVehicle(vehicle, in context);
                }
            }
        }

        void StepVehicle(VehicleState vehicle, in StepContext context)
        {
            Vector3d centreOfMass = _mass.Get(vehicle).CentreOfMass;
            int[] sections = _topology.Get(vehicle).Section;
            double pressure = _ambient.PressureAt(vehicle.ReferenceBody, vehicle.Position, context.Time);
            double command = vehicle.Commands.Throttle;
            Vector3d force = Vector3d.Zero;
            Vector3d torque = Vector3d.Zero;
            double expelled = 0;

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

                    if (!state.Ignited)
                    {
                        state.Throttle = 0;
                        state.CurrentThrust = 0;
                        continue;
                    }

                    double target = command > 0 ? MathD.Clamp(command, engine.MinThrottle, 1) : 0;
                    state.Throttle = engine.SpoolTime > 0
                        ? MathD.MoveTowards(state.Throttle, target, context.DeltaTime / engine.SpoolTime)
                        : target;
                    if (state.Throttle <= 0)
                    {
                        state.CurrentThrust = 0;
                        continue;
                    }

                    double need = EnginePerformance.MassFlow(engine, state.Throttle) * context.DeltaTime;
                    double supplied = SuppliedFraction(vehicle, sections[i], engine, need);
                    for (int p = 0; p < engine.Propellants.Count; p++)
                    {
                        PropellantRatio ratio = engine.Propellants[p];
                        _propellant.Draw(vehicle, sections[i], ratio.Resource, need * ratio.MassFraction * supplied);
                    }

                    double thrust = EnginePerformance.Thrust(engine, state.Throttle, pressure) * supplied;
                    expelled += need * supplied;
                    state.CurrentThrust = thrust;

                    Vector3d direction = ThrustDirection(part, engine, state);
                    Vector3d engineForce = direction * thrust;
                    force += engineForce;
                    torque += Vector3d.Cross(part.Position - centreOfMass, engineForce);

                    if (supplied < 1)
                    {
                        state.Ignited = false;
                        state.FlamedOut = true;
                        state.Throttle = 0;
                        _events.Publish(new EngineStateChanged(context.Time + context.DeltaTime, vehicle.Id, part.InstanceId, EngineEvent.FlamedOut));
                    }
                }
            }

            ForceAccumulator forces = vehicle.Forces;
            forces.Force += vehicle.Attitude.Rotate(force);
            forces.Torque += torque;
            forces.MassExpelled += expelled;
        }

        /// <summary>The fraction of this step's demand the scarcest propellant can cover, 0..1.</summary>
        double SuppliedFraction(VehicleState vehicle, int section, EngineModuleDefinition engine, double need)
        {
            double fraction = 1;
            for (int p = 0; p < engine.Propellants.Count; p++)
            {
                PropellantRatio ratio = engine.Propellants[p];
                double required = need * ratio.MassFraction;
                if (required > 0)
                {
                    double available = _propellant.Available(vehicle, section, ratio.Resource);
                    fraction = System.Math.Min(fraction, available / required);
                }
            }

            return MathD.Clamp01(fraction);
        }

        /// <summary>The engine's +Z deflected by its gimbal commands about the part's X and Y axes, vehicle frame.</summary>
        static Vector3d ThrustDirection(PartState part, EngineModuleDefinition engine, EngineModuleState state)
        {
            QuaternionD gimbal = QuaternionD.AxisAngle(Vector3d.UnitX, MathD.Clamp(state.GimbalX, -1, 1) * engine.GimbalRange)
                                 * QuaternionD.AxisAngle(Vector3d.UnitY, MathD.Clamp(state.GimbalY, -1, 1) * engine.GimbalRange);
            return part.Rotation.Rotate(gimbal.Rotate(Vector3d.UnitZ));
        }
    }
}

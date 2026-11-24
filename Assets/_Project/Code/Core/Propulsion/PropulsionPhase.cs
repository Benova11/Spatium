using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// Runs every engine for one step: applies the ignition rules (<see cref="UpdateIgnition"/>: throttle 0 is a shutdown,
    /// a throttle-up relights for one restart), spools throttle toward the command (raised to the engine's minimum when
    /// above zero), draws the step's propellant by mixture from the engine's section (<see cref="IPropellantSource"/>),
    /// and adds thrust along the gimballed engine axis at the engine's position to the force accumulator (force in BCI,
    /// torque about the centre of mass in the vehicle frame), recording each engine's thrust (vehicle frame, at the engine's
    /// position) in <see cref="ForceAccumulator.Parts"/>. If a propellant cannot cover the step the engine burns
    /// what is left, pro rata, then flames out. Mass is drawn here, before integration, and reported as
    /// <see cref="ForceAccumulator.MassExpelled"/> so integration can use the step's mean mass; the state point then follows
    /// the moved centre of mass (<see cref="IStatePointRecentring"/>).
    /// </summary>
    public sealed class PropulsionPhase : ISimulationPhase
    {
        readonly IPartCatalog _parts;
        readonly IMassPropertiesRecorder _mass;
        readonly IVehicleTopology _topology;
        readonly IPropellantSource _propellant;
        readonly IAmbientConditions _ambient;
        readonly ISimulationEventSink _events;
        readonly IStatePointRecentring _recentring;

        public PropulsionPhase(
            IPartCatalog parts,
            IMassPropertiesRecorder mass,
            IVehicleTopology topology,
            IPropellantSource propellant,
            IAmbientConditions ambient,
            ISimulationEventSink events,
            IStatePointRecentring recentring)
        {
            _parts = parts;
            _mass = mass;
            _topology = topology;
            _propellant = propellant;
            _ambient = ambient;
            _events = events;
            _recentring = recentring;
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
            // The step's forces are built on the mass properties as they stand now (after the systems' drains): recorded as built
            // (IMassProperties.AsBuilt) for contact and integration — the step's one write of them (S6 fix-batch gate-4 S1).
            Vector3d centreOfMass = _mass.Record(vehicle).CentreOfMass;
            int[] sections = _topology.Get(vehicle).Section;
            double pressure = _ambient.PressureAt(vehicle.ReferenceBody, vehicle.Position, context.Time);
            double run = EnginePerformance.RunFraction(vehicle.Commands.ShutdownTime, context.Time, context.DeltaTime);
            double command = run > 0 ? vehicle.Commands.Throttle : 0;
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

                    UpdateIgnition(vehicle, part, engine, state, command, in context);
                    if (!state.Ignited && state.Throttle <= 0)
                    {
                        state.Throttle = 0;
                        state.CurrentThrust = 0;
                        continue;
                    }

                    // A shut-down engine spools down to 0; a running one toward the command, raised to its minimum and
                    // capped by its thrust limit.
                    double target = state.Ignited && command > 0 ? EnginePerformance.LimitedThrottle(engine, command, state.ThrustLimit) : 0;
                    state.Throttle = EnginePerformance.Spooled(engine, state.Throttle, target, context.DeltaTime);
                    double throttle = state.Throttle;
                    double rated = EnginePerformance.Thrust(engine, throttle, pressure);
                    if (run < 1 && state.Ignited)
                    {
                        // Cut-off inside the step (brief §B): the engine runs until the cut instant, then spools down from there
                        // (EnginePerformance.CutStepMeanThrottle) — the commanded instant is met to a fraction of a step.
                        throttle = EnginePerformance.CutStepMeanThrottle(engine, throttle, run, context.DeltaTime, out double end);
                        rated = EnginePerformance.Thrust(engine, throttle, pressure);
                        state.Throttle = end;
                        state.Ignited = false;
                        _events.Publish(new EngineStateChanged(context.Time + run * context.DeltaTime, vehicle.Id, part.InstanceId, EngineEvent.Shutdown));
                    }

                    if (throttle <= 0)
                    {
                        state.CurrentThrust = 0;
                        continue;
                    }

                    double need = EnginePerformance.MassFlow(engine, throttle) * context.DeltaTime;
                    double supplied = SuppliedFraction(vehicle, sections[i], engine, need);
                    for (int p = 0; p < engine.Propellants.Count; p++)
                    {
                        PropellantRatio ratio = engine.Propellants[p];
                        _propellant.Draw(vehicle, sections[i], ratio.Resource, need * ratio.MassFraction * supplied);
                    }

                    double thrust = rated * supplied;
                    expelled += need * supplied;
                    state.CurrentThrust = thrust;

                    Vector3d direction = EnginePerformance.ThrustDirection(part.Rotation, engine, state.GimbalX, state.GimbalY);
                    Vector3d engineForce = direction * thrust;
                    force += engineForce;
                    torque += Vector3d.Cross(part.Position - centreOfMass, engineForce);
                    vehicle.Forces.Parts.Add(context.StepIndex, new PartForceRecord(i, part.InstanceId, PartForceSource.Thrust, engineForce, part.Position));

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

            if (expelled > 0)
            {
                // Draining moves the centre of mass through the vehicle (internal mass flow, no external impulse): the state
                // point follows it with the rigid body's motion, so the structure neither slips under a fixed point (on a
                // 26 t/s first stage a millimetre a step, tens of metres over the burn) nor, while it turns, takes a spurious
                // −R(ω×Δc) kick to its velocity.
                _recentring.Recentre(vehicle, centreOfMass);
            }
        }

        /// <summary>
        /// The throttle rules for ignition. A running engine whose command drops to 0 after it has run (spooled throttle
        /// above 0) shuts down. A shut-down engine (lit before, not flamed out, fully spooled down) relights when the command
        /// rises above 0, consuming a restart if <see cref="EngineModuleDefinition.AllowsIgnition"/> grants one; otherwise it
        /// stays off and <see cref="EngineEvent.RestartUnavailable"/> is published once until the throttle is closed again.
        /// An engine lit by staging with the throttle closed waits at zero throttle (no shutdown, no restart used).
        /// </summary>
        void UpdateIgnition(VehicleState vehicle, PartState part, EngineModuleDefinition engine, EngineModuleState state, double command, in StepContext context)
        {
            if (command <= 0)
            {
                state.RestartRefused = false;
                if (state.Ignited && state.Throttle > 0)
                {
                    state.Ignited = false;
                    _events.Publish(new EngineStateChanged(context.Time, vehicle.Id, part.InstanceId, EngineEvent.Shutdown));
                }

                return;
            }

            if (state.Ignited || state.FlamedOut || state.Ignitions == 0 || state.Throttle > 0 || state.RestartRefused || state.HeldOff)
            {
                return;
            }

            if (engine.AllowsIgnition(state.Ignitions))
            {
                state.Ignited = true;
                state.Ignitions++;
                _events.Publish(new EngineStateChanged(context.Time, vehicle.Id, part.InstanceId, EngineEvent.Ignited));
            }
            else
            {
                state.RestartRefused = true;
                _events.Publish(new EngineStateChanged(context.Time, vehicle.Id, part.InstanceId, EngineEvent.RestartUnavailable));
            }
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
    }
}

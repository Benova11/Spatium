using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>
    /// Parachutes (M5 brief §F), after Aerodynamics and before Gravity: for each free vehicle carrying parachute sets
    /// (<see cref="ParachuteModuleDefinition"/>), in order —
    /// <list type="number">
    /// <item><b>Automatic arming</b>: the first step its heat shield's face is uncovered (<see cref="IStackShadowing"/>: the return
    /// stage is gone) the barometric switch arms, once (<see cref="RecoveryState.AutoArmed"/>; the pilot may disarm after).</item>
    /// <item><b>Requests</b> (<see cref="RecoveryState.PendingDeploys"/>: the pilot's O, a stage activation) each deploy the next packed
    /// set, inside its limits or not — Core decides the outcome.</item>
    /// <item><b>The barometric rule</b>, while armed: the next packed set deploys when the altitude (above the reference radius) is at
    /// or below its <see cref="ParachuteModuleDefinition.AutoDeployAltitude"/> and inside its altitude band, and q and Mach are inside
    /// its limits — otherwise it waits (UX §10.2 "Mains held").</item>
    /// <item><b>Deploying</b> a set cuts the earlier sets still out; at line stretch over the q or Mach limit it is
    /// <see cref="ParachuteCanopyState.Torn"/>, else it opens reefed (or full), C_D·S(t) per the definition's fill law.</item>
    /// <item><b>Flying</b>: a set out tears whenever q or Mach passes its limit; a reefed set disreefs after its reef time; each set
    /// pulls F = −½ρ|v_p|²·C_D·S(t)·v̂_p at its riser attach point, v_p the air the attach point meets (v_air + ω × r: the vehicle's
    /// own turning damps its swing under the canopy) (BCI force, vehicle-frame torque about the centre of mass, a part force record
    /// for the structure).</item>
    /// </list>
    /// A vehicle touching down or at rest (landed, splashed) cuts its sets (Apollo released its mains on splashdown). Stated: no canopy swing or riser elasticity, no random canopy failure
    /// (tearing is deterministic), no wind. Allocation-free once warm.
    /// </summary>
    public sealed class ParachutePhase : ISimulationPhase
    {
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IFlightConditions _conditions;
        readonly IStackShadowing _shadowing;
        ParachuteSet[] _sets = new ParachuteSet[4];

        public ParachutePhase(IPartCatalog parts, IMassProperties mass, IFlightConditions conditions, IStackShadowing shadowing)
        {
            _parts = parts;
            _mass = mass;
            _conditions = conditions;
            _shadowing = shadowing;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int v = 0; v < universe.Vehicles.Count; v++)
            {
                VehicleState vehicle = universe.Vehicles[v];
                if (vehicle.Situation == Situation.Destroyed || vehicle.Situation == Situation.Coasting || vehicle.Situation == Situation.Prelaunch)
                {
                    continue;
                }

                int count = ParachuteSets.Collect(vehicle, _parts, ref _sets);
                if (count == 0)
                {
                    vehicle.Recovery.PendingDeploys = 0;
                    continue;
                }

                if (vehicle.Situation != Situation.Flying || vehicle.Touchdown.Touching)
                {
                    CutAll(count);
                    vehicle.Recovery.PendingDeploys = 0;
                    continue;
                }

                StepVehicle(vehicle, count, in context);
            }
        }

        void StepVehicle(VehicleState vehicle, int count, in StepContext context)
        {
            RecoveryState recovery = vehicle.Recovery;
            if (!recovery.AutoArmed && ShieldUncovered(vehicle))
            {
                recovery.AutoArmed = true;
                recovery.Armed = true;
            }

            FlightConditions flight = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            double time = context.Time;
            for (; recovery.PendingDeploys > 0; recovery.PendingDeploys--)
            {
                int next = ParachuteSets.NextPacked(_sets, count);
                if (next < 0)
                {
                    recovery.PendingDeploys = 0;
                    break;
                }

                Deploy(next, in flight, time);
            }

            if (recovery.Armed)
            {
                int next = ParachuteSets.NextPacked(_sets, count);
                if (next >= 0 && ParachuteEnvelope.AutoDeployNow(_sets[next].Definition, in flight))
                {
                    Deploy(next, in flight, time);
                }
            }

            Fly(vehicle, count, in flight, in context);
        }

        void Deploy(int index, in FlightConditions flight, double time)
        {
            ParachuteSet set = _sets[index];
            for (int k = 0; k < index; k++)
            {
                if (_sets[k].State.IsOut)
                {
                    Cut(_sets[k].State);
                }
            }

            ParachuteModuleState state = set.State;
            ParachuteModuleDefinition definition = set.Definition;
            state.DeployTime = time;
            state.DeployDynamicPressure = flight.DynamicPressure;
            if (ParachuteEnvelope.Tears(definition.Limits, in flight))
            {
                Tear(state);
                return;
            }

            state.State = definition.IsReefed ? ParachuteCanopyState.Reefed : ParachuteCanopyState.Full;
            StartStage(state, definition, 0, time, flight.AirSpeed);
        }

        void Fly(VehicleState vehicle, int count, in FlightConditions flight, in StepContext context)
        {
            if (!flight.Air.HasAir || !(flight.AirSpeed > 0))
            {
                return;
            }

            double time = context.Time;
            Vector3d centreOfMass = _mass.Get(vehicle).CentreOfMass;
            Vector3d air = vehicle.Attitude.Inverse.Rotate(flight.AirVelocity);
            Vector3d omega = vehicle.AngularVelocity;
            Vector3d force = Vector3d.Zero, torque = Vector3d.Zero;
            for (int k = 0; k < count; k++)
            {
                ParachuteSet set = _sets[k];
                ParachuteModuleState state = set.State;
                ParachuteModuleDefinition definition = set.Definition;
                if (!state.IsOut)
                {
                    continue;
                }

                if (ParachuteEnvelope.Tears(definition.Limits, in flight))
                {
                    state.DeployDynamicPressure = flight.DynamicPressure;
                    Tear(state);
                    continue;
                }

                if (state.State == ParachuteCanopyState.Reefed && time - state.DeployTime >= definition.ReefDuration)
                {
                    state.State = ParachuteCanopyState.Full;
                    StartStage(state, definition, state.DragArea, time, flight.AirSpeed);
                }

                state.DragArea = DragArea(definition, state, time);
                PartState part = vehicle.Parts[set.PartIndex];
                Vector3d point = part.Position + part.Rotation.Rotate(definition.AttachPoint);
                // The riser streams along the air the attach point meets (the vehicle's turning included: it damps the swing).
                Vector3d local = air + Vector3d.Cross(omega, point - centreOfMass);
                double speed = local.Magnitude;
                state.Load = 0.5 * flight.Air.Density * speed * speed * state.DragArea;
                state.PeakLoad = System.Math.Max(state.PeakLoad, state.Load);
                Vector3d pull = speed > 0 ? local * (-state.Load / speed) : Vector3d.Zero;
                force += pull;
                torque += Vector3d.Cross(point - centreOfMass, pull);
                vehicle.Forces.Parts.Add(context.StepIndex, new PartForceRecord(set.PartIndex, part.InstanceId, PartForceSource.Parachute, pull, point));
            }

            vehicle.Forces.Force += vehicle.Attitude.Rotate(force);
            vehicle.Forces.Torque += torque;
        }

        /// <summary>C_D·S at <paramref name="time"/>: the stage's area filled by (t/t_f)² from where it started (Knacke's fill law).</summary>
        public static double DragArea(ParachuteModuleDefinition definition, ParachuteModuleState state, double time)
        {
            double target = state.State == ParachuteCanopyState.Reefed ? definition.ReefFraction * definition.FullDragArea : definition.FullDragArea;
            double elapsed = System.Math.Max(0, time - state.StageStart);
            double fill = state.StageFillTime > 0 ? System.Math.Min(1, (elapsed / state.StageFillTime) * (elapsed / state.StageFillTime)) : 1;
            return state.StageFromArea + (target - state.StageFromArea) * fill;
        }

        static void StartStage(ParachuteModuleState state, ParachuteModuleDefinition definition, double fromArea, double time, double speed)
        {
            state.StageStart = time;
            state.StageFromArea = fromArea;
            state.StageFillTime = speed > 0 ? definition.FillConstant * definition.NominalDiameter / speed : 0;
        }

        static void Tear(ParachuteModuleState state)
        {
            state.State = ParachuteCanopyState.Torn;
            state.DragArea = 0;
            state.Load = 0;
        }

        static void Cut(ParachuteModuleState state)
        {
            state.State = ParachuteCanopyState.Cut;
            state.DragArea = 0;
            state.Load = 0;
        }

        void CutAll(int count)
        {
            for (int k = 0; k < count; k++)
            {
                if (_sets[k].State.IsOut)
                {
                    Cut(_sets[k].State);
                }
            }
        }

        /// <summary>True when a heat shield's shield face meets the air (nothing attached in front of it): the return stage is gone.</summary>
        bool ShieldUncovered(VehicleState vehicle)
        {
            PartExposure[] exposures = null;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                bool shieldBelow = definition.Aero.Bottom.ShieldSphereDepth > 0;
                if (!shieldBelow && !(definition.Aero.Top.ShieldSphereDepth > 0))
                {
                    continue;
                }

                exposures = exposures ?? _shadowing.Exposure(vehicle);
                bool facesUp = part.Rotation.Rotate(Vector3d.UnitZ).Z >= 0;
                double area = shieldBelow == facesUp ? exposures[i].LowerArea : exposures[i].UpperArea;
                if (area > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

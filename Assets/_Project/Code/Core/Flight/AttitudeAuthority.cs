using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IAttitudeAuthority"/>: the actuators <see cref="TorqueActuators"/> uses — a command module's
    /// reaction wheels (any non-zero <see cref="CommandModuleDefinition.ReactionTorque"/>), or an engine with a gimbal range that
    /// has not flamed out (its authority comes with thrust, which the program commands).
    /// <para><b>Turn time</b> (<see cref="Turn"/>): the attitude controller's own law flown in one dimension about the turn — the
    /// critically damped PD (ω_n = min(√(α_weakest / θ_sat), ω_max), <see cref="AttitudeController"/>) with its acceleration clipped to
    /// the available torque over the moment of inertia about the turn's axis (the weaker of pitch and yaw), from the angle and the spin
    /// toward it now, until the error and rate are inside EXEC's ready gate (<see cref="NodeExecutionSettings"/>). Steps of
    /// min(0.5 s, 0.05/ω_n), at most <see cref="MaxTurnSteps"/> (bounded cost, a few µs to ~1 ms). It follows whatever torque the
    /// actuators report and whatever the controller's law is — never a fixed number.</para>
    /// </summary>
    public sealed class AttitudeAuthority : IAttitudeAuthority
    {
        /// <summary>The turn model's step cap: past it the turn counts as impossible (more than ~14 h).</summary>
        public const int MaxTurnSteps = 100000;

        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly ITorqueActuators _actuators;
        readonly IMassProperties _mass;
        readonly AttitudeControllerSettings _controller;
        readonly NodeExecutionSettings _gate;

        public AttitudeAuthority(UniverseState universe, IPartCatalog parts, ITorqueActuators actuators, IMassProperties mass, AttitudeControllerSettings controller,
            NodeExecutionSettings gate)
        {
            _universe = universe;
            _parts = parts;
            _actuators = actuators;
            _mass = mass;
            _controller = controller;
            _gate = gate;
        }

        public bool HasAuthority(VehicleId id)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return false;
            }

            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition command && command.ReactionTorque.SqrMagnitude > 0)
                    {
                        return true;
                    }

                    if (definition.Modules[m] is EngineModuleDefinition engine && engine.GimbalRange > 0
                        && part.Modules[m] is EngineModuleState state && !state.FlamedOut)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public TurnEstimate Turn(VehicleId id, Vector3d direction)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || !(direction.SqrMagnitude > 0))
            {
                return TurnEstimate.Impossible(double.NaN);
            }

            Vector3d target = vehicle.Attitude.Inverse.Rotate(direction.Normalized); // body frame
            double angle = Vector3d.Angle(Vector3d.UnitZ, target);
            MassProperties mass = _mass.Get(vehicle);
            Vector3d torque = _actuators.AvailableTorque(vehicle, in mass);
            Matrix3d inertia = mass.Inertia;
            double weakest = Weakest(Weakest(Weakest(double.PositiveInfinity, torque.X, inertia.M00), torque.Y, inertia.M11), torque.Z, inertia.M22);
            // The turn's axis (nose × target, body frame; any pitch axis for a reversal) and the most the actuators give about it: the
            // controller scales its demand uniformly, so the first axis to saturate sets it — min over axes of τ_i / (I_ii |a_i|).
            Vector3d axis = Vector3d.Cross(Vector3d.UnitZ, target);
            axis = axis.SqrMagnitude > 1e-24 ? axis.Normalized : Vector3d.UnitX;
            double turning = AboutAxis(AboutAxis(AboutAxis(double.PositiveInfinity, torque.X, inertia.M00, axis.X), torque.Y, inertia.M11, axis.Y),
                torque.Z, inertia.M22, axis.Z);
            if (double.IsPositiveInfinity(weakest) || !(turning > 0) || double.IsPositiveInfinity(turning))
            {
                return angle < _gate.ReadyAttitudeError ? new TurnEstimate(angle, 0.0, 0.0) : TurnEstimate.Impossible(angle);
            }

            double omegaN = System.Math.Min(System.Math.Sqrt(weakest / _controller.SaturationAngle), _controller.MaxNaturalFrequency);
            // The spin toward the target now: the body rate about the turn's axis.
            double rate = Vector3d.Dot(vehicle.AngularVelocity, axis);
            double dt = System.Math.Min(0.5, 0.05 / omegaN);
            double error = angle, time = 0, peak = System.Math.Abs(rate);
            for (int step = 0; step < MaxTurnSteps; step++)
            {
                if (error < _gate.ReadyAttitudeError && System.Math.Abs(rate) < _gate.ReadyAngularRate)
                {
                    return new TurnEstimate(angle, time, peak);
                }

                double acceleration = MathD.Clamp(omegaN * omegaN * error - 2 * omegaN * rate, -turning, turning);
                rate += acceleration * dt;
                error -= rate * dt;
                time += dt;
                peak = System.Math.Max(peak, System.Math.Abs(rate));
            }

            return TurnEstimate.Impossible(angle);
        }

        /// <summary>The angular acceleration about a unit axis one body axis allows (component <paramref name="share"/>): τ / (I |a|); 0 without torque.</summary>
        static double AboutAxis(double current, double torque, double moment, double share)
        {
            double need = moment * System.Math.Abs(share);
            if (need < 1e-12 * moment)
            {
                return current;
            }

            return torque > 0 ? System.Math.Min(current, torque / need) : 0.0;
        }

        static double Weakest(double current, double torque, double moment) =>
            torque > 0 && moment > 0 ? System.Math.Min(current, torque / moment) : current;
    }
}

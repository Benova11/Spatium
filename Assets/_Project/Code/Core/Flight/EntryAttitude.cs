using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// <see cref="AttitudeMode.Entry"/> (M5 brief §C): a lifting capsule flies at the angle of attack its own static stability sets
    /// (the lateral centre-of-mass offset, brief §D), and the only thing steered is the <b>bank angle</b> σ — the roll of the lift
    /// vector about the air-relative velocity v_rel, from lift-up (the local vertical's component across v_rel), positive to the right
    /// (v̂ × û, seen from behind), commanded in <see cref="ControlInput.BankAngle"/>.
    /// <list type="bullet">
    /// <item><b>In the air</b> (q ≥ <see cref="CaptureDynamicPressure"/>): the target is the current attitude rolled about v̂_rel by
    /// the angle from the current lift direction to the commanded one. The current lift direction of a shield-first blunt body is
    /// the vehicle axis's component across v_rel (the axial force dominates; L/D = tan(α − atan(k·tan α)) &gt; 0 puts the lift
    /// there). A roll about v_rel keeps α. The command holds only the rotation about v̂_rel (<see cref="AttitudeCommand.AboutAxis"/>): the
    /// controller tracks the bank, damps rates and counters disturbances about that axis alone, so it never pulls the capsule off its
    /// trim nor cancels the air's restoring moment that holds it there. With no angle of attack (a ballistic body) there is no lift
    /// direction: below <see cref="MinimumLiftAngle"/> of angle of attack, or within <see cref="VerticalFlight"/> of the vertical (under
    /// the parachutes), the target is the current attitude (rates damped only). On the ground or the water (in contact) there is no flow
    /// to fly in: the same (S5 T9).</item>
    /// <item><b>Before the air</b> (q below it, in vacuum too): the heat shield (−Z) is pointed into v_rel — the nose along −v̂_rel —
    /// and the vehicle rolled about v̂_rel so its lateral centre-of-mass offset points along the commanded lift direction, the side
    /// the lift will point to at trim. The trim angle of attack is reached by the air itself as q builds.</item>
    /// </list>
    /// Allocation-free.
    /// </summary>
    public sealed class EntryAttitude : IAttitudeTarget
    {
        /// <summary>
        /// The dynamic pressure from which the mode only rolls about v_rel and never holds an inertial pitch/yaw attitude, Pa
        /// (50 Pa, ≈ 95 km on a lunar return: M5 brief §C).
        /// </summary>
        public const double CaptureDynamicPressure = 50.0;

        /// <summary>
        /// Below this angle of attack the lift is too small to steer and its direction is noise, rad (3°; the trim is ≈ 20°): the mode only
        /// damps rates. Chasing a bank on a near-zero lift — under the parachutes, a ballistic body — would spin the vehicle up.
        /// </summary>
        public const double MinimumLiftAngle = 3.0 * System.Math.PI / 180.0;

        /// <summary>
        /// Within this angle of the vertical the flight has no lift-up to measure a bank from, rad (5°): the mode only damps rates.
        /// </summary>
        public const double VerticalFlight = 5.0 * System.Math.PI / 180.0;

        readonly IFlightConditions _conditions;
        readonly IMassProperties _mass;

        public EntryAttitude(IFlightConditions conditions, IMassProperties mass)
        {
            _conditions = conditions;
            _mass = mass;
        }

        public bool TryGetTarget(VehicleState vehicle, in ControlInput input, out AttitudeCommand command)
        {
            QuaternionD attitude = vehicle.Attitude;
            command = AttitudeCommand.Hold(attitude);
            FlightConditions flight = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, attitude);
            if (!(flight.AirSpeed > 0) || vehicle.Touchdown.Touching)
            {
                return true;
            }

            Vector3d velocity = flight.AirVelocity / flight.AirSpeed;
            Vector3d commanded = BankGeometry.LiftDirection(vehicle.Position, velocity, input.BankAngle);
            if (flight.DynamicPressure >= CaptureDynamicPressure)
            {
                Vector3d lift = Across(attitude.Rotate(Vector3d.UnitZ), velocity);
                bool steerable = lift.Magnitude > System.Math.Sin(MinimumLiftAngle)
                                 && Across(vehicle.Position.Normalized, velocity).Magnitude > System.Math.Sin(VerticalFlight);
                QuaternionD rolled = steerable
                    ? (QuaternionD.AxisAngle(velocity, BankGeometry.SignedAngle(lift, commanded, velocity)) * attitude).Normalized
                    : attitude;
                command = AttitudeCommand.AboutAxis(rolled, velocity);
                return true;
            }

            QuaternionD pointed = (QuaternionD.FromTo(attitude.Rotate(Vector3d.UnitZ), -velocity) * attitude).Normalized;
            Vector3d centre = _mass.Get(vehicle).CentreOfMass;
            Vector3d offset = Across(pointed.Rotate(new Vector3d(centre.X, centre.Y, 0)), velocity);
            command = AttitudeCommand.Hold(offset.Magnitude > 0
                ? (QuaternionD.AxisAngle(velocity, BankGeometry.SignedAngle(offset, commanded, velocity)) * pointed).Normalized
                : pointed);
            return true;
        }

        /// <summary>The component of <paramref name="v"/> across the unit <paramref name="axis"/>.</summary>
        static Vector3d Across(Vector3d v, Vector3d axis) => v - axis * Vector3d.Dot(v, axis);
    }
}

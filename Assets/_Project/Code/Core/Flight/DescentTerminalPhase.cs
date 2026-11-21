using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// TERMINAL (brief §D 3; <see cref="DescentTerminal"/>): v_z,ref −1.5 → −1.0 m/s at 15 m radar altitude plus the pilot's trim;
    /// a_z = (v_z,ref − v_z)/τ_v + g, a_h = −v_h/τ_h, tilt ≤ 15°, upright. Done at the first pad stroke past
    /// <see cref="DescentTerminal.ContactStroke"/> (or a hull contact): the engine is cut that step.
    /// </summary>
    public sealed class DescentTerminalPhase : IDescentPhase
    {
        readonly DescentEnvironment _world;
        readonly IDescentSiteGeometry _geometry;
        readonly IDescentThrust _thrust;
        readonly DescentSettings _settings;

        public DescentTerminalPhase(DescentEnvironment world, IDescentSiteGeometry geometry, IDescentThrust thrust, DescentSettings settings)
        {
            _world = world;
            _geometry = geometry;
            _thrust = thrust;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.DescentTerminal;

        public void Enter(in DescentStep step, ref DescentMemory memory)
        {
        }

        public bool Step(in DescentStep step, ref DescentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            if (TouchedDown(vehicle.Id))
            {
                command = step.Input.Commanded(0, AttitudeMode.HoldDirection, vehicle.Position).WithGear(GearCommand.Deploy);
                return true;
            }

            _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
            Vector3d surfaceVelocity = _geometry.SurfaceVelocity(vehicle, out Vector3d upward);
            double verticalSpeed = Vector3d.Dot(surfaceVelocity, upward);
            Vector3d horizontal = surfaceVelocity - upward * verticalSpeed;
            DescentTerminal law = _settings.Terminal;
            // Gravity's pull along the local vertical (the surface's centripetal term, ~1e-5 of it on the Moon, is left to the feedback).
            double gravity = -Vector3d.Dot(_world.Gravity.AccelerationAt(vehicle.ReferenceBody, vehicle.Position, step.Now), upward);
            double vertical = gravity + (Rate(in memory, surface.RadarAltitude) - verticalSpeed) / law.VerticalTimeConstant;
            Vector3d acceleration = ThrustTilt.Limited(upward * vertical - horizontal / law.HorizontalTimeConstant, upward, law.MaxTilt);
            command = step.Input.Commanded(_thrust.Throttle(vehicle, acceleration.Magnitude * vehicle.Mass, step.MaxThrust), AttitudeMode.HoldDirection, acceleration)
                .WithGear(GearCommand.Deploy);
            return false;
        }

        public ProgramStatus Status(IVehicleReader vehicle, in DescentMemory memory, double now)
        {
            _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
            return ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Active, memory.Phase, ProgramStatusKind.RateOfDescent,
                Rate(in memory, surface.RadarAltitude), surface.RadarAltitude, double.NaN, -1);
        }

        /// <summary>The commanded vertical speed (negative down) at <paramref name="radarAltitude"/>, with the pilot's trim, m/s.</summary>
        double Rate(in DescentMemory memory, double radarAltitude)
        {
            DescentTerminal law = _settings.Terminal;
            double rate = radarAltitude > law.RateSwitchAltitude ? law.UpperRate : law.LowerRate;
            return System.Math.Min(-law.MinimumDescentRate, -rate + memory.RateTrim);
        }

        bool TouchedDown(VehicleId vehicle)
        {
            if (!_world.Touchdowns.TryGetContact(vehicle, out IGroundContactReader contact))
            {
                return false;
            }

            for (int i = 0; i < contact.Count; i++)
            {
                ContactPointLoad point = contact[i];
                if (point.Element == ContactElement.Hull || point.Compression > _settings.Terminal.ContactStroke)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

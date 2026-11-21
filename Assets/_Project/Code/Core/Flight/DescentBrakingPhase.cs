using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// BRAKING (<see cref="IBrakingGuidance"/>; brief §D): one corrector cycle to the high gate at the trimmed throttle each step,
    /// steering on its solution; the trim (while t_go is over <see cref="BrakingGuidanceSettings.TrimUntil"/>) moves the throttle
    /// toward the one that removes the downrange miss, at most <see cref="BrakingGuidanceSettings.TrimRate"/> per second, within [the
    /// engines' minimum, 1]. Wanting more than full for <see cref="DescentTimings.SaturationAbort"/> →
    /// <see cref="ProgramOutcome.SiteUnreachable"/>, as is a solution unusable (<see cref="IBrakingGuidance.IsUsable"/>) for
    /// <see cref="BrakingGuidanceSettings.DivergedCycles"/> cycles in a row (meanwhile the last usable one is held). The gate is reached at t_go ≤ <see cref="DescentSettings.GateArrivalTime"/>.
    /// </summary>
    public sealed class DescentBrakingPhase : IDescentPhase
    {
        readonly IBrakingGuidance _braking;
        readonly IDescentSiteGeometry _geometry;
        readonly IDescentThrust _thrust;
        readonly ISurfaceReadouts _surface;
        readonly DescentSettings _settings;

        public DescentBrakingPhase(IBrakingGuidance braking, IDescentSiteGeometry geometry, IDescentThrust thrust, ISurfaceReadouts surface, DescentSettings settings)
        {
            _surface = surface;
            _braking = braking;
            _geometry = geometry;
            _thrust = thrust;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.DescentBraking;

        /// <summary>PDI: the time, the sensed Δv the Δv used counts from, and the nominal throttle.</summary>
        public void Enter(in DescentStep step, ref DescentMemory memory)
        {
            memory.PdiTime = step.Now;
            memory.SensedAtPdi = step.Vehicle.SensedDeltaV;
            memory.SensedLast = step.Vehicle.SensedDeltaV;
            memory.BrakingThrottle = _settings.BrakingThrottle;
        }

        public bool Step(in DescentStep step, ref DescentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            FlightProgramState program = step.Program;
            double now = step.Now;
            BrakingGuidanceSettings law = _settings.Braking;
            double throttle = memory.BrakingThrottle;
            memory.BrakingSteps++;
            if (!_thrust.TryBurnStage(vehicle, throttle, out BurnStage stage))
            {
                program.Release(ProgramOutcome.SiteUnreachable, ProgramReport.Of(FlightProgramId.Descent, memory.DeltaVUsed));
                command = step.Input.Commanded(0, AttitudeMode.HoldDirection, vehicle.Position);
                return false;
            }

            var navigation = new NavigationState(vehicle.ReferenceBody, now, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            PoweredGuidanceMemory guidance = program.Guidance;
            BrakingGate gate = _geometry.HighGate(in memory, now + System.Math.Max(0.0, guidance.TimeToGo));
            PoweredGuidanceMemory previous = guidance;
            guidance = _braking.Cycle(in guidance, in navigation, in gate, in stage);
            if (!_braking.IsUsable(in guidance))
            {
                // Diverged (t_go non-finite or negative): never fly it. Hold the last solution and throttle; after k cycles in a row
                // the gate is out of reach from here (behind, or the corrector cannot solve it).
                memory.DivergedSteps++;
                if (memory.DivergedSteps >= law.DivergedCycles)
                {
                    program.Release(ProgramOutcome.SiteUnreachable, ProgramReport.Of(FlightProgramId.Descent, memory.DeltaVUsed));
                }

                Vector3d held = _braking.IsConverged(in previous) && _braking.IsUsable(in previous)
                    ? _braking.Steering(in previous, now)
                    : -_geometry.SurfaceVelocity(vehicle, out _);
                command = step.Input.Commanded(_thrust.Throttle(vehicle, throttle * step.MaxThrust, step.MaxThrust), AttitudeMode.HoldDirection, held)
                    .WithGear(GearCommand.Deploy);
                return false;
            }

            memory.DivergedSteps = 0;
            bool steers = _braking.IsConverged(in guidance);
            if (steers && guidance.Status == PoweredGuidanceStatus.Active && guidance.TimeToGo > law.TrimUntil)
            {
                double wanted = _braking.TrimmedThrottle(throttle, _braking.Miss(in guidance, in gate), in guidance, in navigation, in gate);
                bool saturated = !(wanted <= 1.0);
                memory.SaturatedSteps += saturated ? 1 : 0;
                memory.SaturatedSince = saturated ? (double.IsNaN(memory.SaturatedSince) ? now : memory.SaturatedSince) : double.NaN;
                if (saturated && now - memory.SaturatedSince > _settings.Timings.SaturationAbort)
                {
                    // The gate is out of reach at full thrust: hand back with the engine as it is (brief §D guard, "abort prompt").
                    program.Release(ProgramOutcome.SiteUnreachable, ProgramReport.Of(FlightProgramId.Descent, memory.DeltaVUsed));
                    command = step.Input.Commanded(1.0, AttitudeMode.HoldDirection, _braking.Steering(in guidance, now));
                    return false;
                }

                double rate = law.TrimRate * step.Context.DeltaTime;
                throttle = MathD.Clamp(MathD.Clamp(wanted, throttle - rate, throttle + rate), _thrust.MinimumThrottle(vehicle), 1.0);
            }

            memory.BrakingThrottle = throttle;
            memory.TimeToGo = guidance.TimeToGo;
            program.Guidance = guidance;
            Vector3d direction = steers ? _braking.Steering(in guidance, now) : -_geometry.SurfaceVelocity(vehicle, out _);
            command = step.Input.Commanded(_thrust.Throttle(vehicle, throttle * step.MaxThrust, step.MaxThrust), AttitudeMode.HoldDirection, direction)
                .WithGear(GearCommand.Deploy);
            return steers && guidance.TimeToGo <= _settings.GateArrivalTime;
        }

        public ProgramStatus Status(IVehicleReader vehicle, in DescentMemory memory, double now) => DescentStatus.SiteAhead(vehicle, in memory, now, _geometry, _surface);
    }
}

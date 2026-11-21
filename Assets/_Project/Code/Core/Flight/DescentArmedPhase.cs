using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// ARMED (brief §D "PDI rule"; UX §7.5): PDI is the first instant at which braking at the nominal throttle from there meets the
    /// high gate; it is predicted along the coast (<see cref="IPdiPredictor"/>) every <see cref="DescentTimings.PdiRefresh"/> for
    /// the countdown. Legs deploy at PDI − <see cref="DescentTimings.LegDeployLead"/>; from PDI − <see cref="DescentTimings.ActiveLead"/>
    /// the hold is flown off rails, pointing where PDI will thrust; at PDI (the braking solution from here converged with its miss
    /// ≤ 0) it hands over to BRAKING with the nominal throttle.
    /// </summary>
    public sealed class DescentArmedPhase : IDescentPhase
    {
        readonly IPdiPredictor _pdi;
        readonly IBrakingGuidance _braking;
        readonly IDescentSiteGeometry _geometry;
        readonly IDescentThrust _thrust;
        readonly DescentEnvironment _world;
        readonly DescentSettings _settings;

        public DescentArmedPhase(IPdiPredictor pdi, IBrakingGuidance braking, IDescentSiteGeometry geometry, IDescentThrust thrust, DescentEnvironment world,
            DescentSettings settings)
        {
            _world = world;
            _pdi = pdi;
            _braking = braking;
            _geometry = geometry;
            _thrust = thrust;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.DescentArmed;

        public void Enter(in DescentStep step, ref DescentMemory memory)
        {
            memory.PdiTime = double.NaN;
            memory.PdiCheckedAt = double.NegativeInfinity;
        }

        public bool Step(in DescentStep step, ref DescentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            double now = step.Now;
            memory.Downrange = _geometry.ApproachDirection(vehicle.State, in memory, now);
            if (now - memory.PdiCheckedAt >= _settings.Timings.PdiRefresh)
            {
                // From the last prediction's neighbourhood first (it moves little between refreshes), the whole orbit only if that fails.
                double last = memory.PdiTime;
                double from = !double.IsNaN(last) && last > now ? System.Math.Max(0.0, last - now - _settings.Timings.ActiveLead) : 0.0;
                memory.PdiTime = _pdi.Predict(vehicle, in memory, now, from);
                memory.PdiTime = double.IsNaN(memory.PdiTime) && from > 0 ? _pdi.Predict(vehicle, in memory, now, 0.0) : memory.PdiTime;
                memory.PdiCheckedAt = now;
            }

            Vector3d direction = -_geometry.SurfaceVelocity(vehicle, out _);
            bool near = !double.IsNaN(memory.PdiTime) && now >= memory.PdiTime - _settings.Timings.ActiveLead;
            if (!near || !_thrust.TryBurnStage(vehicle, _settings.BrakingThrottle, out BurnStage stage))
            {
                if (!Falling(vehicle))
                {
                    command = step.Input.Commanded(0, AttitudeMode.HoldDirection, direction);
                    return false;
                }

                // Low on a falling path: never coast engine-off. Hold the vertical speed at 0 (no cut when it is reached: no on/off
                // cycling); with no PDI before the free fall would reach the ground, let go with the hover running (brief §D guard).
                command = Arrest(in step);
                _world.Surface.TryGet(vehicle.Id, 0.0, out Contact.SurfaceReadout surface);
                if (double.IsNaN(memory.PdiTime) || memory.PdiTime - now > surface.TimeToImpact)
                {
                    // No PDI, or one past the ground (the coast the scan follows ignores the terrain): out of reach from here.
                    step.Program.Release(ProgramOutcome.SiteUnreachable, ProgramReport.Of(FlightProgramId.Descent, memory.DeltaVUsed));
                }

                return false;
            }

            // Near PDI: the braking solution from here, kept warm from step to step; the hold points where PDI will thrust.
            FlightProgramState program = step.Program;
            PoweredGuidanceMemory solution = _pdi.SolveAt(vehicle.ReferenceBody, vehicle.State, now, vehicle.SensedDeltaV, in memory, in stage, program.Guidance,
                out double miss);
            bool converged = _braking.IsConverged(in solution);
            program.Guidance = converged ? solution : default;
            direction = converged ? _braking.Steering(in solution, now) : direction;
            if (converged && miss <= 0)
            {
                // PDI (brief §D: the program owns the PDI timing): braking at the nominal throttle from now meets the gate.
                memory.TimeToGo = solution.TimeToGo;
                command = step.Input.Commanded(_settings.BrakingThrottle, AttitudeMode.HoldDirection, direction).WithGear(GearCommand.Deploy).HoldingActively();
                return true;
            }

            command = step.Input.Commanded(0, AttitudeMode.HoldDirection, direction).HoldingActively();
            if (now >= memory.PdiTime - _settings.Timings.LegDeployLead)
            {
                command = command.WithGear(GearCommand.Deploy);
            }

            return false;
        }

        /// <summary>
        /// True below <see cref="DescentSettings.EngageAltitude"/> on a path whose periapsis is under the datum — a fall, not an orbit's
        /// descent to a low periapsis: there ARMED never coasts with the engine off (engaged low without a PDI near, a coast is a free
        /// fall).
        /// </summary>
        bool Falling(IVehicleReader vehicle)
        {
            double radius = _world.Bodies.Get(vehicle.ReferenceBody).Radius;
            return vehicle.Position.Magnitude - radius < _settings.EngageAltitude && _world.PeriapsisRadius(vehicle) < radius;
        }

        /// <summary>
        /// The hold for <see cref="Falling"/>: thrust straight up for g plus the vertical speed driven to 0 on TERMINAL's vertical time
        /// constant (rising, the throttle falls to the engines' minimum, never 0).
        /// </summary>
        ControlInput Arrest(in DescentStep step)
        {
            IVehicleReader vehicle = step.Vehicle;
            double sink = -Vector3d.Dot(_geometry.SurfaceVelocity(vehicle, out Vector3d up), up);
            double gravity = -Vector3d.Dot(_world.Gravity.AccelerationAt(vehicle.ReferenceBody, vehicle.Position, step.Now), up);
            double acceleration = gravity + sink / _settings.Terminal.VerticalTimeConstant;
            return step.Input.Commanded(_thrust.Throttle(vehicle, acceleration * vehicle.Mass, step.MaxThrust), AttitudeMode.HoldDirection, up)
                .HoldingActively();
        }

        public ProgramStatus Status(IVehicleReader vehicle, in DescentMemory memory, double now) =>
            ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Armed, ProgramPhase.DescentArmed, ProgramStatusKind.PdiIn, memory.PdiTime - now,
                _geometry.SiteRange(vehicle, in memory, now), double.NaN, -1);
    }
}

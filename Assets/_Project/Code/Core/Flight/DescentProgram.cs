using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT, the powered-descent program (flight-dynamics brief §D "descent program"; UX §7.5): from a low periapsis over an
    /// airless body to touchdown at the target site. Pure: its memory is <see cref="FlightProgramState.Descent"/> (saved on the
    /// vehicle). Frame: the site frame (up, downrange) turning with the body; surface-relative velocity v_s = v − ω × r.
    /// <list type="number">
    /// <item><b>Site</b>: the vehicle's target when it is a site on its reference body (<see cref="PlanTarget.ForSite"/>; a
    /// redesignation moves it); else a point on the current ground track a braking half-time past periapsis (UX §7.4 "landing on
    /// track"). Its height is the terrain's (<see cref="Terrain.ITerrainModel"/>). The approach direction is the ground track's at the
    /// site, frozen at PDI; the gates lie uprange along it.</item>
    /// <item><b>ARMED</b>: PDI is the first instant the constant-deceleration time-to-go t̂ = 2R_go/(v_h + v_h,gate) needs the
    /// braking throttle (0.90) under the ZEM/ZEV law to the high gate (brief §D "PDI rule": the program owns the PDI timing). It
    /// is predicted along the coast for the countdown; legs deploy at PDI − 30 s; the hold is flown off rails from PDI − 120 s,
    /// pointing where PDI will thrust.</item>
    /// <item><b>BRAKING</b>: <see cref="ZemZev"/> (its free-fall form, the coast from the gravity model) to the high gate on a
    /// fixed arrival time — at PDI the least-thrust arrival (≈ the braking throttle by the PDI rule, Apollo's 10 % throttle
    /// margin), then counting down; t_go ≥ 1 s (re-solving t_go every step for a constant 0.9 throttle drifts: braking harder
    /// than the profile pushes the arrival out until the solution jumps); the engine never goes below its minimum throttle (the
    /// feedback absorbs the excess). Required throttle above full for 3 s → <see cref="ProgramOutcome.SiteUnreachable"/>.</item>
    /// <item><b>APPROACH</b>: the same law to the low gate on a fixed arrival time (t_go from the constant-deceleration estimate at
    /// the high gate, then counting down: Apollo P64's quadratic approach), the thrust's tilt held under 45°; redesignation
    /// (<see cref="IDescentCommands"/>) moves the site within the reachable footprint.</item>
    /// <item><b>TERMINAL</b>: <see cref="DescentTerminal"/>'s law: v_z,ref −1.5 → −1.0 m/s at 15 m radar altitude plus the pilot's
    /// trim; a_z = (v_z,ref − v_z)/τ_v + g, a_h = −v_h/τ_h, tilt ≤ 15°, upright.</item>
    /// <item><b>CONTACT</b>: the first pad stroke past 0.02 m cuts the engine (brief §D, Apollo's default); the program waits for
    /// the contact model's settling.</item>
    /// <item><b>LANDED</b>: settled — the program completes with the touchdown report's outcome (Landed, LandedHard, TippedOver;
    /// destruction ends it as VehicleLost), Δv used from PDI and the distance from the site in its report.</item>
    /// </list>
    /// </summary>
    public sealed class DescentProgram : IFlightProgram
    {
        static readonly ProgramPhase[] DescentPhases =
        {
            ProgramPhase.DescentArmed, ProgramPhase.DescentBraking, ProgramPhase.DescentApproach, ProgramPhase.DescentTerminal,
            ProgramPhase.DescentContact, ProgramPhase.DescentLanded,
        };

        /// <summary>Bisection steps on t_go (2⁻⁴⁰ of the bracket).</summary>
        const int Bisections = 40;

        /// <summary>The t_go floor (brief: t_go ≥ 1 s), and BRAKING's search window about the last t_go (back, forward), s.</summary>
        const double MinimumTimeToGo = 1.0, TimeToGoWindow = 120.0, TimeToGoSlack = 20.0;

        /// <summary>
        /// BRAKING re-solves its steady arrival while more than this is left, s; then it counts down (near the gate the jerk ratio's
        /// minimum slides toward short arrivals and the law would saturate).
        /// </summary>
        const double SteadyUntil = 300.0;

        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly DescentEnvironment _world;
        readonly ProgramVehicleServices _vehicles;
        readonly DescentSettings _settings;

        public DescentProgram(IUniverseReader universe, IFlightPlanReader plans, DescentEnvironment world, ProgramVehicleServices vehicles,
            DescentSettings settings)
        {
            _universe = universe;
            _plans = plans;
            _world = world;
            _vehicles = vehicles;
            _settings = settings;
        }

        public FlightProgramId Id => FlightProgramId.Descent;

        public IReadOnlyList<ProgramPhase> Phases => DescentPhases;

        public ProgramRefusal Availability(IVehicleReader vehicle, in ControlInput input)
        {
            if (vehicle.Situation != Situation.Flying && vehicle.Situation != Situation.Coasting)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NotFlying);
            }

            if (!_vehicles.Authority.HasAuthority(vehicle.Id))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoAttitudeControl);
            }

            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _world.Bodies.Get(body);
            if (definition.Atmosphere.HasAtmosphere)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NotAirless, double.NaN, double.NaN, body);
            }

            PlanTarget target = _plans.TargetOf(vehicle.Id);
            if (target.IsSite && target.Body != body)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.SiteOnAnotherBody, double.NaN, double.NaN, target.Body);
            }

            double mu = definition.GravitationalParameter;
            double radius = definition.Radius;
            double periapsis = Periapsis(vehicle.State, mu) - radius;
            double altitude = vehicle.Position.Magnitude - radius;
            if (periapsis > _settings.EngagePeriapsisAltitude && altitude > _settings.EngageAltitude)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.PeriapsisTooHigh, periapsis, _settings.EngagePeriapsisAltitude, body);
            }

            if (!HasLegs(vehicle))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoLegs);
            }

            if (!TryGetStage(vehicle.Id, out StageSummary stage))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoEngine);
            }

            double mass = vehicle.Mass;
            double gravity = mu / vehicle.Position.SqrMagnitude;
            double thrustToWeight = stage.Thrust / (mass * gravity);
            if (thrustToWeight < _settings.MinimumThrustToWeight)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.ThrustToWeightLow, thrustToWeight, _settings.MinimumThrustToWeight, body);
            }

            double minimum = _vehicles.Modules.MinimumThrottle(vehicle.Parts);
            double hover = 1.0 / thrustToWeight;
            if (minimum > hover)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.MinimumThrottleAboveHover, minimum, hover, body);
            }

            double needed = GroundSpeed(vehicle.State, mu, body) * (1.0 + _settings.DeltaVMargin);
            return stage.DeltaV < needed ? ProgramRefusal.Of(ProgramRefusalKind.DeltaVShort, needed, stage.DeltaV, body) : ProgramRefusal.None;
        }

        public ProgramStatus Status(IVehicleReader vehicle, IFlightProgramReader program)
        {
            DescentMemory memory = program.Descent;
            double now = _universe.Time;
            double range = SiteRange(vehicle, in memory, now);
            switch (memory.Phase)
            {
                case ProgramPhase.None:
                case ProgramPhase.DescentArmed:
                    return ProgramStatus.Running(Id, ProgramState.Armed, ProgramPhase.DescentArmed, ProgramStatusKind.PdiIn, memory.PdiTime - now, range,
                        double.NaN, -1);
                case ProgramPhase.DescentTerminal:
                    _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
                    return ProgramStatus.Running(Id, ProgramState.Active, memory.Phase, ProgramStatusKind.RateOfDescent, TerminalRate(in memory, surface.RadarAltitude),
                        surface.RadarAltitude, double.NaN, -1);
                case ProgramPhase.DescentContact:
                case ProgramPhase.DescentLanded:
                    return ProgramStatus.Running(Id, ProgramState.Active, memory.Phase, ProgramStatusKind.Contact, memory.SinkAtContact, double.NaN, double.NaN, -1);
                default:
                    _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout readout);
                    return ProgramStatus.Running(Id, ProgramState.Active, memory.Phase, ProgramStatusKind.SiteAhead, range, memory.TimeToGo, readout.HoverTime, -1);
            }
        }

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            double now = context.Time;
            DescentMemory memory = program.Descent;
            if (memory.Phase == ProgramPhase.None)
            {
                memory = Start(vehicle, now);
            }

            int clicks = input.DescentTrimClicks - program.TrimClicksConsumed;
            program.TrimClicksConsumed = input.DescentTrimClicks;
            if (memory.Phase == ProgramPhase.DescentTerminal)
            {
                memory.RateTrim += clicks * _settings.Terminal.TrimStep;
            }

            FollowTarget(vehicle.Id, ref memory);
            if (memory.Phase != ProgramPhase.DescentArmed)
            {
                Vector3d sensed = vehicle.SensedDeltaV;
                memory.DeltaVUsed += (sensed - memory.SensedLast).Magnitude;
                memory.SensedLast = sensed;
            }

            _vehicles.Telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry);
            double maxThrust = MaxThrust(vehicle, in telemetry);
            ControlInput command;
            switch (memory.Phase)
            {
                case ProgramPhase.DescentArmed:
                    command = Armed(vehicle, in input, ref memory, maxThrust, now);
                    break;
                case ProgramPhase.DescentBraking:
                case ProgramPhase.DescentApproach:
                    command = Guided(vehicle, in input, program, ref memory, maxThrust, in context);
                    break;
                case ProgramPhase.DescentTerminal:
                    command = Terminal(vehicle, in input, ref memory, maxThrust, now);
                    break;
                default:
                    command = Contact(vehicle, in input, program, ref memory);
                    break;
            }

            if (program.Engaged)
            {
                program.Descent = memory;
            }

            return command;
        }

        /// <summary>The first run: the body, the site, the approach direction and the first PDI prediction.</summary>
        DescentMemory Start(IVehicleReader vehicle, double now)
        {
            var memory = new DescentMemory
            {
                Phase = ProgramPhase.DescentArmed,
                Body = vehicle.ReferenceBody,
                SaturatedSince = double.NaN,
                PdiTime = double.NaN,
                PdiCheckedAt = double.NegativeInfinity,
                ContactTime = double.NaN,
            };

            PlanTarget target = _plans.TargetOf(vehicle.Id);
            if (target.IsSite && target.Body == vehicle.ReferenceBody)
            {
                memory.SiteLatitude = target.Latitude;
                memory.SiteLongitude = target.Longitude;
            }
            else
            {
                GeodeticCoordinate onTrack = SiteOnTrack(vehicle, now);
                memory.SiteLatitude = onTrack.Latitude;
                memory.SiteLongitude = onTrack.Longitude;
            }

            memory.Downrange = ApproachDirection(vehicle.State, in memory, now);
            return memory;
        }

        /// <summary>A redesignated site (the target moved) is flown to from this step; the approach direction stays.</summary>
        void FollowTarget(VehicleId vehicle, ref DescentMemory memory)
        {
            PlanTarget target = _plans.TargetOf(vehicle);
            if (target.IsSite && target.Body == memory.Body)
            {
                memory.SiteLatitude = target.Latitude;
                memory.SiteLongitude = target.Longitude;
            }
        }

        ControlInput Armed(IVehicleReader vehicle, in ControlInput input, ref DescentMemory memory, double maxThrust, double now)
        {
            memory.Downrange = ApproachDirection(vehicle.State, in memory, now);
            if (now - memory.PdiCheckedAt >= _settings.Timings.PdiRefresh)
            {
                memory.PdiTime = PredictPdi(vehicle, in memory, maxThrust, now);
                memory.PdiCheckedAt = now;
            }

            double estimate = EstimateTimeToGo(vehicle.State, in memory, _settings.HighGate, now);
            bool near = !double.IsNaN(memory.PdiTime) && now >= memory.PdiTime - _settings.Timings.ActiveLead;
            if (near)
            {
                estimate = SteadyArrival(vehicle, in memory, now, estimate);
            }

            Vector3d acceleration = Law(vehicle.ReferenceBody, vehicle.State, in memory, _settings.HighGate, now, estimate);
            double required = near ? acceleration.Magnitude * vehicle.Mass / maxThrust : 0.0;
            ControlInput command = input.Commanded(0, AttitudeMode.HoldDirection, acceleration);
            if (!double.IsNaN(memory.PdiTime) && now >= memory.PdiTime - _settings.Timings.LegDeployLead)
            {
                command = command.WithGear(GearCommand.Deploy);
            }

            if (required >= _settings.BrakingThrottle)
            {
                // PDI (brief §D rule): the estimate needs the braking throttle now. Legs go down if they are not yet.
                memory.Phase = ProgramPhase.DescentBraking;
                memory.PdiTime = now;
                memory.SensedAtPdi = vehicle.SensedDeltaV;
                memory.SensedLast = vehicle.SensedDeltaV;
                memory.TimeToGo = estimate;
                return input.Commanded(_settings.BrakingThrottle, AttitudeMode.HoldDirection, acceleration).WithGear(GearCommand.Deploy).HoldingActively();
            }

            return near ? command.HoldingActively() : command;
        }

        ControlInput Guided(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, ref DescentMemory memory, double maxThrust, in StepContext context)
        {
            double now = context.Time;
            bool braking = memory.Phase == ProgramPhase.DescentBraking;
            DescentGate gate = braking ? _settings.HighGate : _settings.LowGate;
            double mass = vehicle.Mass;
            double timeToGo = braking && memory.TimeToGo > SteadyUntil
                ? SteadyArrival(vehicle, in memory, now, memory.TimeToGo - context.DeltaTime)
                : System.Math.Max(MinimumTimeToGo, memory.TimeToGo - context.DeltaTime);
            memory.BrakingSteps += braking ? 1 : 0;

            memory.TimeToGo = timeToGo;
            Vector3d acceleration = Law(vehicle.ReferenceBody, vehicle.State, in memory, gate, now, timeToGo);
            double required = acceleration.Magnitude * mass / maxThrust;
            if (braking)
            {
                bool saturated = required > 1.0;
                memory.SaturatedSteps += saturated ? 1 : 0;
                memory.SaturatedSince = saturated ? (double.IsNaN(memory.SaturatedSince) ? now : memory.SaturatedSince) : double.NaN;
                if (saturated && now - memory.SaturatedSince > _settings.Timings.SaturationAbort)
                {
                    // The site is out of reach: hand back with the engine as it is (brief §D guard, "abort prompt").
                    program.Release(ProgramOutcome.SiteUnreachable, ProgramReport.Of(FlightProgramId.Descent, memory.DeltaVUsed));
                    return input.Commanded(1.0, AttitudeMode.HoldDirection, acceleration);
                }
            }
            else
            {
                acceleration = Tilted(acceleration, vehicle.Position.Normalized, gate.MaxTilt);
            }

            _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
            if (timeToGo <= _settings.GateArrivalTime || (!braking && surface.RadarAltitude <= _settings.LowGate.Height))
            {
                if (braking)
                {
                    memory.Phase = ProgramPhase.DescentApproach;
                    memory.TimeToGo = ApproachTimeToGo(vehicle.State, in memory, now);
                }
                else
                {
                    memory.Phase = ProgramPhase.DescentTerminal;
                }
            }

            return input.Commanded(Throttle(vehicle, acceleration.Magnitude * mass, maxThrust), AttitudeMode.HoldDirection, acceleration)
                .WithGear(GearCommand.Deploy);
        }

        ControlInput Terminal(IVehicleReader vehicle, in ControlInput input, ref DescentMemory memory, double maxThrust, double now)
        {
            if (TouchedDown(vehicle.Id))
            {
                memory.Phase = ProgramPhase.DescentContact;
                memory.ContactTime = now;
                memory.SinkAtContact = -Vector3d.Dot(SurfaceVelocity(vehicle, out Vector3d up), up);
                return input.Commanded(0, AttitudeMode.HoldDirection, vehicle.Position).WithGear(GearCommand.Deploy);
            }

            _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
            Vector3d surfaceVelocity = SurfaceVelocity(vehicle, out Vector3d upward);
            double verticalSpeed = Vector3d.Dot(surfaceVelocity, upward);
            Vector3d horizontal = surfaceVelocity - upward * verticalSpeed;
            DescentTerminal law = _settings.Terminal;
            // Gravity's pull along the local vertical (the surface's centripetal term, ~1e-5 of it on the Moon, is left to the feedback).
            double gravity = -Vector3d.Dot(_world.Gravity.AccelerationAt(vehicle.ReferenceBody, vehicle.Position, now), upward);
            double vertical = gravity + (TerminalRate(in memory, surface.RadarAltitude) - verticalSpeed) / law.VerticalTimeConstant;
            Vector3d acceleration = Tilted(upward * vertical - horizontal / law.HorizontalTimeConstant, upward, law.MaxTilt);
            return input.Commanded(Throttle(vehicle, acceleration.Magnitude * vehicle.Mass, maxThrust), AttitudeMode.HoldDirection, acceleration)
                .WithGear(GearCommand.Deploy);
        }

        ControlInput Contact(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, ref DescentMemory memory)
        {
            ControlInput command = input.Commanded(0, AttitudeMode.HoldDirection, vehicle.Position);
            if (vehicle.Situation != Situation.Landed || !_world.Touchdowns.TryGetLastTouchdown(vehicle.Id, out TouchdownReport report) || report.Time < memory.ContactTime - 1.0)
            {
                return command;
            }

            memory.Phase = ProgramPhase.DescentLanded;
            ProgramOutcome outcome = report.Outcome == TouchdownOutcome.Landed ? ProgramOutcome.Landed
                : report.Outcome == TouchdownOutcome.HardLanding ? ProgramOutcome.LandedHard
                : report.Outcome == TouchdownOutcome.Tipped ? ProgramOutcome.TippedOver
                : ProgramOutcome.VehicleLost;
            program.Release(outcome, new ProgramReport(Id, 0, memory.DeltaVUsed, SiteDistance(vehicle, in memory, _universe.Time), Vector3d.Zero));
            return command;
        }

        /// <summary>
        /// BRAKING's arrival time: the t that makes the law's profile most nearly constant-thrust — the minimum of the jerk ratio
        /// |ȧ(t)|·t/|a(t)| (the linear profile a(τ) = a + ȧτ changes by that share over the arrival) — by golden section on
        /// [<paramref name="around"/> − <see cref="TimeToGoWindow"/>, <paramref name="around"/> + <see cref="TimeToGoSlack"/>]. For a
        /// straight stop it is the constant-deceleration time (brief §D's estimate); the energy-optimal law at any other t starts weak
        /// and ends saturated (or the reverse). Re-solved every step it moves with the clock when the vehicle flies the profile.
        /// </summary>
        double SteadyArrival(IVehicleReader vehicle, in DescentMemory memory, double now, double around)
        {
            double low = System.Math.Max(MinimumTimeToGo, around - TimeToGoWindow), high = System.Math.Max(low + 1.0, around + TimeToGoSlack);
            const double golden = 0.6180339887498949;
            double x1 = high - golden * (high - low), x2 = low + golden * (high - low);
            double f1 = Jerk(vehicle, in memory, now, x1), f2 = Jerk(vehicle, in memory, now, x2);
            for (int i = 0; i < Bisections; i++)
            {
                if (f1 < f2)
                {
                    high = x2;
                    x2 = x1;
                    f2 = f1;
                    x1 = high - golden * (high - low);
                    f1 = Jerk(vehicle, in memory, now, x1);
                }
                else
                {
                    low = x1;
                    x1 = x2;
                    f1 = f2;
                    x2 = low + golden * (high - low);
                    f2 = Jerk(vehicle, in memory, now, x2);
                }
            }

            return 0.5 * (low + high);
        }

        /// <summary>|ȧ|·t/|a| of the high-gate law for an arrival in <paramref name="timeToGo"/>.</summary>
        double Jerk(IVehicleReader vehicle, in DescentMemory memory, double now, double timeToGo)
        {
            GateState(in memory, _settings.HighGate, now + timeToGo, out Vector3d position, out Vector3d velocity);
            StateVector fall = _world.Gravity.Coast(vehicle.ReferenceBody, vehicle.State, now, timeToGo);
            double a = ZemZev.FromFreeFall(position, velocity, fall.Position, fall.Velocity, timeToGo).Magnitude;
            double rate = ZemZev.RateFromFreeFall(position, velocity, fall.Position, fall.Velocity, timeToGo).Magnitude;
            return a > 0 ? rate * timeToGo / a : double.PositiveInfinity;
        }

        double Need(IVehicleReader vehicle, in DescentMemory memory, double now, double timeToGo) =>
            Law(vehicle.ReferenceBody, vehicle.State, in memory, _settings.HighGate, now, timeToGo).Magnitude;

        /// <summary>
        /// The ZEM/ZEV thrust acceleration to <paramref name="gate"/> at now + t_go, recomputed every step (brief §D), with the free
        /// fall from the gravity model's own coast (<see cref="ZemZev.FromFreeFall"/>: the braking arc is too long for a constant g).
        /// </summary>
        Vector3d Law(BodyId body, StateVector state, in DescentMemory memory, DescentGate gate, double now, double timeToGo)
        {
            GateState(in memory, gate, now + timeToGo, out Vector3d position, out Vector3d velocity);
            StateVector fall = _world.Gravity.Coast(body, state, now, timeToGo);
            return ZemZev.FromFreeFall(position, velocity, fall.Position, fall.Velocity, timeToGo);
        }

        /// <summary>The gate's inertial position and velocity at <paramref name="time"/> (it turns with the body).</summary>
        void GateState(in DescentMemory memory, DescentGate gate, double time, out Vector3d position, out Vector3d velocity)
        {
            Vector3d site = SitePosition(in memory, time);
            Vector3d up = site.Normalized;
            Vector3d downrange = _world.Frames.BodyFixedToInertial(memory.Body, time).Rotate(memory.Downrange);
            position = site + up * gate.Height - downrange * gate.Uprange;
            velocity = downrange * gate.HorizontalSpeed + up * gate.VerticalSpeed + _world.Frames.RotationVelocityAt(memory.Body, position);
        }

        /// <summary>
        /// The constant-deceleration time-to-go to <paramref name="gate"/> (brief §D): 2·R_go/(v_h + v_h,gate), R_go the distance
        /// to the gate now, v_h the surface-relative horizontal speed; at least 1 s.
        /// </summary>
        double EstimateTimeToGo(StateVector state, in DescentMemory memory, DescentGate gate, double now)
        {
            GateState(in memory, gate, now, out Vector3d position, out _);
            Vector3d up = state.Position.Normalized;
            Vector3d surface = state.Velocity - _world.Frames.RotationVelocityAt(memory.Body, state.Position);
            double horizontal = (surface - up * Vector3d.Dot(surface, up)).Magnitude;
            return System.Math.Max(MinimumTimeToGo, 2.0 * (position - state.Position).Magnitude / System.Math.Max(1e-3, horizontal + gate.HorizontalSpeed));
        }

        /// <summary>
        /// APPROACH's arrival time: the shorter of the constant-deceleration estimates on the horizontal (2·R_h/(v_h + v_h,gate)) and the
        /// vertical (2·Δh/(|v_z| + |v_z,gate|)) — the descent, not the range, sets a short approach, and every second hovering costs
        /// g·1 s of Δv (measured: the horizontal estimate alone gave 154 s against 121 s).
        /// </summary>
        double ApproachTimeToGo(StateVector state, in DescentMemory memory, double now)
        {
            DescentGate gate = _settings.LowGate;
            GateState(in memory, gate, now, out Vector3d position, out _);
            Vector3d up = state.Position.Normalized;
            Vector3d surface = state.Velocity - _world.Frames.RotationVelocityAt(memory.Body, state.Position);
            double vertical = Vector3d.Dot(surface, up);
            double horizontal = (surface - up * vertical).Magnitude;
            Vector3d offset = position - state.Position;
            double drop = -Vector3d.Dot(offset, up);
            double range = (offset + up * drop).Magnitude;
            double byRange = 2.0 * range / System.Math.Max(1e-3, horizontal + gate.HorizontalSpeed);
            double byHeight = drop > 0 ? 2.0 * drop / System.Math.Max(1e-3, -vertical - gate.VerticalSpeed) : byRange;
            return System.Math.Max(MinimumTimeToGo, System.Math.Min(byRange, byHeight));
        }

        /// <summary>The first time along the coast the PDI rule holds, scanned at the prediction step; NaN within the scan's reach.</summary>
        double PredictPdi(IVehicleReader vehicle, in DescentMemory memory, double maxThrust, double now)
        {
            double mu = _world.Bodies.Get(vehicle.ReferenceBody).GravitationalParameter;
            StateVector state = vehicle.State;
            double radius = state.Position.Magnitude;
            double alpha = 2.0 / radius - state.Velocity.SqrMagnitude / mu;
            double horizon = alpha > 0 ? MathD.TwoPi / System.Math.Sqrt(mu * alpha * alpha * alpha) : 7200.0;
            double step = _settings.Timings.PdiScanStep;
            for (double t = 0; t <= horizon; t += step)
            {
                StateVector coasted = t > 0 ? _world.Gravity.Coast(vehicle.ReferenceBody, state, now, t) : state;
                double estimate = EstimateTimeToGo(coasted, in memory, _settings.HighGate, now + t);
                Vector3d acceleration = Law(vehicle.ReferenceBody, coasted, in memory, _settings.HighGate, now + t, estimate);
                if (acceleration.Magnitude * vehicle.Mass / maxThrust >= _settings.BrakingThrottle)
                {
                    return now + t;
                }
            }

            return double.NaN;
        }

        /// <summary>The ground track's direction at the site (orbit normal × site up), level, body-fixed.</summary>
        Vector3d ApproachDirection(StateVector state, in DescentMemory memory, double time)
        {
            Vector3d up = SitePosition(in memory, time).Normalized;
            Vector3d track = Vector3d.Cross(Vector3d.Cross(state.Position, state.Velocity), up);
            Vector3d level = (track - up * Vector3d.Dot(track, up)).Normalized;
            return _world.Frames.BodyFixedToInertial(memory.Body, time).Inverse.Rotate(level);
        }

        /// <summary>
        /// No site set (UX §7.4): the point on the ground track a braking half-time past periapsis — the periapsis found by a scan
        /// along the coast, the braking half-time v_p/(2·θ_b·a_max).
        /// </summary>
        GeodeticCoordinate SiteOnTrack(IVehicleReader vehicle, double now)
        {
            BodyId body = vehicle.ReferenceBody;
            double mu = _world.Bodies.Get(body).GravitationalParameter;
            StateVector state = vehicle.State;
            double alpha = 2.0 / state.Position.Magnitude - state.Velocity.SqrMagnitude / mu;
            double period = alpha > 0 ? MathD.TwoPi / System.Math.Sqrt(mu * alpha * alpha * alpha) : 7200.0;
            double best = double.PositiveInfinity, at = 0;
            for (double t = 0; t <= period; t += 10.0)
            {
                double r = _world.Gravity.Coast(body, state, now, t).Position.Magnitude;
                if (r < best)
                {
                    best = r;
                    at = t;
                }
            }

            StateVector periapsis = _world.Gravity.Coast(body, state, now, at);
            _world.Stages.Compute(vehicle.Id, _stage);
            double braking = _stage[0].Thrust > 0 ? 0.5 * periapsis.Velocity.Magnitude / (_settings.BrakingThrottle * _stage[0].Thrust / vehicle.Mass) : 0.0;
            StateVector site = _world.Gravity.Coast(body, state, now, at + braking);
            GeodeticCoordinate where = _world.Frames.ToGeodetic(body, site.Position, now + at + braking);
            return new GeodeticCoordinate(where.Latitude, where.Longitude, 0.0);
        }

        readonly StageSummary[] _stage = new StageSummary[8];

        bool TryGetStage(VehicleId vehicle, out StageSummary stage)
        {
            int count = _world.Stages.Compute(vehicle, _stage);
            for (int i = 0; i < count; i++)
            {
                if (_stage[i].CanFire && _stage[i].Thrust > 0)
                {
                    stage = _stage[i];
                    return true;
                }
            }

            stage = default;
            return false;
        }

        bool HasLegs(IVehicleReader vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_world.Gear.TryGetLeg(vehicle.Parts[i], out _, out _))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The running engines' vacuum thrust; before they light, the first stage that can fire.</summary>
        double MaxThrust(IVehicleReader vehicle, in VehicleTelemetrySnapshot telemetry) =>
            telemetry.MaxThrust > 0 ? telemetry.MaxThrust : TryGetStage(vehicle.Id, out StageSummary stage) ? stage.Thrust : 1.0;

        /// <summary>The throttle for <paramref name="thrust"/> N, within [the engines' minimum, 1] (the floor: never shut down).</summary>
        double Throttle(IVehicleReader vehicle, double thrust, double maxThrust)
        {
            double minimum = System.Math.Max(_vehicles.Modules.MinimumThrottle(vehicle.Parts), 1e-3);
            return MathD.Clamp(thrust / maxThrust, minimum, 1.0);
        }

        /// <summary><paramref name="acceleration"/> with its tilt from <paramref name="up"/> held under <paramref name="maxTilt"/> (the vertical share kept).</summary>
        static Vector3d Tilted(Vector3d acceleration, Vector3d up, double maxTilt)
        {
            double vertical = Vector3d.Dot(acceleration, up);
            Vector3d horizontal = acceleration - up * vertical;
            if (!(vertical > 0))
            {
                return up * System.Math.Max(vertical, 1e-6);
            }

            double limit = vertical * System.Math.Tan(maxTilt);
            double magnitude = horizontal.Magnitude;
            return magnitude > limit ? up * vertical + horizontal * (limit / magnitude) : acceleration;
        }

        double TerminalRate(in DescentMemory memory, double radarAltitude)
        {
            DescentTerminal law = _settings.Terminal;
            double rate = radarAltitude > law.RateSwitchAltitude ? law.UpperRate : law.LowerRate;
            return System.Math.Min(-0.1, -rate + memory.RateTrim);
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

        Vector3d SurfaceVelocity(IVehicleReader vehicle, out Vector3d up)
        {
            up = vehicle.Position.Normalized;
            return vehicle.Velocity - _world.Frames.RotationVelocityAt(vehicle.ReferenceBody, vehicle.Position);
        }

        Vector3d SitePosition(in DescentMemory memory, double time)
        {
            double height = _world.Terrain.HeightAt(memory.Body, new GeodeticCoordinate(memory.SiteLatitude, memory.SiteLongitude, 0.0));
            return _world.Frames.SurfacePosition(memory.Body, new GeodeticCoordinate(memory.SiteLatitude, memory.SiteLongitude, height), time);
        }

        double SiteRange(IVehicleReader vehicle, in DescentMemory memory, double time) =>
            memory.Phase == ProgramPhase.None ? double.NaN : (SitePosition(in memory, time) - vehicle.Position).Magnitude;

        /// <summary>The horizontal distance from the site to the point below the vehicle, m.</summary>
        double SiteDistance(IVehicleReader vehicle, in DescentMemory memory, double time)
        {
            Vector3d site = SitePosition(in memory, time);
            Vector3d below = vehicle.Position.Normalized * site.Magnitude;
            return (below - site).Magnitude;
        }

        static double Periapsis(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double p = h * h / mu;
            double e = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - p / a));
            return a > 0 ? a * (1 - e) : p / (1 + e);
        }

        /// <summary>
        /// The speed to kill to land: the surface-relative speed the vehicle would have at the datum in free fall,
        /// √(v_s² + 2μ(1/R − 1/r)) (vis-viva from here to the reference radius) — the ideal braking Δv, from orbit or from a hover.
        /// </summary>
        double GroundSpeed(StateVector state, double mu, BodyId body)
        {
            double radius = _world.Bodies.Get(body).Radius;
            Vector3d surface = state.Velocity - _world.Frames.RotationVelocityAt(body, state.Position);
            return System.Math.Sqrt(System.Math.Max(0.0, surface.SqrMagnitude + 2.0 * mu * (1.0 / radius - 1.0 / state.Position.Magnitude)));
        }
    }
}

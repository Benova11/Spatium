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
    /// <item><b>ARMED</b>: PDI is the first instant at which braking at the nominal throttle (0.90, Apollo's 10 % margin) from there
    /// meets the high gate: the braking solution's downrange miss reaches 0 (brief §D "PDI rule": the program owns the PDI timing).
    /// It is predicted along the coast for the countdown; legs deploy at PDI − 30 s; the hold is flown off rails from PDI − 120 s,
    /// pointing where PDI will thrust.</item>
    /// <item><b>BRAKING</b>: <see cref="IBrakingGuidance"/> — constant throttle, linear-tangent steering (UPFG) to the gate's altitude and
    /// velocity with the downrange free, a throttle trim on the downrange miss (Apollo P63's structure; S4 T10 replaced the ZEM/ZEV
    /// law here, which spent 1,847 m/s against 1,723). The trimmed throttle never leaves [the engines' minimum, 1]; wanting more than full
    /// for 3 s → <see cref="ProgramOutcome.SiteUnreachable"/>.</item>
    /// <item><b>APPROACH</b>: <see cref="ZemZev"/> (its free-fall form, the coast from the gravity model) to the low gate on a fixed
    /// arrival time (t_go from the constant-deceleration estimate at the high gate, then counting down: Apollo P64's quadratic approach), the
    /// thrust's tilt held under 45°; redesignation (<see cref="IDescentCommands"/>) moves the site within the reachable footprint.</item>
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

        /// <summary>Bisection steps refining the PDI time inside one scan step (2⁻¹⁶ of it).</summary>
        const int Bisections = 16;

        /// <summary>The t_go floor (brief: t_go ≥ 1 s), s.</summary>
        const double MinimumTimeToGo = 1.0;

        /// <summary>A PDI bracket counts only with the predicted cut-off within this arc of the gate (rad): not across the far side.</summary>
        const double PdiBracketArc = 1.0;

        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly DescentEnvironment _world;
        readonly ProgramVehicleServices _vehicles;
        readonly DescentSettings _settings;
        readonly IBrakingGuidance _braking;

        public DescentProgram(IUniverseReader universe, IFlightPlanReader plans, DescentEnvironment world, ProgramVehicleServices vehicles,
            DescentSettings settings, IBrakingGuidance braking)
        {
            _braking = braking;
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
                    command = Armed(vehicle, in input, program, ref memory, now);
                    break;
                case ProgramPhase.DescentBraking:
                    command = Braking(vehicle, in input, program, ref memory, maxThrust, in context);
                    break;
                case ProgramPhase.DescentApproach:
                    command = Approach(vehicle, in input, ref memory, maxThrust, in context);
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

        ControlInput Armed(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, ref DescentMemory memory, double now)
        {
            memory.Downrange = ApproachDirection(vehicle.State, in memory, now);
            if (now - memory.PdiCheckedAt >= _settings.Timings.PdiRefresh)
            {
                // From the last prediction's neighbourhood first (it moves little between refreshes), the whole orbit only if that fails.
                double last = memory.PdiTime;
                double from = !double.IsNaN(last) && last > now ? System.Math.Max(0.0, last - now - _settings.Timings.ActiveLead) : 0.0;
                memory.PdiTime = PredictPdi(vehicle, in memory, now, from);
                memory.PdiTime = double.IsNaN(memory.PdiTime) && from > 0 ? PredictPdi(vehicle, in memory, now, 0.0) : memory.PdiTime;
                memory.PdiCheckedAt = now;
            }

            Vector3d direction = -SurfaceVelocity(vehicle, out _);
            bool near = !double.IsNaN(memory.PdiTime) && now >= memory.PdiTime - _settings.Timings.ActiveLead;
            if (!near || !TryBurnStage(vehicle, _settings.BrakingThrottle, out BurnStage stage))
            {
                return input.Commanded(0, AttitudeMode.HoldDirection, direction);
            }

            // Near PDI: the braking solution from here, kept warm from step to step; the hold points where PDI will thrust.
            PoweredGuidanceMemory solution = SolveAt(vehicle.ReferenceBody, vehicle.State, now, vehicle.SensedDeltaV, in memory, in stage, program.Guidance,
                out double miss);
            bool converged = _braking.IsConverged(in solution);
            program.Guidance = converged ? solution : default;
            direction = converged ? _braking.Steering(in solution, now) : direction;
            ControlInput command = input.Commanded(0, AttitudeMode.HoldDirection, direction).HoldingActively();
            if (now >= memory.PdiTime - _settings.Timings.LegDeployLead)
            {
                command = command.WithGear(GearCommand.Deploy);
            }

            if (converged && miss <= 0)
            {
                // PDI (brief §D: the program owns the PDI timing): braking at the nominal throttle from now meets the gate.
                memory.Phase = ProgramPhase.DescentBraking;
                memory.PdiTime = now;
                memory.SensedAtPdi = vehicle.SensedDeltaV;
                memory.SensedLast = vehicle.SensedDeltaV;
                memory.TimeToGo = solution.TimeToGo;
                memory.BrakingThrottle = _settings.BrakingThrottle;
                return input.Commanded(_settings.BrakingThrottle, AttitudeMode.HoldDirection, direction).WithGear(GearCommand.Deploy).HoldingActively();
            }

            return command;
        }

        /// <summary>
        /// BRAKING (<see cref="IBrakingGuidance"/>): one corrector cycle to the high gate at the trimmed throttle, the steering from its
        /// solution; the trim (while t_go is over <see cref="BrakingGuidanceSettings.TrimUntil"/>) moves the throttle toward the one that
        /// removes the downrange miss, at most <see cref="BrakingGuidanceSettings.TrimRate"/> per second, within [the engines' minimum, 1].
        /// The gate is reached at t_go ≤ <see cref="DescentSettings.GateArrivalTime"/>: APPROACH from the state there.
        /// </summary>
        ControlInput Braking(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, ref DescentMemory memory, double maxThrust, in StepContext context)
        {
            double now = context.Time;
            BrakingGuidanceSettings law = _settings.Braking;
            double throttle = memory.BrakingThrottle;
            memory.BrakingSteps++;
            if (!TryBurnStage(vehicle, throttle, out BurnStage stage))
            {
                program.Release(ProgramOutcome.SiteUnreachable, ProgramReport.Of(FlightProgramId.Descent, memory.DeltaVUsed));
                return input.Commanded(0, AttitudeMode.HoldDirection, vehicle.Position);
            }

            var navigation = new NavigationState(vehicle.ReferenceBody, now, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            PoweredGuidanceMemory guidance = program.Guidance;
            BrakingGate gate = Gate(in memory, now + System.Math.Max(0.0, guidance.TimeToGo));
            guidance = _braking.Cycle(in guidance, in navigation, in gate, in stage);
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
                    return input.Commanded(1.0, AttitudeMode.HoldDirection, _braking.Steering(in guidance, now));
                }

                double step = law.TrimRate * context.DeltaTime;
                double floor = System.Math.Max(_vehicles.Modules.MinimumThrottle(vehicle.Parts), 1e-3);
                throttle = MathD.Clamp(MathD.Clamp(wanted, throttle - step, throttle + step), floor, 1.0);
            }

            memory.BrakingThrottle = throttle;
            memory.TimeToGo = guidance.TimeToGo;
            program.Guidance = guidance;
            Vector3d direction = steers ? _braking.Steering(in guidance, now) : -SurfaceVelocity(vehicle, out _);
            if (steers && guidance.TimeToGo <= _settings.GateArrivalTime)
            {
                memory.Phase = ProgramPhase.DescentApproach;
                memory.TimeToGo = ApproachTimeToGo(vehicle.State, in memory, now);
            }

            return input.Commanded(Throttle(vehicle, throttle * maxThrust, maxThrust), AttitudeMode.HoldDirection, direction).WithGear(GearCommand.Deploy);
        }

        /// <summary>APPROACH: the ZEM/ZEV law to the low gate on its arrival time, counting down; the tilt held under the gate's limit.</summary>
        ControlInput Approach(IVehicleReader vehicle, in ControlInput input, ref DescentMemory memory, double maxThrust, in StepContext context)
        {
            double now = context.Time;
            DescentGate gate = _settings.LowGate;
            double timeToGo = System.Math.Max(MinimumTimeToGo, memory.TimeToGo - context.DeltaTime);
            memory.TimeToGo = timeToGo;
            Vector3d acceleration = Tilted(Law(vehicle.ReferenceBody, vehicle.State, in memory, gate, now, timeToGo), vehicle.Position.Normalized, gate.MaxTilt);
            _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
            if (timeToGo <= _settings.GateArrivalTime || surface.RadarAltitude <= gate.Height)
            {
                memory.Phase = ProgramPhase.DescentTerminal;
            }

            return input.Commanded(Throttle(vehicle, acceleration.Magnitude * vehicle.Mass, maxThrust), AttitudeMode.HoldDirection, acceleration)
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

        /// <summary>
        /// The PDI time (brief §D "PDI rule", the program owns it): the first instant along the coast at which braking at the nominal
        /// throttle from there meets the gate — the braking solution's downrange miss (<see cref="IBrakingGuidance.Miss"/>) crosses
        /// from + (short) to ≤ 0 — scanned every <see cref="DescentTimings.PdiScanStep"/> over one orbit (warm-started sample to sample),
        /// then bisected, starting <paramref name="from"/> s on. NaN within the scan's reach.
        /// </summary>
        double PredictPdi(IVehicleReader vehicle, in DescentMemory memory, double now, double from)
        {
            if (!TryBurnStage(vehicle, _settings.BrakingThrottle, out BurnStage stage))
            {
                return double.NaN;
            }

            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _world.Bodies.Get(body);
            double mu = definition.GravitationalParameter;
            StateVector state = vehicle.State;
            double alpha = 2.0 / state.Position.Magnitude - state.Velocity.SqrMagnitude / mu;
            double horizon = alpha > 0 ? MathD.TwoPi / System.Math.Sqrt(mu * alpha * alpha * alpha) : 7200.0;
            double step = _settings.Timings.PdiScanStep;
            double reach = PdiBracketArc * definition.Radius;
            PoweredGuidanceMemory warm = default;
            double before = double.NaN;
            for (double t = from; t <= horizon; t += step)
            {
                double miss = MissAt(body, state, now, t, vehicle.SensedDeltaV, in memory, in stage, ref warm);
                if (!double.IsNaN(miss) && miss <= 0 && miss > -reach)
                {
                    if (t == from)
                    {
                        if (from > 0)
                        {
                            return double.NaN;
                        }

                        return now;
                    }

                    // Bisection on (t − step, t]: the miss is + there (or unconverged) and ≤ 0 at t.
                    double low = double.IsNaN(before) ? t - step : before, high = t;
                    for (int i = 0; i < Bisections; i++)
                    {
                        double mid = 0.5 * (low + high);
                        double m = MissAt(body, state, now, mid, vehicle.SensedDeltaV, in memory, in stage, ref warm);
                        if (!double.IsNaN(m) && m <= 0)
                        {
                            high = mid;
                        }
                        else
                        {
                            low = mid;
                        }
                    }

                    return now + high;
                }

                before = !double.IsNaN(miss) && miss > 0 && miss < reach ? t : double.NaN;
            }

            return double.NaN;
        }

        /// <summary>The braking solution's downrange miss from the coast's state <paramref name="after"/> s on (NaN unconverged), m.</summary>
        double MissAt(BodyId body, StateVector state, double now, double after, Vector3d sensed, in DescentMemory memory, in BurnStage stage,
            ref PoweredGuidanceMemory warm)
        {
            StateVector coasted = after > 0 ? _world.Gravity.Coast(body, state, now, after) : state;
            PoweredGuidanceMemory solution = SolveAt(body, coasted, now + after, sensed, in memory, in stage, warm, out double miss);
            bool converged = _braking.IsConverged(in solution);
            warm = converged ? solution : default;
            return converged ? miss : double.NaN;
        }

        /// <summary>
        /// A braking solution converged at <paramref name="state"/> (no thrust yet; the gate taken at the arrival the solution
        /// predicts, refined once) and its downrange miss.
        /// </summary>
        PoweredGuidanceMemory SolveAt(BodyId body, StateVector state, double time, Vector3d sensed, in DescentMemory memory, in BurnStage stage,
            PoweredGuidanceMemory warm, out double miss)
        {
            var navigation = new NavigationState(body, time, state.Position, state.Velocity, sensed);
            PoweredGuidanceMemory solution = warm;
            solution.SensedAtCycle = sensed;
            solution.CycleTime = time;
            BrakingGate gate = default;
            for (int pass = 0; pass < 2; pass++)
            {
                gate = Gate(in memory, time + System.Math.Max(0.0, solution.TimeToGo));
                solution = _braking.Solve(in solution, in navigation, in gate, in stage);
            }

            miss = _braking.Miss(in solution, in gate);
            return solution;
        }

        /// <summary>The high gate at <paramref name="arrival"/> as BRAKING flies to it.</summary>
        BrakingGate Gate(in DescentMemory memory, double arrival)
        {
            GateState(in memory, _settings.HighGate, arrival, out Vector3d position, out Vector3d velocity);
            return new BrakingGate(position, velocity, _world.Frames.BodyFixedToInertial(memory.Body, arrival).Rotate(memory.Downrange));
        }

        /// <summary>The first stage that can fire, at <paramref name="throttle"/>, as powered guidance plans it (the vehicle's mass now).</summary>
        bool TryBurnStage(IVehicleReader vehicle, double throttle, out BurnStage stage)
        {
            if (!TryGetStage(vehicle.Id, out StageSummary summary) || !(summary.ExhaustVelocity > 0))
            {
                stage = default;
                return false;
            }

            stage = new BurnStage(throttle * summary.Thrust, summary.ExhaustVelocity, vehicle.Mass, summary.MassAtIgnition - summary.MassAtBurnout, 0.0);
            return stage.CanBurn;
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

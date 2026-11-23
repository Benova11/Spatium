using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// EXEC, the node-execution program (flight-dynamics brief §B "Assist versus player"; UX §4.3): flies the plan's next node
    /// with the inertial node vector held and the burn centred on the node by the half-Δv rule. Pure: its memory is
    /// <see cref="FlightProgramState.Execution"/> (saved on the vehicle); the plan edit at the end goes through <see cref="IFlightPlanEditor"/>.
    /// <list type="number">
    /// <item><b>Start</b> (first step): the next node (earliest at or after now) is anchored on the predicted path
    /// (<see cref="IManoeuvreAnchoring"/>); its Δv becomes an inertial vector Δv_node in the anchor body's frame, with the planned
    /// post-node energy ε_plan = |v⁻ + Δv_node|²/2 − μ/r; the ignition is t_n − t½ (the time to
    /// half the Δv on the current stages, gaps included, at the burn's g-limit: <see cref="INodeBurnTiming"/>, the one home the warp
    /// stops share). Burns of
    /// <see cref="NodeExecutionSettings.EnergyCutOffThreshold"/> and more, mostly along-track, cut off on ε_plan.</item>
    /// <item><b>ORIENT</b>: <see cref="AttitudeMode.Manoeuvre"/> on û = unit(Δv_node), throttle 0, until the error and rate are
    /// under the ready gate (brief: 0.1°, 0.005 rad/s).</item>
    /// <item><b>WAIT</b>: hold; ignition at the first step whose start is within half a step of t_n − t½ (brief acceptance: to 1
    /// step). Warp: <see cref="PlanWarpSchedule"/> ends rails jumps at the arrival lead and at the ignition itself; under thrust
    /// the vehicle is off rails, so physics-warp limits apply through the burn.</item>
    /// <item><b>SETTLE</b>: <see cref="NodeExecutionSettings.UllageTime"/> before ignition — 0 s for now, a zero-length phase:
    /// the hook for RCS ullage (UX §4.3) once RCS exists.</item>
    /// <item><b>BURN</b>: hold û (brief: the fixed inertial vector; Robbins' loss n²t_b²/24); throttle min(1, a_max·m/F)
    /// (the g-limit). The remaining measure is <see cref="BurnRemaining"/>'s.</item>
    /// <item><b>STAGE</b>: when no engine is lit or relightable and none gives thrust with Δv to go, it holds attitude with the
    /// throttle open and waits for the pilot's stage command (it never stages: UX §14.7; it never fires past what the pilot
    /// commands); thrust back → BURN, the time left re-planned from the new stage. No stage left → PropellantExhausted.</item>
    /// <item><b>TRIM</b>: the throttle goes to the engines' minimum when the remaining measure is under
    /// a_min·<see cref="NodeExecutionSettings.TrimTime"/> (brief step 5).</item>
    /// <item><b>CUT-OFF</b> (criterion: the remaining measure, with the tail-off anticipated): each step the program asks
    /// <see cref="ICutOffForecast"/> where in the step to cut so that this step's share and the whole spool-down give the Δv
    /// still needed along the nose (<see cref="BurnRemaining.NeededAlongNose"/>); once a cut at the step's end would overshoot,
    /// it commands the cut-off inside the step at the fraction that lands on the target (<see cref="ControlInput.ShutdownTime"/>; Propulsion runs the engines that share of
    /// the step). Once the thrust has stopped it reads the residual (UX §4.2), and completes: a residual within
    /// <see cref="NodeExecutionSettings.DoneResidual"/> is DONE and the node leaves the plan (UX §3.5); a larger one keeps it.</item>
    /// </list>
    /// Engage refusals beyond the obvious: past the node's engage-by (<see cref="INodeEngageTiming"/>: ignition − turn time − margin) it
    /// refuses with <see cref="ProgramRefusalKind.TooLateToTurn"/> and the numbers (UX return-and-entry §4).
    /// Outcomes: Completed (residual), InterruptedByPilot (the engine side), PropellantExhausted, AttitudeLost (error past
    /// <see cref="NodeExecutionSettings.AttitudeLostError"/> under thrust: the engine is cut), IgnitionFailed, NodeRemoved, FrameChanged (an SOI
    /// crossing under thrust: the engine is cut; before ignition the node is anchored afresh in the new frame instead).
    /// </summary>
    public sealed class NodeExecutionProgram : IFlightProgram
    {
        static readonly ProgramPhase[] ExecPhases =
        {
            ProgramPhase.ExecOrient, ProgramPhase.ExecWait, ProgramPhase.ExecSettle, ProgramPhase.ExecBurn, ProgramPhase.ExecStage,
            ProgramPhase.ExecTrim, ProgramPhase.ExecCutOff,
        };

        /// <summary>
        /// A sensed acceleration further than this off the nose is not the engines' trimmed thrust line (a staging's jolt, a contact): the
        /// nose stands in for it, rad. A numerical guard well past any gimbal's trim (5°), not a tunable.
        /// </summary>
        const double MaxThrustLineOffset = 10.0 * MathD.DegreesToRadians;

        /// <summary>
        /// A filtered thrust line closer than this to the nose is taken as the nose, rad (0.1°: below it the filter's own noise — the
        /// gimbals still settling from the turn — is the larger error). A numerical guard, not a tunable.
        /// </summary>
        const double MinThrustLineOffset = 0.1 * MathD.DegreesToRadians;

        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly IFlightPlanEditor _editor;
        readonly IManoeuvreAnchoring _anchoring;
        readonly INodeBurnTiming _timing;
        readonly ProgramVehicleServices _vehicles;
        readonly NodeExecutionSettings _settings;

        public NodeExecutionProgram(
            IUniverseReader universe,
            IFlightPlanReader plans,
            IFlightPlanEditor editor,
            IManoeuvreAnchoring anchoring,
            INodeBurnTiming timing,
            ProgramVehicleServices vehicles,
            NodeExecutionSettings settings)
        {
            _universe = universe;
            _plans = plans;
            _editor = editor;
            _anchoring = anchoring;
            _timing = timing;
            _vehicles = vehicles;
            _settings = settings;
        }

        public FlightProgramId Id => FlightProgramId.Execute;

        public IReadOnlyList<ProgramPhase> Phases => ExecPhases;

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

            FlightPlan plan = _plans.PlanOf(vehicle.Id);
            if (plan.Count == 0)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoManoeuvre);
            }

            int index = NextNode(plan, _universe.Time);
            if (index < 0)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.ManoeuvreInPast, plan.Count - 1);
            }

            BurnEstimate estimate = _timing.Estimate(vehicle.Id, index);
            if (!(estimate.DeltaVAvailable > 0) || (estimate.NeedsIgnition && estimate.IgnitionsLeft == 0))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoIgnitionsLeft, vehicle.CurrentStage);
            }

            // Engage-by (UX return-and-entry §4): too late to turn onto the burn vector before ignition.
            NodeEngage engage = _vehicles.Engage.Engage(vehicle.Id, index);
            double now = _universe.Time;
            return engage.Known && now > engage.EngageBy
                ? ProgramRefusal.Of(ProgramRefusalKind.TooLateToTurn, engage.OrientTime, engage.Ignition - now, index)
                : ProgramRefusal.None;
        }

        public ProgramStatus Status(IVehicleReader vehicle, IFlightProgramReader program)
        {
            NodeExecutionMemory memory = program.Execution;
            double now = _universe.Time;
            double error = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), memory.DeltaV);
            switch (memory.Phase)
            {
                case ProgramPhase.None:
                    return ProgramStatus.Running(Id, ProgramState.Armed, ProgramPhase.ExecOrient, ProgramStatusKind.None, double.NaN, double.NaN, double.NaN, -1);
                case ProgramPhase.ExecOrient:
                    return ProgramStatus.Running(Id, ProgramState.Armed, memory.Phase, ProgramStatusKind.Orienting, error, memory.IgnitionTime - now, double.NaN, -1);
                case ProgramPhase.ExecWait:
                case ProgramPhase.ExecSettle:
                    return ProgramStatus.Running(Id, ProgramState.Armed, memory.Phase, ProgramStatusKind.IgnitionIn, memory.IgnitionTime - now,
                        memory.DeltaV.Magnitude, error, -1);
                case ProgramPhase.ExecStage:
                    return ProgramStatus.Running(Id, ProgramState.Hold, memory.Phase, ProgramStatusKind.StageToContinue, memory.Remaining, double.NaN, error,
                        memory.DryStage);
                default:
                    // The time left is not the status's (UX gate S6 blocker 5: this line's current-stage rocket equation read 0m 42s beside the
                    // BURN block's 9m 34s): its one home is the burn read-out, INodeExecutionStatus.TryGetBurn (staged, the node panel's rule).
                    return ProgramStatus.Running(Id, ProgramState.Active, memory.Phase, ProgramStatusKind.Burning, memory.Remaining, double.NaN, error, -1);
            }
        }

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            double now = context.Time;
            NodeExecutionMemory memory = program.Execution;
            bool ignited = BurnRemaining.IsIgnited(in memory);
            if (ignited && vehicle.ReferenceBody != memory.Body)
            {
                // An SOI crossing under thrust: μ, the planned energy and the anchor are the old body's, the state is the new one's —
                // neither cut-off measure holds. Cut the engine now and hand back with Δv_go along the burn (sensed Δv is the same in
                // both frames: their axes are parallel); the node stays in the plan for the pilot to re-plan.
                double toGo = Vector3d.Dot(BurnRemaining.ToGo(in memory, vehicle.SensedDeltaV), memory.DeltaV.Normalized);
                return Release(program, input.Commanded(0, AttitudeMode.StabilityAssist, Vector3d.Zero).WithShutdownAt(now), ProgramOutcome.FrameChanged,
                    new ProgramReport(Id, memory.NodeId, toGo, double.NaN, Vector3d.Zero));
            }

            if (memory.Phase == ProgramPhase.None || (!ignited && vehicle.ReferenceBody != memory.Body))
            {
                // First run, or the frame changed before ignition (an SOI crossing): anchor the node afresh.
                ProgramRefusal refusal = Start(vehicle, now, out memory);
                if (!refusal.IsAvailable)
                {
                    program.Refuse(in refusal);
                    return input;
                }
            }

            if (!ignited && _plans.PlanOf(vehicle.Id).IndexOf(memory.NodeId) < 0)
            {
                return Release(program, input.Commanded(0, AttitudeMode.StabilityAssist, Vector3d.Zero), ProgramOutcome.NodeRemoved, default);
            }

            Vector3d unit = memory.DeltaV.Normalized;
            Vector3d nose = vehicle.Attitude.Rotate(Vector3d.UnitZ);
            double error = Vector3d.Angle(nose, unit);
            _vehicles.Telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry);

            if (memory.Phase == ProgramPhase.ExecOrient && error < _settings.ReadyAttitudeError && vehicle.AngularVelocity.Magnitude < _settings.ReadyAngularRate)
            {
                memory.Phase = ProgramPhase.ExecWait;
            }

            if (memory.Phase == ProgramPhase.ExecWait && error > _settings.ReorientError)
            {
                memory.Phase = ProgramPhase.ExecOrient;
            }

            if (memory.Phase == ProgramPhase.ExecWait && now >= memory.IgnitionTime - _settings.UllageTime - 0.5 * context.DeltaTime)
            {
                // The ready gate holds at ignition too (brief §B): off it, ORIENT again and light late.
                memory.Phase = error < _settings.ReadyAttitudeError ? ProgramPhase.ExecSettle : ProgramPhase.ExecOrient;
            }

            if (memory.Phase == ProgramPhase.ExecSettle && now >= memory.IgnitionTime - 0.5 * context.DeltaTime)
            {
                // The ullage hook ends here (zero-length without RCS): open the throttle.
                memory.Phase = ProgramPhase.ExecBurn;
                memory.SensedAtIgnition = vehicle.SensedDeltaV;
                memory.ThrottleOpenedAt = now;
            }

            if (!BurnRemaining.IsIgnited(in memory))
            {
                memory.Steering = Vector3d.Zero;
                memory.SteeringFrozen = false;
                memory.ThrustAxis = Vector3d.Zero;
                memory.Remaining = BurnRemaining.Along(in memory, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
                ControlInput hold = Keep(program, input.Commanded(0, AttitudeMode.Manoeuvre, unit), in memory);
                // ORIENT flies the hold off rails; WAIT too until the vehicle has settled, then it may coast on rails (torque-free) —
                // only while the residual spin, carried to the ignition, keeps the nose inside the ready gate (a 2e-5 rad/s spin
                // over a 700 s wait is 0.8°: it would miss the gate and light late).
                double rate = vehicle.AngularVelocity.Magnitude;
                double untilIgnition = System.Math.Max(0.0, memory.IgnitionTime - now);
                bool settled = memory.Phase == ProgramPhase.ExecWait && error + rate * untilIgnition < _settings.CoastMargin * _settings.ReadyAttitudeError
                               && rate < _settings.CoastAngularRate;
                return settled ? hold : hold.HoldingActively();
            }

            memory.Remaining = BurnRemaining.Along(in memory, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            Vector3d steering = Steer(vehicle, ref memory, in telemetry, unit, nose, context.DeltaTime);
            return memory.Phase == ProgramPhase.ExecCutOff
                ? CutOff(vehicle, in input, program, memory, in telemetry, steering)
                : Burn(vehicle, in input, program, memory, in telemetry, steering, nose, Vector3d.Angle(nose, steering), in context);
        }

        /// <summary>
        /// The trimmed thrust line (S5 T9, astrodynamics review A8), inertial: the sensed acceleration's direction in the vehicle frame (in
        /// vacuum it is thrust / m), filtered over the freeze window so the gimbals' dither averages out, turned by the attitude now; the nose
        /// when nothing was filtered or the line lies implausibly far off it.
        /// </summary>
        static Vector3d ThrustLine(IVehicleReader vehicle, in NodeExecutionMemory memory, Vector3d nose)
        {
            if (!(memory.ThrustAxis.SqrMagnitude > 0))
            {
                return nose;
            }

            Vector3d line = vehicle.Attitude.Rotate(memory.ThrustAxis.Normalized);
            double offset = Vector3d.Angle(line, nose);
            return offset > MaxThrustLineOffset || offset < MinThrustLineOffset ? nose : line;
        }

        /// <summary>
        /// The direction to burn along (M5 brief finding 6): the remaining Δv (<see cref="BurnRemaining.Vector"/> — the cut-off measure
        /// along the node plus whatever was burnt across it, i.e. the velocity still to be gained), so a thrust line tilted off the held
        /// nose (gimbal trim, a staging's new thrust line) is steered out instead of left as cross-track residual. Frozen once less than
        /// <see cref="NodeExecutionSettings.SteerFreezeTime"/> of thrust is left (or the remaining Δv no longer points along the node), and
        /// held while nothing thrusts (a staging); before the first steer, the node's own direction.
        /// </summary>
        Vector3d Steer(IVehicleReader vehicle, ref NodeExecutionMemory memory, in VehicleTelemetrySnapshot telemetry, Vector3d unit, Vector3d nose, double dt)
        {
            Vector3d held = memory.Steering.SqrMagnitude > 0 ? memory.Steering : unit;
            double acceleration = telemetry.Mass > 0 ? telemetry.Thrust / telemetry.Mass : 0;
            if (memory.SteeringFrozen || !(acceleration > 0))
            {
                return held;
            }

            Vector3d remaining = BurnRemaining.Vector(in memory, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            if (!(Vector3d.Dot(remaining, unit) > 0) || remaining.Magnitude < acceleration * _settings.SteerFreezeTime)
            {
                // Frozen, the loop no longer steers the thrust line's offset from the nose out (gimbal trim against a centre of mass off
                // the axis — the return stage with the capsule's entry offset): the nose is frozen where it puts the THRUST along the held
                // direction, the offset measured once, here (S5 T9, astrodynamics review A8: freezing the nose left the trim angle times
                // the last seconds' Δv as cross-track residual — TEI 0.9 m/s against 5–25 mm/s on the symmetric stages).
                memory.SteeringFrozen = true;
                memory.Steering = QuaternionD.FromTo(ThrustLine(vehicle, in memory, nose), nose).Rotate(held).Normalized;
                return memory.Steering;
            }

            // The thrust line's recent mean in the vehicle frame (a first-order filter over the freeze window): the steady trim, not the
            // gimbals' turning transients earlier in the burn.
            Vector3d sensed = vehicle.Attitude.Inverse.Rotate(vehicle.ProperAcceleration);
            if (sensed.SqrMagnitude > 0)
            {
                Vector3d axis = sensed.Normalized;
                memory.ThrustAxis = memory.ThrustAxis.SqrMagnitude > 0
                    ? memory.ThrustAxis + (axis - memory.ThrustAxis) * System.Math.Min(1.0, dt / _settings.SteerFreezeTime)
                    : axis;
            }
            memory.Steering = remaining.Normalized;
            return memory.Steering;
        }

        ControlInput Burn(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, NodeExecutionMemory memory, in VehicleTelemetrySnapshot telemetry, Vector3d unit,
            Vector3d nose, double error, in StepContext context)
        {
            double now = context.Time;
            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            bool thrusting = telemetry.Thrust > 0;
            bool lit = _vehicles.Modules.AnyEngineIgnited(parts);
            bool restartable = _vehicles.Modules.AnyEngineRestartable(parts);
            double throttle = BurnThrottle(in telemetry);

            if (!lit && !restartable && !thrusting)
            {
                if (vehicle.CurrentStage >= vehicle.StageCount)
                {
                    return Release(program, input.Commanded(0, AttitudeMode.StabilityAssist, Vector3d.Zero), ProgramOutcome.PropellantExhausted, ProgramReport.Of(Id, memory.Remaining));
                }

                // Dry with Δv to go: hold, throttle open, and wait for the pilot's stage (UX §4.4).
                if (memory.Phase != ProgramPhase.ExecStage)
                {
                    memory.DryStage = vehicle.CurrentStage - 1;
                }

                memory.Phase = ProgramPhase.ExecStage;
                memory.ThrottleOpenedAt = now;
                return Keep(program, input.Commanded(throttle, AttitudeMode.Manoeuvre, unit), in memory);
            }

            if (memory.Phase == ProgramPhase.ExecStage)
            {
                memory.Phase = ProgramPhase.ExecBurn;
                memory.ThrottleOpenedAt = now;
            }

            if (!thrusting && now - memory.ThrottleOpenedAt > _settings.IgnitionTimeout)
            {
                return Release(program, input.Commanded(0, AttitudeMode.Manoeuvre, unit), ProgramOutcome.IgnitionFailed, ProgramReport.Of(Id, memory.Remaining));
            }

            if (thrusting && error > _settings.AttitudeLostError)
            {
                return Release(program, input.Commanded(0, AttitudeMode.Manoeuvre, unit).WithShutdownAt(now), ProgramOutcome.AttitudeLost, ProgramReport.Of(Id, error));
            }

            double minimum = _vehicles.Modules.MinimumThrottle(parts);
            double minimumAcceleration = telemetry.Mass > 0 ? minimum * telemetry.MaxThrust / telemetry.Mass : 0;
            if (minimum < throttle && memory.Remaining < minimumAcceleration * _settings.TrimTime)
            {
                memory.Phase = ProgramPhase.ExecTrim;
                throttle = minimum;
            }

            if (thrusting)
            {
                double needed = BurnRemaining.NeededAlongNose(in memory, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV, nose);
                CutOffPlan plan = _vehicles.CutOff.Plan(vehicle.Id, throttle, now, context.DeltaTime, needed);
                if (plan.CutsInStep)
                {
                    double fraction = plan.Fraction;
                    memory.Phase = ProgramPhase.ExecCutOff;
                    memory.CutOffTime = now + fraction * context.DeltaTime;
                    return Keep(program, input.Commanded(throttle, AttitudeMode.Manoeuvre, unit).WithShutdownAt(memory.CutOffTime), in memory);
                }
            }

            return Keep(program, input.Commanded(throttle, AttitudeMode.Manoeuvre, unit), in memory);
        }

        ControlInput CutOff(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, NodeExecutionMemory memory, in VehicleTelemetrySnapshot telemetry, Vector3d unit)
        {
            ControlInput command = Keep(program, input.Commanded(0, AttitudeMode.Manoeuvre, unit), in memory);
            if (telemetry.Thrust > 0)
            {
                return command;
            }

            // The engines have stopped: the residual (UX §4.2), in the node's basis.
            Vector3d residual = BurnRemaining.Vector(in memory, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            var components = new Vector3d(Vector3d.Dot(residual, memory.Prograde), Vector3d.Dot(residual, memory.Normal), Vector3d.Dot(residual, memory.Radial));
            var report = new ProgramReport(Id, memory.NodeId, memory.Remaining, residual.Magnitude, components)
                .WithCutOff(memory.EnergyCutOff ? CutOffMeasure.Energy : CutOffMeasure.Vector);
            program.Release(ProgramOutcome.Completed, in report);
            if (residual.Magnitude <= _settings.DoneResidual)
            {
                // After the release: the editor refuses edits to a node EXEC is burning.
                _editor.Delete(vehicle.Id, memory.NodeId);
            }

            return command;
        }

        /// <summary>Keeps <paramref name="memory"/> on the vehicle's program state and flies <paramref name="command"/>.</summary>
        static ControlInput Keep(FlightProgramState program, in ControlInput command, in NodeExecutionMemory memory)
        {
            program.Execution = memory;
            return command;
        }

        /// <summary>The program lets go for <paramref name="outcome"/>, flying <paramref name="command"/> this last step.</summary>
        static ControlInput Release(FlightProgramState program, in ControlInput command, ProgramOutcome outcome, in ProgramReport report)
        {
            program.Release(outcome, in report);
            return command;
        }

        /// <summary>The first run: the next node anchored, its inertial vector and planned energy, the ignition time.</summary>
        ProgramRefusal Start(IVehicleReader vehicle, double now, out NodeExecutionMemory memory)
        {
            memory = default;
            FlightPlan plan = _plans.PlanOf(vehicle.Id);
            int index = NextNode(plan, now);
            if (index < 0)
            {
                return plan.Count == 0 ? ProgramRefusal.Of(ProgramRefusalKind.NoManoeuvre) : ProgramRefusal.Of(ProgramRefusalKind.ManoeuvreInPast, plan.Count - 1);
            }

            ManoeuvreNode node = plan.Nodes[index];
            if (!_anchoring.TryAnchor(vehicle.Id, plan, node.Time, PredictionPrecision.Fine, out ManoeuvreAnchor anchor))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.ManoeuvreUnreachable, index);
            }

            Vector3d deltaV = node.DeltaVIn(anchor.Basis);
            Vector3d after = anchor.State.Velocity + deltaV;
            double radius = anchor.State.Position.Magnitude;
            double alignment = System.Math.Abs(Vector3d.Dot(anchor.State.Velocity.Normalized, deltaV.Normalized));
            memory = new NodeExecutionMemory
            {
                Phase = ProgramPhase.ExecOrient,
                NodeId = node.Id,
                Body = anchor.Body,
                DeltaV = deltaV,
                Prograde = anchor.Basis.Prograde,
                Normal = anchor.Basis.Normal,
                Radial = anchor.Basis.Radial,
                GravitationalParameter = anchor.GravitationalParameter,
                PlannedEnergy = 0.5 * after.SqrMagnitude - anchor.GravitationalParameter / radius,
                EnergyCutOff = deltaV.Magnitude >= _settings.EnergyCutOffThreshold && alignment >= _settings.EnergyCutOffAlignment,
                IgnitionTime = _timing.IgnitionTime(vehicle.Id, index),
                DryStage = -1,
            };
            return ProgramRefusal.None;
        }

        /// <summary>min(1, a_max·m/F): the g-limit on the running engines' vacuum thrust; full when none runs yet.</summary>
        double BurnThrottle(in VehicleTelemetrySnapshot telemetry) =>
            telemetry.MaxThrust > 0 ? MathD.Clamp01(_settings.MaxAcceleration * telemetry.Mass / telemetry.MaxThrust) : 1.0;

        /// <summary>The earliest node at or after <paramref name="now"/>; −1 when none.</summary>
        static int NextNode(FlightPlan plan, double now)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan.Nodes[i].Time >= now)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

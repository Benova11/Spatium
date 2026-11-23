using System;
using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The mission's pilot: frames of 1/60 s through the coordinator at the warp a player asks for, the flight programs engaged
    /// through the input path, SPACE pressed where EXEC waits at STAGE — and the checks every frame (warp within its limits, the
    /// Moon's ground committed before the vehicle goes low).
    /// </summary>
    public sealed partial class LunarMission
    {
        /// <summary>The warp ladder a player steps through (physics then rails), as the HUD's.</summary>
        IReadOnlyList<double> _rungs;

        IReadOnlyList<double> Rungs
        {
            get
            {
                if (_rungs == null)
                {
                    var all = new List<double>(Sim.Settings.PhysicsWarpRates);
                    all.AddRange(Sim.Settings.RailsWarpRates);
                    _rungs = all;
                }

                return _rungs;
            }
        }

        /// <summary>
        /// Warps to <paramref name="time"/> as the warp-to-event presenter does: each frame the highest rung that cannot carry the clock
        /// past it within three frames; re-asked after Core drops the rate at an event (a player pressing warp again); ends early when
        /// <paramref name="stop"/> holds.
        /// </summary>
        void WarpTo(double time, Func<bool> stop = null)
        {
            for (int frame = 0; frame < 2_000_000 && Sim.Universe.Time < time - 1e-6; frame++)
            {
                if (stop != null && stop())
                {
                    break;
                }

                double remaining = time - Sim.Universe.Time, rate = 1.0;
                foreach (double rung in Rungs)
                {
                    if (rung * FrameSeconds * 3.0 <= remaining && rung > rate)
                    {
                        rate = rung;
                    }
                }

                Frame(rate, remaining < FrameSeconds ? remaining : FrameSeconds);
            }

            Sim.Clock.RequestWarpRate(1);
        }

        /// <summary><paramref name="count"/> frames at <paramref name="rate"/>.</summary>
        void Frames(int count, double rate)
        {
            for (int i = 0; i < count; i++)
            {
                Frame(rate, FrameSeconds);
            }
        }

        /// <summary>One frame at <paramref name="rate"/>, then the frame's checks.</summary>
        void Frame(double rate, double seconds)
        {
            Sim.Clock.RequestWarpRate(rate);
            Sim.Coordinator.Advance(seconds);
            Sim.FrameDone();
            if (Vehicle.Situation == Situation.Flying && Sim.Coordinator.StepsLastFrame > 0 && Sim.Clock.WarpRate > Sim.Settings.MaxPhysicsWarpRate + 1e-9)
            {
                WarpViolations++;
                Log.AppendLine($"    warp {Sim.Clock.WarpRate:F0} off rails at {Elapsed(Sim.Universe.Time)}: {Sim.Coordinator.StepsLastFrame} steps, {Sim.WarpLimits.Current().Reason}, " +
                               $"program {Vehicle.Program.Active} {Phase(Vehicle.Program)}");
            }

            if (Sim.Coordinator.StepsLastFrame >= Sim.Settings.MaxStepsPerFrame && Sim.Clock.WarpRate <= Sim.Settings.MaxPhysicsWarpRate)
            {
                CappedFrames++;
            }

            if (double.IsNaN(TerrainCommitted) && _fields.TryGet(Moon, out _))
            {
                TerrainCommitted = Sim.Universe.Time;
            }

            if (double.IsNaN(TerrainCommitted) && Vehicle.ReferenceBody == Moon)
            {
                LowestBeforeCommit = Math.Min(LowestBeforeCommit, Vehicle.Position.Magnitude - Core.TestBodies.MoonRadius);
            }

            RecordSystems();
        }

        /// <summary>The pilot's controls at rest: throttle <paramref name="throttle"/>, attitude hold, no program request.</summary>
        void Coast(double throttle)
        {
            Sim.Inputs.TryRead(Vehicle.Id, out ControlInput input);
            Sim.Inputs.Write(Vehicle.Id, input.Commanded(throttle, AttitudeMode.StabilityAssist, Vector3d.Zero));
        }

        /// <summary>SPACE: one more stage asked for (the Control phase fires it next step).</summary>
        void PressStage()
        {
            Sim.Inputs.TryRead(Vehicle.Id, out ControlInput input);
            Sim.Inputs.Write(Vehicle.Id, input.WithStageRequestCount(Vehicle.Commands.LastStageRequestCount + 1));
            StagePresses++;
        }

        /// <summary>
        /// SPACE meaning to drop: one press, and — when the prompt then reads `again to drop …` (a stage with propellant, UX gate B1) —
        /// a second inside the confirm window, as a pilot would. Flies the frames between them.
        /// </summary>
        void PressToDrop()
        {
            PressStage();
            int asked = Vehicle.Commands.LastStageRequestCount + 1;
            for (int i = 0; i < 10 && Vehicle.Commands.LastStageRequestCount < asked; i++)
            {
                // A frame of 1/60 s may hold no fixed step: fly until the request has been taken.
                Frames(1, 1);
            }

            if (Sim.StagingRules.Next(Vehicle.Id).ConfirmArmed)
            {
                ConfirmPresses++;
                Frames(30, 1);
                PressStage();
            }
        }

        /// <summary>Second presses a confirm-to-drop asked for (UX gate B1).</summary>
        public int ConfirmPresses { get; private set; }

        /// <summary>
        /// Engages <paramref name="program"/> (the G key's request) and flies frames until it ends with its own outcome: the warp from
        /// the program's phase (<see cref="RateFor"/>), SPACE at EXEC's STAGE. Returns the outcome; <paramref name="sensed"/> is the sensed
        /// Δv from the throttle's opening to the end, <paramref name="opened"/> when it opened (NaN if never).
        /// </summary>
        ProgramOutcome RunProgram(FlightProgramId program, int nodeId, out Vector3d sensed, out double opened, double maxSeconds, Action watch = null)
        {
            Sim.Inputs.TryRead(Vehicle.Id, out ControlInput input);
            Sim.Inputs.Write(Vehicle.Id, input.WithProgram(program));
            double start = Sim.Universe.Time, orientStart = double.NaN;
            Vector3d atIgnition = Vector3d.Zero;
            opened = double.NaN;
            sensed = Vector3d.Zero;
            int pendingStages = Vehicle.Commands.LastStageRequestCount;
            ProgramPhase lastPhase = (ProgramPhase)(-1);
            while (Sim.Universe.Time < start + maxSeconds)
            {
                FlightProgramState state = Vehicle.Program;
                if (state.Outcome != ProgramOutcome.None && state.Report.Program == program && (program != FlightProgramId.Execute || state.Report.NodeId == nodeId
                                                                                                || state.Outcome != ProgramOutcome.Completed)
                    || state.Refusal.Kind != ProgramRefusalKind.None && !state.Engaged)
                {
                    break;
                }

                ProgramPhase phase = state.Engaged && state.Active == program ? Phase(state) : ProgramPhase.None;
                if (phase != lastPhase)
                {
                    Log.AppendLine($"    {Elapsed(Sim.Universe.Time)} {program} {phase} (warp {Sim.Clock.WarpRate:F0}, stage {Vehicle.CurrentStage}, " +
                                   $"{Sim.Mass.Get(Vehicle).Mass / 1000:F1} t, {Vehicle.Situation})");
                    lastPhase = phase;
                }

                if (phase == ProgramPhase.ExecOrient && double.IsNaN(orientStart))
                {
                    orientStart = Sim.Universe.Time;
                }

                if (phase == ProgramPhase.ExecWait && !double.IsNaN(orientStart) && program == FlightProgramId.Execute && Legs[Legs.Count - 1].Name == "TLI"
                    && double.IsNaN(OrientTime))
                {
                    OrientTime = Sim.Universe.Time - orientStart;
                    // M6: ORIENT burns RCS propellant, so the burn's t½ — and its ignition — is the one for the mass left after it.
                    IgnitionAfterOrient = Sim.BurnTiming.IgnitionTime(Vehicle.Id, 0);
                }

                if (double.IsNaN(opened) && program == FlightProgramId.Execute && BurnRemaining.IsIgnited(state.Execution))
                {
                    opened = state.Execution.ThrottleOpenedAt;
                    atIgnition = state.Execution.SensedAtIgnition;
                }

                if (phase == ProgramPhase.ExecStage && Vehicle.Commands.LastStageRequestCount >= pendingStages && !Sim.StagingRules.Next(Vehicle.Id).Locked)
                {
                    // The STAGE prompt (`stage: drop …, ignite …`): the pilot presses SPACE once — the staging pair drops the spent
                    // stage and lights the next (UX return-and-entry §3); the lock-out shows on the prompt until the engine has spooled.
                    PressStage();
                    pendingStages = Vehicle.Commands.LastStageRequestCount + 1;
                }

                Frame(RateFor(phase), FrameSeconds);
                watch?.Invoke();
            }

            if (!double.IsNaN(opened))
            {
                sensed = Vehicle.SensedDeltaV - atIgnition;
            }

            Sim.Clock.RequestWarpRate(1);
            return Vehicle.Program.Outcome;
        }

        static ProgramPhase Phase(FlightProgramState state) =>
            state.Active == FlightProgramId.Execute ? state.Execution.Phase : state.Active == FlightProgramId.Descent ? state.Descent.Phase
            : state.Active == FlightProgramId.SurfaceAscent ? state.SurfaceAscent.Phase : state.Active == FlightProgramId.Entry ? state.Entry.Phase
            : ProgramPhase.None;

        /// <summary>The warp a player asks for in each phase: physics ×4 while turning or burning, rails while waiting, ×1 at STAGE and near the ground.</summary>
        static double RateFor(ProgramPhase phase)
        {
            switch (phase)
            {
                case ProgramPhase.ExecWait:
                    return 100000.0;
                case ProgramPhase.DescentArmed:
                    return 1000.0;
                case ProgramPhase.ExecStage:
                case ProgramPhase.SurfaceLiftOff:
                case ProgramPhase.SurfaceRise:
                case ProgramPhase.DescentTerminal:
                case ProgramPhase.DescentContact:
                case ProgramPhase.DescentLanded:
                    return 1.0;
                default:
                    return 4.0;
            }
        }
    }
}

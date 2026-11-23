using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The entry attitude command shared by the ENTRY phases: <see cref="AttitudeMode.Entry"/> at bank <paramref name="bank"/>, held actively.
    /// A value builder (no rule, no collaborator): static by the architecture rules' measure, like <see cref="ControlInput"/>'s own builders.
    /// </summary>
    static class EntryCommand
    {
        public static ControlInput At(in ControlInput input, double bank) =>
            input.Commanded(0.0, AttitudeMode.Entry, Vector3d.Zero).WithBank(bank).HoldingActively();
    }

    /// <summary>
    /// PREP (UX §8.1; M5 brief §C): the checklist — a propulsive stage still attached (the program holds retrograde for the pilot's
    /// jettison; it <b>never</b> drops a stage), then the heat shield turned into the flow at trim with lift up (the entry attitude mode),
    /// then the parachutes armed (the capsule's barometric switch arms itself once the shield is uncovered, T3's rule; the program only
    /// reports it). Done when every step is — or at once in the air (the drag at the capture level: S5 T9 review C6), where a checklist
    /// can no longer trap the program: what is left undone stays reported.
    /// </summary>
    public sealed class EntryPrepPhase : IEntryPhase
    {
        readonly IParachuteReadouts _chutes;
        readonly EntryGuidanceSettings _settings;
        readonly ParachuteSetReadout[] _sets = new ParachuteSetReadout[8];

        public EntryPrepPhase(IParachuteReadouts chutes, EntryGuidanceSettings settings)
        {
            _chutes = chutes;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.EntryPrep;

        public bool FliesBank => false;

        public bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command)
        {
            memory.BankCommand = 0;
            memory.InterfaceIn = memory.InterfaceTime - step.Now;
            bool inAir = step.Navigation.Drag >= _settings.CaptureAcceleration;
            if (HasPropulsiveStage(step.Vehicle))
            {
                memory.PrepMissing = EntryPrepStep.SeparateStage;
                command = inAir ? EntryCommand.At(step.Input, 0.0) : step.Input.Commanded(0.0, AttitudeMode.Retrograde, Vector3d.Zero).HoldingActively();
                return inAir;
            }

            command = EntryCommand.At(step.Input, 0.0);
            _chutes.Read(step.Vehicle.Id, _sets, out bool armed);
            memory.PrepMissing = step.Navigation.ShieldAngle > _settings.ShieldAlignment ? EntryPrepStep.ShieldForward
                : !armed ? EntryPrepStep.ChutesArmed
                : EntryPrepStep.None;
            return memory.PrepMissing == EntryPrepStep.None || inAir;
        }

        /// <summary>A stage that can push is still attached: any engine aboard (the capsule's attitude thrusters are not engines).</summary>
        static bool HasPropulsiveStage(IVehicleReader vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                var modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is IEngineModuleReader)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>ARMED (UX §9.3): trim attitude, lift up, until the drag reaches the capture level (brief §D step 1: 0.05 g).</summary>
    public sealed class EntryArmedPhase : IEntryPhase
    {
        readonly EntryGuidanceSettings _settings;

        public EntryArmedPhase(EntryGuidanceSettings settings)
        {
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.EntryArmed;

        public bool FliesBank => true;

        public bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command)
        {
            memory.BankCommand = 0;
            command = EntryCommand.At(step.Input, 0.0);
            if (step.Navigation.Drag < _settings.CaptureAcceleration)
            {
                return false;
            }

            memory.CaptureTime = step.Now;
            return true;
        }
    }

    /// <summary>
    /// CAPTURE (UX §9.3): lift up while the L/D and ballistic-coefficient estimates settle (<see cref="EntryGuidanceSettings.EstimateSettle"/>).
    /// Engaged inside the interface with no aim (<see cref="EntryMemory.AimFromHere"/>; S5 T9 review C6), it aims as it ends where the
    /// footprint's middle bank (<see cref="EntryGuidanceSettings.NominalBank"/>) lands on the settled estimates, so GUIDED keeps margin both ways.
    /// </summary>
    public sealed class EntryCapturePhase : IEntryPhase
    {
        readonly IEntryEstimator _estimator;
        readonly IEntryTrajectoryModel _model;
        readonly EntryGuidanceSettings _settings;

        public EntryCapturePhase(IEntryEstimator estimator, IEntryTrajectoryModel model, EntryGuidanceSettings settings)
        {
            _estimator = estimator;
            _model = model;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.EntryCapture;

        public bool FliesBank => true;

        public bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command)
        {
            EntryNavigationState nav = step.Navigation;
            _estimator.Update(ref memory, in nav, step.Context.DeltaTime);
            memory.BankCommand = 0;
            command = EntryCommand.At(step.Input, 0.0);
            if (step.Now - memory.CaptureTime < _settings.EstimateSettle)
            {
                return false;
            }

            if (memory.AimFromHere)
            {
                var start = new EntryModelState(step.Vehicle.ReferenceBody, nav.Radius, nav.AirSpeed, nav.FlightPathAngle, nav.Below.Latitude, nav.Heading);
                EntryModelResult footprint = _model.Predict(in start, new EntryModelVehicle(memory.BallisticCoefficient, memory.LiftToDrag,
                    _settings.NominalBank, _settings.FinalBank, 0.0));
                GeodeticCoordinate aim = GreatCircle.Destination(nav.Below, nav.Heading, footprint.Range / (nav.Radius - nav.Altitude));
                memory.TargetLatitude = aim.Latitude;
                memory.TargetLongitude = aim.Longitude;
                memory.AimFromHere = false;
            }

            return true;
        }
    }

    /// <summary>
    /// GUIDED (brief §D steps 2–5): every <see cref="EntryGuidanceSettings.SolvePeriod"/> the predictor–corrector's σ₀ for the range to go
    /// (<see cref="IEntryGuidance"/>); the side by the crossrange dead-band (a reversal when the heading error passes
    /// <see cref="EntryGuidanceSettings.ReversalDeadband"/> on the side the lift is not turning to; reversals roll through lift-up); the
    /// g-limiter (above <see cref="EntryGuidanceSettings.AccelerationLimit"/> the magnitude moves toward lift-up at the rate limit); the
    /// command rate-limited to <see cref="EntryGuidanceSettings.BankRate"/> in magnitude. Done below <see cref="EntryGuidanceSettings.FinalSpeed"/>.
    /// </summary>
    public sealed class EntryGuidedPhase : IEntryPhase
    {
        readonly IEntryGuidance _guidance;
        readonly IEntryEstimator _estimator;
        readonly EntryGuidanceSettings _settings;
        readonly IBodyCatalog _bodies;
        readonly Orbits.IOrbitMath _orbits;

        public EntryGuidedPhase(IEntryGuidance guidance, IEntryEstimator estimator, EntryGuidanceSettings settings, IBodyCatalog bodies, Orbits.IOrbitMath orbits)
        {
            _bodies = bodies;
            _orbits = orbits;
            _guidance = guidance;
            _estimator = estimator;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.EntryGuided;

        public bool FliesBank => true;

        public bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command)
        {
            EntryNavigationState nav = step.Navigation;
            _estimator.Update(ref memory, in nav, step.Context.DeltaTime);
            if (step.Now >= memory.NextSolve)
            {
                var start = new EntryModelState(step.Vehicle.ReferenceBody, nav.Radius, nav.AirSpeed, nav.FlightPathAngle, nav.Below.Latitude, nav.Heading);
                EntrySolution solution = _guidance.Solve(in start, memory.BallisticCoefficient, memory.LiftToDrag, nav.RangeToGo, memory.BankMagnitude);
                memory.BankMagnitude = solution.Bank;
                memory.PredictedRange = solution.PredictedRange;
                memory.PredictedPeakAcceleration = solution.PeakAcceleration;
                memory.Predictions += solution.Predictions;
                memory.NextSolve = step.Now + _settings.SolvePeriod;
                GeodeticCoordinate landing = GreatCircle.Destination(nav.Below, nav.Heading, solution.PredictedRange / (nav.Radius - nav.Altitude));
                memory.PredictedLatitude = landing.Latitude;
                memory.PredictedLongitude = landing.Longitude;
                PredictSkip(in start, ref memory);
            }

            memory.RangeToGo = nav.RangeToGo;
            memory.RangeError = memory.PredictedRange - nav.RangeToGo;
            memory.Crossrange = nav.Crossrange;
            if (memory.BankSign == 0)
            {
                memory.BankSign = nav.HeadingError >= 0 ? 1 : -1;
            }

            if (System.Math.Abs(nav.HeadingError) > _settings.ReversalDeadband(nav.AirSpeed) && System.Math.Sign(nav.HeadingError) != memory.BankSign)
            {
                memory.BankSign = -memory.BankSign;
                memory.Reversals++;
            }

            double previous = System.Math.Abs(memory.BankCommand), step_ = _settings.BankRate * step.Context.DeltaTime;
            double magnitude = nav.Sensed > _settings.AccelerationLimit
                ? System.Math.Max(0.0, previous - step_)
                : MathD.Clamp(memory.BankMagnitude, previous - step_, previous + step_);
            memory.BankCommand = memory.BankSign * magnitude;
            memory.ReversalPending = !double.IsNaN(nav.Bank) && System.Math.Abs(MathD.WrapPi(nav.Bank - memory.BankCommand)) > _settings.ReversalDeadbandLow
                                     && System.Math.Sign(nav.Bank) != memory.BankSign && magnitude > _settings.ReversalDeadbandLow;
            command = EntryCommand.At(step.Input, memory.BankCommand);
            return nav.AirSpeed <= _settings.FinalSpeed;
        }

        /// <summary>
        /// The skip cue and the exit warning (UX §9.2; S5 T8): while climbing, one prediction lift up and one at the bank flown now, held. Not
        /// fed back into the bank (read-outs only); counted with the guidance's predictions (the cost).
        /// </summary>
        void PredictSkip(in EntryModelState start, ref EntryMemory memory)
        {
            memory.SkipPredicted = memory.ExitPredicted = false;
            memory.ExitSpeed = memory.ExitFlightPathAngle = memory.ExitIn = memory.NextEntryIn = double.NaN;
            if (!(start.FlightPathAngle > 0))
            {
                return;
            }

            memory.Predictions += 2;
            memory.SkipPredicted = _guidance.FlyConstant(in start, memory.BallisticCoefficient, memory.LiftToDrag, 0.0).Exited;
            EntryModelResult held = _guidance.FlyConstant(in start, memory.BallisticCoefficient, memory.LiftToDrag, System.Math.Abs(memory.FlownBank));
            memory.ExitPredicted = held.Exited;
            if (held.Exited)
            {
                memory.ExitSpeed = held.ExitSpeed;
                memory.ExitFlightPathAngle = held.ExitFlightPathAngle;
                memory.ExitIn = held.Duration;
                memory.NextEntryIn = held.Duration + EntryExit.CoastToNextEntry(_bodies.Get(start.Body), _orbits, held.ExitSpeed, held.ExitFlightPathAngle,
                    held.ExitLatitude, held.ExitHeading);
            }
        }
    }

    /// <summary>FINAL (UX §9.3): below the final speed, lift up and rates damped until the parachutes come out.</summary>
    public sealed class EntryFinalPhase : IEntryPhase
    {
        readonly IParachuteReadouts _chutes;

        public EntryFinalPhase(IParachuteReadouts chutes)
        {
            _chutes = chutes;
        }

        public ProgramPhase Phase => ProgramPhase.EntryFinal;

        public bool FliesBank => false;

        public bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command)
        {
            memory.BankCommand = 0;
            command = EntryCommand.At(step.Input, 0.0);
            return _chutes.AnyOut(step.Vehicle.Id);
        }
    }

    /// <summary>
    /// CHUTES (UX §9.3, §10): the capsule's barometric rule deploys the drogues, then the mains; the program watches until contact, the
    /// attitude left to the canopy (RCS inhibited, M6).
    /// </summary>
    public sealed class EntryChutesPhase : IEntryPhase
    {
        public ProgramPhase Phase => ProgramPhase.EntryChutes;

        public bool FliesBank => false;

        public bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command)
        {
            memory.BankCommand = 0;
            // Under a canopy the attitude is the parachute's: the RCS is inhibited (Apollo practice; M6 brief §5 — rate damping under the
            // chutes would burn the capsule's propellant fighting the pendulum).
            command = step.Input.Commanded(0.0, AttitudeMode.Free, Vector3d.Zero).HoldingActively();
            Situation situation = step.Vehicle.Situation;
            return situation == Situation.Splashed || situation == Situation.Landed;
        }
    }

    /// <summary>
    /// SPLASHDOWN (UX §9.3, §10.3): at rest on the water (or the ground) the program completes — <see cref="ProgramReport.Value1"/> the
    /// distance from the target (m), <see cref="ProgramReport.Value2"/> the peak sensed acceleration (m/s²).
    /// </summary>
    public sealed class EntrySplashdownPhase : IEntryPhase
    {
        readonly IEntryReadouts _readouts;

        public EntrySplashdownPhase(IEntryReadouts readouts)
        {
            _readouts = readouts;
        }

        public ProgramPhase Phase => ProgramPhase.EntrySplashdown;

        public bool FliesBank => false;

        public bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command)
        {
            command = step.Input.Commanded(0.0, AttitudeMode.Free, Vector3d.Zero);
            _readouts.TryGet(step.Vehicle.Id, out EntryReadout entry);
            step.Program.Release(ProgramOutcome.Completed,
                new ProgramReport(FlightProgramId.Entry, 0, step.Navigation.RangeToGo, entry.PeakAcceleration, Vector3d.Zero));
            return false;
        }
    }
}

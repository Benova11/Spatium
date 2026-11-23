using System.Collections.Generic;
using System.Text;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The scripted ascent, headless, through the 1976 standard atmosphere: a launcher on the Cape pad with the ascent
    /// program engaged once — exactly as the game engages it — so <see cref="GuidancePhase"/> flies it every fixed step,
    /// to a 200 km circular orbit. Ends on the program's own completion rule (<see cref="IAscentGuidance.IsComplete"/>:
    /// orbit reached and the engines stopped). Fly it one fixed step per frame (<see cref="Fly"/>) or with real frame slicing
    /// and physics warp through the coordinator (<see cref="FlyFrames"/>).
    /// <para>An <see cref="ObserverPhase"/> integrates, step by step and with the integrator's own forces and mean mass,
    /// the Δv budget along the <b>Earth-relative</b> velocity v_r = v − ω × r (û its direction; the local vertical while
    /// v_r is still under 0.1 m/s): Δv expended (vacuum-equivalent, ∫θ·F_vac/m) = Δ|v_r| + gravity loss (∫−g·û) + drag
    /// loss (∫−A·û/m) + back-pressure loss (∫(F_vac,θ − F)/m) + steering loss (∫(|F| − F·û)/m) + the rotating frame's
    /// term ∫(ω × v)·û (dv_r/dt = dv/dt − ω × v). The Earth's rotation is then its own term of the inertial budget:
    /// rotation credit = |v| − |v_r| − ∫(ω × v)·û, so Δv expended = |v_final| − rotation credit + the losses (Humble,
    /// Henry &amp; Larson's bookkeeping). It also checks the rocket equation per burn segment
    /// (<see cref="Burns"/>).</para>
    /// </summary>
    public sealed class AscentMission
    {
        public const double TargetAltitude = 200000;

        /// <summary>The two-stage test launcher (<see cref="TestVehicles.TwoStageLauncher"/>).</summary>
        public AscentMission()
            : this(TestVehicles.TwoStageLauncher(), Parameters)
        {
        }

        public AscentMission(VehicleBlueprint blueprint, AscentParameters parameters)
            : this(blueprint, parameters, TestSimulation.Earth())
        {
        }

        /// <summary>Flies <paramref name="blueprint"/> in <paramref name="sim"/> (an Earth composition, e.g. over the shipping part assets).</summary>
        public AscentMission(VehicleBlueprint blueprint, AscentParameters parameters, TestSimulation sim)
        {
            Program = parameters;
            Sim = sim;
            _vehicle = Sim.SpawnOnPad(blueprint, TestVehicles.Cape).Id;
            StartMass = Sim.Mass.Get(Vehicle).Mass;
            StartSpeed = Vehicle.Velocity.Magnitude;
            Sim.Observer.OnStep = Observe;
        }

        /// <summary>
        /// The test launcher's program (lift-off thrust-to-weight 1.44): vertical to 50 m/s air speed, a 6° kick due east,
        /// the gravity turn at zero angle of attack through max-Q with the bucket at 33 kPa, the closed loop once q &lt; 1 kPa
        /// past max-Q (by 100 km at the latest), 4 g, fairing above 110 km below 10 Pa, done within 5 km of the target
        /// periapsis. From a sweep (pitch-over 30–70 m/s × kick 4–12° × handover 0.1–1 kPa): the least Δv that keeps the
        /// angle of attack under 3° above 5 kPa; a smaller kick lofts the trajectory and the closed loop pays in steering, a
        /// larger one at this thrust-to-weight flattens it into the dense air and tumbles it.
        /// </summary>
        /// <summary>
        /// The program's release and bucket tunables and powered guidance's (brief §A: h_safe 150 km, T_freeze 4 s, 1 % over 3
        /// cycles) as the shipping settings carry them (test data).
        /// </summary>
        const double ReleaseThrustToWeight = 1.2, BucketStart = 0.8, SafeAltitude = 150000.0, FreezeTime = 4.0, ConvergenceTolerance = 0.01;

        const int ConvergedCycles = 3;

        /// <summary>
        /// The launchers' attitude limits as the shipping settings carry them (<c>FlightControlSettings</c>; flight-dynamics brief M5
        /// finding 1): the command slews at ≤ 1°/s, the controller asks for ≤ 0.5°/s².
        /// </summary>
        public static readonly AttitudeLimits LauncherAttitudeLimits = new AttitudeLimits(1.0 * MathD.DegreesToRadians, 0.5 * MathD.DegreesToRadians);

        /// <summary>The insertion mode the missions fly (the shipping default).</summary>
        public const InsertionMode Insertion = InsertionMode.Direct;

        public static AscentParameters Parameters => new AscentParameters(
            targetAltitude: TargetAltitude, pitchOverSpeed: 50.0, pitchKick: 6.0 * MathD.DegreesToRadians,
            handoverDynamicPressure: 1000.0, handoverAltitude: 100000.0, launchAzimuth: 0.5 * System.Math.PI,
            maxAcceleration: 4.0 * 9.80665, maxDynamicPressure: 33000.0, jettisonAltitude: 110000.0, jettisonDynamicPressure: 10.0,
            orbitTolerance: 5000.0, steeringErrorLimit: 3.0 * MathD.DegreesToRadians, releaseThrustToWeight: ReleaseThrustToWeight,
            bucketStart: BucketStart, insertionMode: Insertion, safeAltitude: SafeAltitude, freezeTime: FreezeTime,
            convergenceTolerance: ConvergenceTolerance, convergedCycles: ConvergedCycles, tuning: GuidanceTuning.Default,
            attitudeLimits: LauncherAttitudeLimits);

        /// <summary>
        /// LV-1's program (three 16 m tanks: lift-off thrust-to-weight 1.44 on methalox): vertical to 35 m/s air speed, a 7°
        /// kick due east, the bucket keeping q under 40 kPa (it starts at 32 kPa and takes the throttle to 0.80: a shallow
        /// bucket around the natural 37 kPa peak), the rest as <see cref="Parameters"/>. From a sweep (pitch-over 20–70 m/s ×
        /// kick 3–8° × q limit 33–45 kPa): the least Δv that keeps the angle of attack under 3° above 5 kPa; a kick of 7° at
        /// 25 m/s already flattens it into the dense air and tumbles it, 4° or less lofts it. Max-Q ≈ 34.6 kPa at 8.5 km.
        /// The shipping defaults in <c>Gameplay/Flight/FlightControlSettings</c> carry these numbers.
        /// </summary>
        public static AscentParameters Lv1Parameters => new AscentParameters(
            targetAltitude: TargetAltitude, pitchOverSpeed: 35.0, pitchKick: 7.0 * MathD.DegreesToRadians,
            handoverDynamicPressure: 1000.0, handoverAltitude: 100000.0, launchAzimuth: 0.5 * System.Math.PI,
            maxAcceleration: 4.0 * 9.80665, maxDynamicPressure: 40000.0, jettisonAltitude: 110000.0, jettisonDynamicPressure: 10.0,
            orbitTolerance: 5000.0, steeringErrorLimit: 3.0 * MathD.DegreesToRadians, releaseThrustToWeight: ReleaseThrustToWeight,
            bucketStart: BucketStart, insertionMode: Insertion, safeAltitude: SafeAltitude, freezeTime: FreezeTime,
            convergenceTolerance: ConvergenceTolerance, convergedCycles: ConvergedCycles, tuning: GuidanceTuning.Default,
            attitudeLimits: LauncherAttitudeLimits);

        /// <summary>
        /// LV-9's program (lift-off thrust-to-weight 1.32; the shipping vehicle asset's <c>AscentProgramData</c>, built by
        /// <c>Lv9ContentBuilder.Program</c>: change both together), the mission values as <see cref="Lv1Parameters"/>. Kick 3.2°
        /// since S5 T2: under the launchers' attitude limits the kick is flown crisply (the command shaped, its motion fed forward)
        /// and the window moved ≈ 0.5° down; 3.2° keeps the most on the second stage (91 m/s; the old 3.8° now needs the third).
        /// </summary>
        public static AscentParameters Lv9Parameters => Lv9(30.0, 3.2, 35000.0, 1000.0, 100000.0);

        /// <summary>LV-9's program with the vehicle values given (for sweeps): pitch-over m/s, kick °, q limit Pa, hand-over Pa and m.</summary>
        public static AscentParameters Lv9(double pitchOverSpeed, double kickDegrees, double maxQ, double handoverQ, double handoverAltitude, double maxG = 4.0) =>
            new AscentParameters(
                targetAltitude: TargetAltitude, pitchOverSpeed: pitchOverSpeed, pitchKick: kickDegrees * MathD.DegreesToRadians,
                handoverDynamicPressure: handoverQ, handoverAltitude: handoverAltitude, launchAzimuth: 0.5 * System.Math.PI,
                maxAcceleration: maxG * 9.80665, maxDynamicPressure: maxQ, jettisonAltitude: 110000.0, jettisonDynamicPressure: 10.0,
                orbitTolerance: 5000.0, steeringErrorLimit: 3.0 * MathD.DegreesToRadians, releaseThrustToWeight: ReleaseThrustToWeight,
                bucketStart: BucketStart, insertionMode: Insertion, safeAltitude: SafeAltitude, freezeTime: FreezeTime,
            convergenceTolerance: ConvergenceTolerance, convergedCycles: ConvergedCycles, tuning: GuidanceTuning.Default,
            attitudeLimits: LauncherAttitudeLimits);

        public AscentParameters Program { get; }
        public TestSimulation Sim { get; }
        /// <summary>The vehicle flown, looked up by id (a loaded save replaces the state objects; S6 T5).</summary>
        public VehicleState Vehicle => Sim.Universe.TryGetVehicle(_vehicle, out VehicleState vehicle) ? vehicle : null;

        readonly VehicleId _vehicle;
        public double StartMass { get; }
        public double StartSpeed { get; }
        public double OrbitTime { get; private set; } = double.NaN;
        public StringBuilder Table { get; } = new StringBuilder();

        /// <summary>Peak loads per connection of the vehicle flown (on the pad, in flight), from the structure phase.</summary>
        public StructurePeaks Structure { get; } = new StructurePeaks();

        // The Δv budget (m/s), integrated by the observer against the Earth-relative velocity.
        public double DeltaVExpended { get; private set; }
        public double GravityLoss { get; private set; }
        public double DragLoss { get; private set; }
        public double PressureLoss { get; private set; }
        public double SteeringLoss { get; private set; }

        /// <summary>∫(ω × v)·û dt, m/s: the rotating frame's term of the Earth-relative budget.</summary>
        public double FrameTerm { get; private set; }

        /// <summary>The Earth-relative speed at launch (≈ 0 on the pad), m/s.</summary>
        public double StartRelativeSpeed { get; private set; } = double.NaN;

        /// <summary>The Earth-relative speed now, m/s.</summary>
        public double RelativeSpeed => (Vehicle.Velocity - Sim.Frames.RotationVelocityAt(Vehicle.ReferenceBody, Vehicle.Position)).Magnitude;

        /// <summary>What the Earth's rotation gave the orbit, m/s: |v| − |v_r| − <see cref="FrameTerm"/> (≈ ω·r·cos φ due east).</summary>
        public double RotationCredit => Vehicle.Velocity.Magnitude - RelativeSpeed - FrameTerm;

        /// <summary>
        /// The burn segments flown (a segment: the same engines burning with no part leaving): each one's integrated
        /// ∫θ·F_vac/m dt and the rocket equation's Isp_vac·g₀·ln(m₀/m_f) over its mass change.
        /// </summary>
        public IReadOnlyList<BurnSegment> Burns => _burns;

        /// <summary>One burn segment's integrated Δv and the rocket equation's, m/s.</summary>
        public readonly struct BurnSegment
        {
            public BurnSegment(double integrated, double rocketEquation, double startMass, double endMass)
            {
                Integrated = integrated;
                RocketEquation = rocketEquation;
                StartMass = startMass;
                EndMass = endMass;
            }

            public double Integrated { get; }
            public double RocketEquation { get; }
            public double StartMass { get; }
            public double EndMass { get; }
        }

        readonly List<BurnSegment> _burns = new List<BurnSegment>();
        double _segmentDeltaV, _segmentStartMass, _segmentEndMass, _segmentIsp = double.NaN;

        public double MaxAcceleration { get; private set; }

        /// <summary>The spans without thrust between powered flight (staging: separation to first thrust), s.</summary>
        public List<double> UnpoweredSpans { get; } = new List<double>();

        double _unpowered;

        /// <summary>The largest angle of attack while q &gt; <see cref="AngleOfAttackWatchPressure"/>, rad.</summary>
        public double MaxAngleOfAttackUnderLoad { get; private set; }

        public const double AngleOfAttackWatchPressure = 5000.0;

        /// <summary>The largest gimbal deflection of a firing engine, as a fraction of its range (|(g_x, g_y)|), over the ascent.</summary>
        public double MaxGimbal { get; private set; }

        /// <summary>The same while q &gt; <see cref="AngleOfAttackWatchPressure"/>.</summary>
        public double MaxGimbalUnderLoad { get; private set; }

        /// <summary>The lowest commanded throttle while q was above half the bucket limit (the bucket at work).</summary>
        public double MinThrottleNearMaxQ { get; private set; } = 1.0;

        /// <summary>Time from launch at which the bucket first throttled down (commanded throttle under 1 with q above the bucket start), s; NaN if never.</summary>
        public double ThrottleDownTime { get; private set; } = double.NaN;

        double _launchTime = double.NaN;
        double _nextRow;

        /// <summary>Engages the program on the vehicle's input, as the game's flight-control presenter does.</summary>
        public void Engage() => Sim.Inputs.Write(Vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 0).WithAscent(Program));

        /// <summary>True once the program has disengaged itself on completion (and says so: <see cref="ProgramOutcome.Completed"/>).</summary>
        public bool Completed => !Vehicle.Program.Engaged
                                 && Vehicle.Program.Outcome == ProgramOutcome.Completed && Sim.Guidance.IsComplete(Sim.Reader(Vehicle), Program);

        /// <summary>One fixed step per frame at ×1 until the program completes or <paramref name="maxSeconds"/>.</summary>
        public bool Fly(double maxSeconds)
        {
            Engage();
            WriteHeader();
            int steps = (int)(maxSeconds / Sim.Settings.FixedStep);
            for (int i = 0; i < steps; i++)
            {
                Sim.Steps(1);
                if (Completed)
                {
                    return Finish();
                }

                if (LetGo())
                {
                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// Frames of <paramref name="frameSeconds"/> at <paramref name="warp"/> through <see cref="ISimulationCoordinator.Advance"/>
        /// (whole steps per frame, remainder carried, as the game's loop does) until the program completes.
        /// </summary>
        public bool FlyFrames(double maxSeconds, double frameSeconds, double warp)
        {
            Engage();
            WriteHeader();
            Sim.Clock.RequestWarpRate(warp);
            double end = Sim.Universe.Time + maxSeconds;
            while (Sim.Universe.Time < end)
            {
                Sim.Coordinator.Advance(frameSeconds);
                Sim.FrameDone();
                if (Completed)
                {
                    Sim.Clock.RequestWarpRate(1);
                    return Finish();
                }

                if (LetGo())
                {
                    return false;
                }
            }

            return false;
        }

        /// <summary>True (and says why) once the program has let go other than by completing.</summary>
        bool LetGo()
        {
            ProgramOutcome outcome = Vehicle.Program.Outcome;
            if (outcome == ProgramOutcome.None || outcome == ProgramOutcome.Completed)
            {
                return false;
            }

            NUnit.Framework.TestContext.WriteLine($"the program let go at t+{Sim.Universe.Time - _launchTime:F1} s: {outcome} ({Vehicle.Program.Report.Value1:F1}), " +
                                  $"{Vehicle.Program.Refusal}");
            return true;
        }

        bool Finish()
        {
            CloseSegment();
            OrbitTime = Sim.Universe.Time - _launchTime;
            Row(OrbitTime);
            return true;
        }

        /// <summary>
        /// One whole second of flight in the load trace: the worst joint utilisation over the second (and its joint and
        /// component), the dynamic pressure, angle of attack, body rate and the largest gimbal at its end.
        /// </summary>
        public readonly struct LoadSecond
        {
            public LoadSecond(double time, double utilisation, string joint, LoadComponent governing, double dynamicPressure, double angleOfAttack,
                double rate, double gimbal, double angularAcceleration)
            {
                Time = time;
                Utilisation = utilisation;
                Joint = joint;
                Governing = governing;
                DynamicPressure = dynamicPressure;
                AngleOfAttack = angleOfAttack;
                Rate = rate;
                Gimbal = gimbal;
                AngularAcceleration = angularAcceleration;
            }

            public double Time { get; }
            public double Utilisation { get; }
            public string Joint { get; }
            public LoadComponent Governing { get; }
            public double DynamicPressure { get; }
            public double AngleOfAttack { get; }
            public double Rate { get; }
            public double Gimbal { get; }

            /// <summary>The largest body angular acceleration over the second, rad/s².</summary>
            public double AngularAcceleration { get; }

            public override string ToString() =>
                $"T+{Time,5:F0} s | {Utilisation * 100,5:F1} % {Governing,-11} {Joint,-56} | q {DynamicPressure / 1000,6:F2} kPa | AoA {AngleOfAttack * MathD.RadiansToDegrees,5:F2}° | " +
                $"ω {Rate * MathD.RadiansToDegrees,5:F2}°/s | ω̇ {AngularAcceleration * MathD.RadiansToDegrees,6:F3}°/s² | gimbal {Gimbal,4:P0}";
        }

        /// <summary>The flight second by second (<see cref="LoadSecond"/>), from lift-off.</summary>
        public List<LoadSecond> LoadTrace { get; } = new List<LoadSecond>();

        double _traceUtilisation, _traceAcceleration;
        string _traceJoint = "";
        LoadComponent _traceGoverning;
        Vector3d _lastRate;

        void TraceLoads(VehicleState vehicle, double t, in StepContext context)
        {
            StructuralLoads loads = vehicle.Structure;
            if (loads.IsLoaded)
            {
                for (int i = 0; i < loads.Count; i++)
                {
                    ConnectionLoad load = loads[i];
                    if (load.Utilisation > _traceUtilisation)
                    {
                        _traceUtilisation = load.Utilisation;
                        _traceJoint = load.ParentName + " → " + load.ChildName;
                        _traceGoverning = load.Governing;
                    }
                }
            }

            if (context.DeltaTime > 0)
            {
                _traceAcceleration = System.Math.Max(_traceAcceleration, (vehicle.AngularVelocity - _lastRate).Magnitude / context.DeltaTime);
            }

            _lastRate = vehicle.AngularVelocity;
            if (t >= LoadTrace.Count + 1)
            {
                FlightConditions air = Sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
                LoadTrace.Add(new LoadSecond(LoadTrace.Count + 1, _traceUtilisation, _traceJoint, _traceGoverning, air.DynamicPressure, air.AngleOfAttack,
                    vehicle.AngularVelocity.Magnitude, Gimbal(vehicle), _traceAcceleration));
                _traceUtilisation = 0;
                _traceAcceleration = 0;
            }
        }

        void Observe(UniverseState universe, StepContext context)
        {
            VehicleState vehicle = Vehicle;
            Structure.Record(vehicle.Structure, double.IsNaN(_launchTime) ? 0 : context.Time - _launchTime);
            if (!double.IsNaN(_launchTime) && vehicle.Situation != Situation.Destroyed)
            {
                TraceLoads(vehicle, context.Time - _launchTime, in context);
            }

            if (vehicle.Situation == Situation.Prelaunch || vehicle.Situation == Situation.Destroyed || vehicle.Situation == Situation.Coasting)
            {
                return;
            }

            if (double.IsNaN(_launchTime))
            {
                _launchTime = context.Time;
            }

            double dt = context.DeltaTime;
            ForceAccumulator forces = vehicle.Forces;
            double endMass = Sim.Mass.Get(vehicle).Mass;
            double mass = endMass + 0.5 * forces.MassExpelled;
            Vector3d velocity = vehicle.Velocity;
            Vector3d omega = Sim.Frames.AngularVelocity(vehicle.ReferenceBody);
            Vector3d relative = velocity - Vector3d.Cross(omega, vehicle.Position);
            Vector3d along = relative.Magnitude > 0.1 ? relative.Normalized : vehicle.Position.Normalized;
            if (double.IsNaN(StartRelativeSpeed))
            {
                StartRelativeSpeed = relative.Magnitude;
            }

            Vector3d thrust = Vector3d.Zero;
            Vector3d aero = Vector3d.Zero;
            PartForceRecords records = forces.Parts;
            if (records.StepIndex == context.StepIndex)
            {
                for (int k = 0; k < records.Count; k++)
                {
                    PartForceRecord record = records[k];
                    if (record.Source == PartForceSource.Thrust) thrust += record.Force; else if (record.Source == PartForceSource.Aerodynamic) aero += record.Force;
                }
            }

            thrust = vehicle.Attitude.Rotate(thrust);
            aero = vehicle.Attitude.Rotate(aero);
            double vacuum = VacuumThrust(vehicle, out double actual, out double massFlow);

            if (!(vacuum > 0))
            {
                _unpowered += dt;
            }
            else if (_unpowered > 0)
            {
                UnpoweredSpans.Add(_unpowered);
                _unpowered = 0;
            }

            DeltaVExpended += vacuum / mass * dt;
            PressureLoss += (vacuum - actual) / mass * dt;
            SteeringLoss += (thrust.Magnitude - Vector3d.Dot(thrust, along)) / mass * dt;
            DragLoss += -Vector3d.Dot(aero, along) / mass * dt;
            GravityLoss += -Vector3d.Dot(forces.GravityAcceleration, along) * dt;
            FrameTerm += Vector3d.Dot(Vector3d.Cross(omega, velocity), along) * dt;
            MaxAcceleration = System.Math.Max(MaxAcceleration, forces.Force.Magnitude / mass);
            Segment(vacuum, massFlow, mass, endMass + forces.MassExpelled, endMass, dt);

            FlightConditions air = Sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, velocity, vehicle.Attitude);
            double gimbal = Gimbal(vehicle);
            MaxGimbal = System.Math.Max(MaxGimbal, gimbal);
            if (air.DynamicPressure > AngleOfAttackWatchPressure)
            {
                MaxAngleOfAttackUnderLoad = System.Math.Max(MaxAngleOfAttackUnderLoad, air.AngleOfAttack);
                MaxGimbalUnderLoad = System.Math.Max(MaxGimbalUnderLoad, gimbal);
            }

            if (air.DynamicPressure > 0.5 * Program.MaxDynamicPressure)
            {
                MinThrottleNearMaxQ = System.Math.Min(MinThrottleNearMaxQ, vehicle.Throttle);
            }

            if (double.IsNaN(ThrottleDownTime) && vehicle.Throttle < 0.999 && air.DynamicPressure > Program.BucketStart * Program.MaxDynamicPressure)
            {
                ThrottleDownTime = context.Time - _launchTime;
            }

            if (context.Time - _launchTime >= _nextRow)
            {
                Row(context.Time - _launchTime);
                _nextRow = 20 * (System.Math.Floor((context.Time - _launchTime) / 20) + 1);
            }
        }

        static double Gimbal(VehicleState vehicle)
        {
            double largest = 0;
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is EngineModuleState engine && engine.CurrentThrust > 0)
                    {
                        largest = System.Math.Max(largest, System.Math.Sqrt(engine.GimbalX * engine.GimbalX + engine.GimbalY * engine.GimbalY));
                    }
                }
            }

            return largest;
        }

        /// <summary>
        /// Folds one step into the current burn segment, closing it when the burn stops, its effective vacuum Isp changes
        /// (other engines) or the step began lighter than the last one ended (a part left: staging, the fairing).
        /// </summary>
        void Segment(double vacuum, double massFlow, double meanMass, double startMass, double endMass, double dt)
        {
            bool burning = vacuum > 0 && massFlow > 0;
            double isp = burning ? vacuum / (massFlow * PhysicalConstants.StandardGravity) : double.NaN;
            bool continues = burning && !double.IsNaN(_segmentIsp) && System.Math.Abs(isp - _segmentIsp) < 1e-9 * isp
                             && System.Math.Abs(startMass - _segmentEndMass) < 1e-6 * startMass;
            if (!continues)
            {
                CloseSegment();
                if (burning)
                {
                    _segmentIsp = isp;
                    _segmentStartMass = startMass;
                    _segmentDeltaV = 0;
                }
            }

            if (burning)
            {
                _segmentDeltaV += vacuum / meanMass * dt;
                _segmentEndMass = endMass;
            }
        }

        void CloseSegment()
        {
            if (!double.IsNaN(_segmentIsp) && _segmentEndMass < _segmentStartMass)
            {
                _burns.Add(new BurnSegment(_segmentDeltaV, _segmentIsp * PhysicalConstants.StandardGravity * System.Math.Log(_segmentStartMass / _segmentEndMass),
                    _segmentStartMass, _segmentEndMass));
            }

            _segmentIsp = double.NaN;
        }

        /// <summary>
        /// The running engines' thrust at their throttle in vacuum, and (out) what they actually give, N, and their propellant
        /// mass flow, kg/s.
        /// </summary>
        double VacuumThrust(VehicleState vehicle, out double actual, out double massFlow)
        {
            double vacuum = 0;
            actual = 0;
            massFlow = 0;
            foreach (PartState part in vehicle.Parts)
            {
                PartDefinition definition = Sim.Parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is EngineModuleState state && state.CurrentThrust > 0)
                    {
                        vacuum += EnginePerformance.Thrust(engine, state.Throttle, 0);
                        actual += state.CurrentThrust;
                        massFlow += EnginePerformance.MassFlow(engine, state.Throttle);
                    }
                }
            }

            return vacuum;
        }

        void WriteHeader() =>
            Table.AppendLine("    t s |  alt km | v_air m/s |  Mach |  q kPa | AoA ° | pitch ° | thr |   mass t |  Ap km |  Pe km");

        void Row(double t)
        {
            Sim.Orbits.TryGet(Vehicle.Id, out OrbitReadout readout);
            FlightConditions air = readout.Local.Air;
            Table.AppendLine(
                $"{t,7:F1} | {readout.Local.Altitude / 1000,7:F2} | {air.AirSpeed,9:F1} | {air.Mach,5:F2} | {air.DynamicPressure / 1000,6:F2} | " +
                $"{air.AngleOfAttack * MathD.RadiansToDegrees,5:F2} | {readout.Local.Pitch * MathD.RadiansToDegrees,7:F1} | {Vehicle.Throttle,3:F2} | " +
                $"{Sim.Mass.Get(Vehicle).Mass / 1000,8:F2} | {Clip(readout.Orbit.ApoapsisAltitude / 1000),6:F1} | {Clip(readout.Orbit.PeriapsisAltitude / 1000),6:F1}");
        }

        /// <summary>Propellant left on the orbiter, kg.</summary>
        public double PropellantLeft()
        {
            double left = 0;
            foreach (PartState part in Vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is TankModuleState tank)
                    {
                        left += tank.Amount;
                    }
                }
            }

            return left;
        }

        static double Clip(double km) => System.Math.Max(-9999.9, System.Math.Min(99999.9, km));
    }
}

using System.Text;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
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
    /// the Δv budget along the inertial velocity: Δv expended (vacuum-equivalent, ∫θ·F_vac/m) = Δ|v| + gravity loss
    /// (∫−g·v̂) + drag loss (∫−A·v̂/m) + back-pressure loss (∫(F_vac,θ − F)/m) + steering loss (∫(|F| − F·v̂)/m).</para>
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
            Vehicle = Sim.SpawnOnPad(blueprint, TestVehicles.Cape);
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
        /// <summary>The program's release, bucket, cut-off and time-to-go tunables as the shipping settings carry them (test data).</summary>
        const double ReleaseThrustToWeight = 1.2, BucketStart = 0.8, CutoffMargin = 500.0, MinTimeToGo = 5.0;

        public static AscentParameters Parameters => new AscentParameters(
            TargetAltitude, 50.0, 6.0 * MathD.DegreesToRadians, 1000.0, 100000.0, 0.5 * System.Math.PI, 4.0 * 9.80665,
            33000.0, 110000.0, 10.0, 5000.0, 3.0 * MathD.DegreesToRadians, ReleaseThrustToWeight, BucketStart, CutoffMargin, MinTimeToGo);

        /// <summary>
        /// LV-1's program (lift-off thrust-to-weight 1.96 on methalox): as <see cref="Parameters"/> but the kick of 11° at
        /// 20 m/s — the stiffer vehicle needs an earlier, larger kick or it lofts. Retuned with slender-body lift (an
        /// aerodynamically unstable stack flying on its gimbals) and the 3° steering-error limit, which turns the kick into a
        /// ramp (peak gimbal 26 % of range instead of a step to 100 %): from a sweep (limit 3–5° × pitch-over 15–40 m/s ×
        /// kick 8–14°), the least Δv that keeps the angle of attack under 3° above 5 kPa and every joint under 60 %; 11.5°
        /// or a later pitch-over passes 3°, 14° tumbles it. The shipping defaults in
        /// <c>Gameplay/Flight/FlightControlSettings</c> carry these numbers.
        /// </summary>
        public static AscentParameters Lv1Parameters => new AscentParameters(
            TargetAltitude, 20.0, 11.0 * MathD.DegreesToRadians, 1000.0, 100000.0, 0.5 * System.Math.PI, 4.0 * 9.80665,
            33000.0, 110000.0, 10.0, 5000.0, 3.0 * MathD.DegreesToRadians, ReleaseThrustToWeight, BucketStart, CutoffMargin, MinTimeToGo);

        public AscentParameters Program { get; }
        public TestSimulation Sim { get; }
        public VehicleState Vehicle { get; }
        public double StartMass { get; }
        public double StartSpeed { get; }
        public double OrbitTime { get; private set; } = double.NaN;
        public StringBuilder Table { get; } = new StringBuilder();

        /// <summary>Peak loads per connection of the vehicle flown (on the pad, in flight), from the structure phase.</summary>
        public StructurePeaks Structure { get; } = new StructurePeaks();

        // The Δv budget (m/s), integrated by the observer.
        public double DeltaVExpended { get; private set; }
        public double GravityLoss { get; private set; }
        public double DragLoss { get; private set; }
        public double PressureLoss { get; private set; }
        public double SteeringLoss { get; private set; }

        public double MaxAcceleration { get; private set; }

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

        /// <summary>True once the program has disengaged itself on completion.</summary>
        public bool Completed => Sim.Inputs.TryRead(Vehicle.Id, out ControlInput input) && !input.AscentEngaged
                                 && Sim.Guidance.IsComplete(Sim.Reader(Vehicle), Program);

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
                if (Completed)
                {
                    Sim.Clock.RequestWarpRate(1);
                    return Finish();
                }
            }

            return false;
        }

        bool Finish()
        {
            OrbitTime = Sim.Universe.Time - _launchTime;
            Row(OrbitTime);
            return true;
        }

        void Observe(UniverseState universe, StepContext context)
        {
            VehicleState vehicle = Vehicle;
            Structure.Record(vehicle.Structure, double.IsNaN(_launchTime) ? 0 : context.Time - _launchTime);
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
            double mass = Sim.Mass.Get(vehicle).Mass + 0.5 * forces.MassExpelled;
            Vector3d velocity = vehicle.Velocity;
            Vector3d along = velocity.Normalized;

            Vector3d thrust = Vector3d.Zero;
            Vector3d aero = Vector3d.Zero;
            PartForceRecords records = forces.Parts;
            if (records.StepIndex == context.StepIndex)
            {
                for (int k = 0; k < records.Count; k++)
                {
                    PartForceRecord record = records[k];
                    if (record.Source == PartForceSource.Thrust) thrust += record.Force; else aero += record.Force;
                }
            }

            thrust = vehicle.Attitude.Rotate(thrust);
            aero = vehicle.Attitude.Rotate(aero);
            double vacuum = VacuumThrust(vehicle, out double actual);

            DeltaVExpended += vacuum / mass * dt;
            PressureLoss += (vacuum - actual) / mass * dt;
            SteeringLoss += (thrust.Magnitude - Vector3d.Dot(thrust, along)) / mass * dt;
            DragLoss += -Vector3d.Dot(aero, along) / mass * dt;
            GravityLoss += -Vector3d.Dot(forces.GravityAcceleration, along) * dt;
            MaxAcceleration = System.Math.Max(MaxAcceleration, forces.Force.Magnitude / mass);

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

        /// <summary>The running engines' thrust at their throttle in vacuum, and (out) what they actually give, N.</summary>
        double VacuumThrust(VehicleState vehicle, out double actual)
        {
            double vacuum = 0;
            actual = 0;
            foreach (PartState part in vehicle.Parts)
            {
                PartDefinition definition = Sim.Parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is EngineModuleState state && state.CurrentThrust > 0)
                    {
                        vacuum += EnginePerformance.Thrust(engine, state.Throttle, 0);
                        actual += state.CurrentThrust;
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

using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// An ascent's Δv budget, integrated step by step with the integrator's own forces and mean mass (the one home of these integrals: the
    /// tests' <c>AscentMission</c> and the proofs' recorder both fold their steps in here). Along the <b>surface-relative</b> velocity
    /// v_r = v − ω × r (û its direction; the local vertical while v_r is still under 0.1 m/s): Δv expended (vacuum-equivalent, ∫θ·F_vac/m) =
    /// Δ|v_r| + gravity loss (∫−g·û) + drag loss (∫−A·û/m) + back-pressure loss (∫(F_vac,θ − F)/m) + steering loss (∫(|F| − F·û)/m) + the
    /// rotating frame's term ∫(ω × v)·û (dv_r/dt = dv/dt − ω × v). The body's rotation is then its own term of the inertial budget:
    /// rotation credit = |v| − |v_r| − ∫(ω × v)·û, so Δv expended = |v_final| − rotation credit + the losses (Humble, Henry &amp; Larson's
    /// bookkeeping). Steps on the pad, coasting (on rails) or after the vehicle is destroyed are not folded in. Single-threaded.
    /// </summary>
    public sealed class AscentBudget
    {
        readonly IMassProperties _mass;
        readonly IBodyFrames _frames;
        readonly IPartCatalog _parts;

        public AscentBudget(IMassProperties mass, IBodyFrames frames, IPartCatalog parts)
        {
            _mass = mass;
            _frames = frames;
            _parts = parts;
        }

        public double DeltaVExpended { get; private set; }
        public double GravityLoss { get; private set; }
        public double DragLoss { get; private set; }
        public double PressureLoss { get; private set; }
        public double SteeringLoss { get; private set; }

        /// <summary>∫(ω × v)·û dt, m/s: the rotating frame's term of the surface-relative budget.</summary>
        public double FrameTerm { get; private set; }

        /// <summary>The surface-relative speed at the first step folded in (≈ 0 on the pad), m/s; NaN before.</summary>
        public double StartRelativeSpeed { get; private set; } = double.NaN;

        /// <summary>The largest |F|/m over the folded steps, m/s².</summary>
        public double MaxAcceleration { get; private set; }

        /// <summary>The simulation time of the first step folded in (lift-off), s; NaN before.</summary>
        public double LaunchTime { get; private set; } = double.NaN;

        // The last folded step's figures (the tests' burn-segment bookkeeping reads them).
        public double StepVacuumThrust { get; private set; }
        public double StepThrust { get; private set; }
        public double StepMassFlow { get; private set; }
        public double StepMeanMass { get; private set; }
        public double StepEndMass { get; private set; }

        /// <summary>The losses so far.</summary>
        public AscentLosses Losses => new AscentLosses(DeltaVExpended, GravityLoss, DragLoss, SteeringLoss, PressureLoss);

        /// <summary>Folds one step of <paramref name="vehicle"/> in; false (nothing folded) on the pad, coasting or destroyed.</summary>
        public bool Fold(VehicleState vehicle, in StepContext context)
        {
            if (vehicle.Situation == Situation.Prelaunch || vehicle.Situation == Situation.Destroyed || vehicle.Situation == Situation.Coasting)
            {
                return false;
            }

            if (double.IsNaN(LaunchTime))
            {
                LaunchTime = context.Time;
            }

            double dt = context.DeltaTime;
            ForceAccumulator forces = vehicle.Forces;
            double endMass = _mass.Get(vehicle).Mass;
            double mass = endMass + 0.5 * forces.MassExpelled;
            Vector3d velocity = vehicle.Velocity;
            Vector3d omega = _frames.AngularVelocity(vehicle.ReferenceBody);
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

            DeltaVExpended += vacuum / mass * dt;
            PressureLoss += (vacuum - actual) / mass * dt;
            SteeringLoss += (thrust.Magnitude - Vector3d.Dot(thrust, along)) / mass * dt;
            DragLoss += -Vector3d.Dot(aero, along) / mass * dt;
            GravityLoss += -Vector3d.Dot(forces.GravityAcceleration, along) * dt;
            FrameTerm += Vector3d.Dot(Vector3d.Cross(omega, velocity), along) * dt;
            MaxAcceleration = System.Math.Max(MaxAcceleration, forces.Force.Magnitude / mass);
            StepVacuumThrust = vacuum;
            StepThrust = actual;
            StepMassFlow = massFlow;
            StepMeanMass = mass;
            StepEndMass = endMass;
            return true;
        }

        /// <summary>
        /// The running engines' thrust at their throttle in vacuum, and (out) what they actually give, N, and their propellant mass flow, kg/s.
        /// </summary>
        double VacuumThrust(VehicleState vehicle, out double actual, out double massFlow)
        {
            double vacuum = 0;
            actual = 0;
            massFlow = 0;
            foreach (PartState part in vehicle.Parts)
            {
                PartDefinition definition = _parts.Get(part.DefinitionId);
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
    }

    /// <summary>An ascent's Δv expended and where it went (m/s; the gravity, drag, steering and back-pressure losses of <see cref="AscentBudget"/>).</summary>
    public readonly struct AscentLosses
    {
        public AscentLosses(double expended, double gravity, double drag, double steering, double pressure)
        {
            Expended = expended;
            Gravity = gravity;
            Drag = drag;
            Steering = steering;
            Pressure = pressure;
        }

        public double Expended { get; }
        public double Gravity { get; }
        public double Drag { get; }
        public double Steering { get; }
        public double Pressure { get; }

        public override string ToString() => $"Δv {Expended:F0} m/s (gravity {Gravity:F0}, drag {Drag:F0}, steering {Steering:F0}, pressure {Pressure:F0})";
    }
}

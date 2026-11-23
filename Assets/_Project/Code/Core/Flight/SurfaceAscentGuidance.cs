using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>The guided insertion of ASCENT from a surface (M5 brief §A step 4): powered explicit guidance to the insertion state.</summary>
    public interface ISurfaceAscentGuidance
    {
        /// <summary>One corrector cycle (a start when <paramref name="memory"/> is idle; sensing only once frozen) on the departing stage.</summary>
        PoweredGuidanceMemory Cycle(IVehicleReader vehicle, in PoweredGuidanceMemory memory, in SurfaceAscentMemory ascent, double time);

        /// <summary>True when the solution may be steered on.</summary>
        bool IsConverged(in PoweredGuidanceMemory memory);

        /// <summary>The solution's thrust direction at <paramref name="time"/> (inertial unit).</summary>
        Vector3d Steering(in PoweredGuidanceMemory memory, double time);

        /// <summary>The in-step cut-off once frozen (s inside the step, or its start for an overshoot); NaN when not this step.</summary>
        double CutOffTime(IVehicleReader vehicle, in PoweredGuidanceMemory memory, double throttle, in StepContext context);

        /// <summary>The inertial speed at insertion: the periapsis speed of the insertion × apoapsis orbit about <paramref name="body"/>, m/s.</summary>
        double InsertionSpeed(BodyId body);
    }

    /// <summary>
    /// The reference <see cref="ISurfaceAscentGuidance"/>: <see cref="IPoweredGuidance"/> (UPFG-lite, as LM ascent guidance after its vertical
    /// rise; Bennett, NASA TN D-6846) to r = R + h_ins, γ = 0, v = the periapsis speed of h_ins × h_apo,
    /// v_p = √(μ·2r_a/(r_p(r_p + r_a))) (1,692.3 m/s for 15 × 100 km, brief §A), in the plane the program fixed at lift-off, downrange
    /// free; Direct mode, no g-limit (burnout 1.35 g). One stage: the departing stage's thrust and exhaust velocity at full throttle,
    /// from the vehicle's mass now. Cut-off inside the step by <see cref="ICutOffForecast"/>, as the Earth ascent's.
    /// </summary>
    public sealed class SurfaceAscentGuidance : ISurfaceAscentGuidance
    {
        readonly IPoweredGuidance _guidance;
        readonly IBodyCatalog _bodies;
        readonly ILiftOffStage _stage;
        readonly ICutOffForecast _cutOff;
        readonly SurfaceAscentSettings _settings;
        readonly BurnStage[] _plan = new BurnStage[1];

        public SurfaceAscentGuidance(IPoweredGuidance guidance, IBodyCatalog bodies, ILiftOffStage stage, ICutOffForecast cutOff, SurfaceAscentSettings settings)
        {
            _guidance = guidance;
            _bodies = bodies;
            _stage = stage;
            _cutOff = cutOff;
            _settings = settings;
        }

        public double InsertionSpeed(BodyId body)
        {
            CelestialBodyDefinition definition = _bodies.Get(body);
            double rp = definition.Radius + _settings.InsertionAltitude, ra = definition.Radius + _settings.ApoapsisAltitude;
            return System.Math.Sqrt(definition.GravitationalParameter * 2.0 * ra / (rp * (rp + ra)));
        }

        public PoweredGuidanceMemory Cycle(IVehicleReader vehicle, in PoweredGuidanceMemory memory, in SurfaceAscentMemory ascent, double time)
        {
            var navigation = new NavigationState(vehicle.ReferenceBody, time, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            if (memory.Status == PoweredGuidanceStatus.Frozen || memory.Status == PoweredGuidanceStatus.CutOff)
            {
                return _guidance.Sense(in memory, in navigation);
            }

            LiftOffStage stage = _stage.Read(vehicle, ascent.ReleaseActivation, ascent.IgnitionActivation);
            StageSummary summary = stage.Summary;
            double propellant = System.Math.Max(vehicle.Mass - summary.MassAtBurnout, 0.0);
            _plan[0] = new BurnStage(summary.Thrust, summary.ExhaustVelocity, vehicle.Mass, propellant, 0.0);
            PoweredTarget target = Target(vehicle.ReferenceBody, ascent.PlaneNormal);
            PoweredGuidanceMemory next = memory.Status == PoweredGuidanceStatus.Idle
                ? _guidance.Start(in navigation, in target, _plan, 1, vehicle.CurrentStage)
                : _guidance.Cycle(in memory, in navigation, in target, _plan, 1);
            next.HasConverged |= _guidance.IsConverged(in next, in target);
            return next;
        }

        public bool IsConverged(in PoweredGuidanceMemory memory) => memory.HasConverged || memory.Status == PoweredGuidanceStatus.Frozen;

        public Vector3d Steering(in PoweredGuidanceMemory memory, double time) => _guidance.Steering(in memory, time);

        public double CutOffTime(IVehicleReader vehicle, in PoweredGuidanceMemory memory, double throttle, in StepContext context)
        {
            if (memory.Status != PoweredGuidanceStatus.Frozen)
            {
                return double.NaN;
            }

            double along = Vector3d.Dot(memory.VelocityToGo, Steering(in memory, context.Time));
            if (along <= 0)
            {
                return context.Time;
            }

            CutOffPlan plan = _cutOff.Plan(vehicle.Id, throttle, context.Time, context.DeltaTime, along);
            return plan.CutsInStep ? context.Time + plan.Fraction * context.DeltaTime : double.NaN;
        }

        PoweredTarget Target(BodyId body, Vector3d plane)
        {
            CelestialBodyDefinition definition = _bodies.Get(body);
            double radius = definition.Radius + _settings.InsertionAltitude;
            return new PoweredTarget(radius, definition.GravitationalParameter, InsertionMode.Direct, radius, double.PositiveInfinity, _settings.ConvergenceTolerance,
                    _settings.ConvergedCycles, _settings.FreezeTime, _settings.Tuning)
                .InPlane(plane)
                .WithCutOffVelocity(0.0, InsertionSpeed(body), 0.0);
        }
    }
}

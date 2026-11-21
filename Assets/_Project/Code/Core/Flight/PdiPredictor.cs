using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IPdiPredictor"/>: the coast from the gravity model, the braking solution from
    /// <see cref="IBrakingGuidance"/>, the gate from <see cref="IDescentSiteGeometry"/>. The scan samples the coast every
    /// <see cref="DescentTimings.PdiScanStep"/> over one orbit (warm-started sample to sample) and bisects the bracket.
    /// </summary>
    public sealed class PdiPredictor : IPdiPredictor
    {
        /// <summary>Bisection steps refining the PDI time inside one scan step (2⁻¹⁶ of it).</summary>
        const int Bisections = 16;

        /// <summary>Stages read for the braking half-time on the track (the current stage is all it uses).</summary>
        const int StageBuffer = 8;

        readonly DescentEnvironment _world;
        readonly IBrakingGuidance _braking;
        readonly IDescentSiteGeometry _geometry;
        readonly IDescentThrust _thrust;
        readonly DescentSettings _settings;
        readonly StageSummary[] _stage = new StageSummary[StageBuffer];

        public PdiPredictor(DescentEnvironment world, IBrakingGuidance braking, IDescentSiteGeometry geometry, IDescentThrust thrust, DescentSettings settings)
        {
            _world = world;
            _braking = braking;
            _geometry = geometry;
            _thrust = thrust;
            _settings = settings;
        }

        public double Predict(IVehicleReader vehicle, in DescentMemory memory, double now, double from)
        {
            if (!_thrust.TryBurnStage(vehicle, _settings.BrakingThrottle, out BurnStage stage))
            {
                return double.NaN;
            }

            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _world.Bodies.Get(body);
            StateVector state = vehicle.State;
            double horizon = Period(state, definition.GravitationalParameter);
            double step = _settings.Timings.PdiScanStep;
            double reach = _settings.PdiBracketArc * definition.Radius;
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

        public PoweredGuidanceMemory SolveAt(BodyId body, StateVector state, double time, Vector3d sensed, in DescentMemory memory, in BurnStage stage,
            PoweredGuidanceMemory warm, out double miss)
        {
            var navigation = new NavigationState(body, time, state.Position, state.Velocity, sensed);
            PoweredGuidanceMemory solution = warm;
            solution.SensedAtCycle = sensed;
            solution.CycleTime = time;
            BrakingGate gate = default;
            for (int pass = 0; pass < 2; pass++)
            {
                gate = _geometry.HighGate(in memory, time + System.Math.Max(0.0, solution.TimeToGo));
                solution = _braking.Solve(in solution, in navigation, in gate, in stage);
            }

            miss = _braking.Miss(in solution, in gate);
            return solution;
        }

        /// <summary>
        /// The periapsis found by a scan along the coast (<see cref="DescentTimings.TrackScanStep"/>), the braking half-time
        /// v_p/(2·θ_b·a_max) past it.
        /// </summary>
        public GeodeticCoordinate SiteOnTrack(IVehicleReader vehicle, double now)
        {
            BodyId body = vehicle.ReferenceBody;
            StateVector state = vehicle.State;
            double period = Period(state, _world.Bodies.Get(body).GravitationalParameter);
            double best = double.PositiveInfinity, at = 0;
            for (double t = 0; t <= period; t += _settings.Timings.TrackScanStep)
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

        /// <summary>The orbit's period from vis-viva, s; <see cref="DescentTimings.OpenOrbitHorizon"/> on an open orbit.</summary>
        double Period(StateVector state, double mu)
        {
            double alpha = 2.0 / state.Position.Magnitude - state.Velocity.SqrMagnitude / mu;
            return alpha > 0 ? MathD.TwoPi / System.Math.Sqrt(mu * alpha * alpha * alpha) : _settings.Timings.OpenOrbitHorizon;
        }
    }
}

using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>Proposes the trans-Earth injection from a low orbit about a moon (M5 brief §B; UX §7.1): the game's planner calls it.</summary>
    public interface ITransEarthPlanner
    {
        /// <summary>
        /// The TEI from <paramref name="state"/> (about <paramref name="body"/> at <paramref name="time"/>), no earlier than
        /// <paramref name="earliest"/>, entering the parent's atmosphere <paramref name="returnTime"/> after the burn at the planning angle.
        /// </summary>
        ReturnProposal Propose(BodyId body, StateVector state, double time, double earliest, double returnTime);
    }

    /// <summary>Proposes a mid-course correction on a return (M5 brief §B "MCC"; UX §7.5): the least Δv that puts γ_EI on the planning angle.</summary>
    public interface IReturnCorrectionPlanner
    {
        /// <summary>The correction at <paramref name="nodeTime"/> on the coast from <paramref name="state"/> (about <paramref name="body"/> at <paramref name="time"/>).</summary>
        ReturnProposal Correct(BodyId body, StateVector state, double time, double nodeTime);
    }

    /// <summary>
    /// The reference <see cref="ITransEarthPlanner"/> and <see cref="IReturnCorrectionPlanner"/>, through the trajectory predictor (model-
    /// agnostic: it reads the predicted patches) and the parent's entry corridor.
    /// <list type="bullet">
    /// <item><b>The aim</b>, read off the parent's first patch after the node: its vacuum perigee r_p against the perigee r_p* that crosses
    /// the interface at the planning γ with the patch's own energy (h* = r_EI·v_EI·cos γ*, r_p* = h*²/(μ(1 + e*))) — perigee, not γ,
    /// because it is defined (and smooth) also for a path that misses the interface; and the interface time (the perigee time on a
    /// miss).</item>
    /// <item><b>TEI first guess</b> (brief §B "Where to burn"): v∞ from <see cref="IReturnAsymptote"/>; the departure hyperbola's
    /// periapsis on the orbit θ∞ = acos(−1/e) before v∞'s projection on the orbit plane, e = 1 + r·v∞²/μ; the next pass there after
    /// <c>earliest</c>; prograde Δv = √(v∞² + 2μ/r) − v.</item>
    /// <item><b>TEI Newton</b> on (node time, prograde Δv) for (r_p − r_p*, t_EI − t_node − return time), Jacobian by finite
    /// differences, steps clamped, at most <see cref="ReturnPlanningSettings.SolverIterations"/>.</item>
    /// <item><b>Correction</b>: the minimum-norm Newton step on (P, N, R) for r_p − r_p* (gradient by finite differences), at most
    /// <see cref="ReturnPlanningSettings.CorrectionIterations"/>.</item>
    /// </list>
    /// Fixed iteration counts, no wall clock: deterministic. One thread (a scratch prediction).
    /// </summary>
    public sealed class ReturnPlanner : ITransEarthPlanner, IReturnCorrectionPlanner
    {
        const int MaxPatches = 5, AlignmentPasses = 3;
        const double MaxTimeStep = 300.0, MaxDeltaVStep = 30.0, HorizonMargin = 3 * 86400.0;

        readonly ITrajectoryPredictor _predictor;
        readonly IBodyCatalog _bodies;
        readonly IOrbitMath _orbits;
        readonly IReturnAsymptote _asymptote;
        readonly ReturnPlanningSettings _settings;
        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();
        readonly ManoeuvreNode[] _node = new ManoeuvreNode[1];

        public ReturnPlanner(ITrajectoryPredictor predictor, IBodyCatalog bodies, IOrbitMath orbits, IReturnAsymptote asymptote, ReturnPlanningSettings settings)
        {
            _predictor = predictor;
            _bodies = bodies;
            _orbits = orbits;
            _asymptote = asymptote;
            _settings = settings;
        }

        /// <summary>What a trial burn gives: perigee miss (m), entry time (s), γ (rad), perigee altitude (m); false without a parent patch.</summary>
        readonly struct Aim
        {
            public Aim(bool reaches, double miss, double entryTime, double gamma, double perigeeAltitude)
            {
                Reaches = reaches;
                Miss = miss;
                EntryTime = entryTime;
                Gamma = gamma;
                PerigeeAltitude = perigeeAltitude;
            }

            public bool Reaches { get; }
            public double Miss { get; }
            public double EntryTime { get; }
            public double Gamma { get; }
            public double PerigeeAltitude { get; }
        }

        public ReturnProposal Propose(BodyId body, StateVector state, double time, double earliest, double returnTime)
        {
            CelestialBodyDefinition moon = _bodies.Get(body);
            double mu = moon.GravitationalParameter;
            double nodeTime = System.Math.Max(earliest, time), prograde = 0;
            for (int pass = 0; pass < AlignmentPasses; pass++)
            {
                if (!_asymptote.TryGet(body, nodeTime, returnTime, out Vector3d excess))
                {
                    return default;
                }

                nodeTime = PeriapsisPass(state, time, mu, System.Math.Max(earliest, time), excess, out double radius, out double speed);
                prograde = System.Math.Sqrt(excess.SqrMagnitude + 2.0 * mu / radius) - speed;
            }

            Aim aim = Evaluate(body, state, time, nodeTime, prograde, 0, 0);
            int iteration = 0;
            for (; iteration < _settings.SolverIterations && aim.Reaches; iteration++)
            {
                double f1 = aim.Miss, f2 = aim.EntryTime - nodeTime - returnTime;
                if (System.Math.Abs(f1) < _settings.PerigeeTolerance && System.Math.Abs(f2) < _settings.TimeTolerance)
                {
                    break;
                }

                Aim byTime = Evaluate(body, state, time, nodeTime + _settings.TimeStep, prograde, 0, 0);
                Aim byDeltaV = Evaluate(body, state, time, nodeTime, prograde + _settings.DeltaVStep, 0, 0);
                if (!byTime.Reaches || !byDeltaV.Reaches)
                {
                    break;
                }

                double a11 = (byTime.Miss - f1) / _settings.TimeStep, a12 = (byDeltaV.Miss - f1) / _settings.DeltaVStep;
                double a21 = (byTime.EntryTime - (nodeTime + _settings.TimeStep) - returnTime - f2) / _settings.TimeStep;
                double a22 = (byDeltaV.EntryTime - nodeTime - returnTime - f2) / _settings.DeltaVStep;
                double det = a11 * a22 - a12 * a21;
                if (!(System.Math.Abs(det) > 0))
                {
                    break;
                }

                double dt = -(a22 * f1 - a12 * f2) / det, dv = -(-a21 * f1 + a11 * f2) / det;
                nodeTime = System.Math.Max(System.Math.Max(earliest, time), nodeTime + MathD.Clamp(dt, -MaxTimeStep, MaxTimeStep));
                prograde += MathD.Clamp(dv, -MaxDeltaVStep, MaxDeltaVStep);
                aim = Evaluate(body, state, time, nodeTime, prograde, 0, 0);
            }

            bool found = aim.Reaches && System.Math.Abs(aim.Miss) < _settings.PerigeeTolerance
                         && System.Math.Abs(aim.EntryTime - nodeTime - returnTime) < _settings.TimeTolerance;
            return new ReturnProposal(found, nodeTime, body, prograde, 0, 0, aim.EntryTime, aim.Gamma, aim.PerigeeAltitude, iteration);
        }

        public ReturnProposal Correct(BodyId body, StateVector state, double time, double nodeTime)
        {
            var x = new double[3];
            var g = new double[3];
            BodyId frame = FrameAt(body, state, time, nodeTime);
            Aim aim = Evaluate(body, state, time, nodeTime, 0, 0, 0, frame);
            int iteration = 0;
            for (; iteration < _settings.CorrectionIterations && aim.Reaches && System.Math.Abs(aim.Miss) >= _settings.PerigeeTolerance; iteration++)
            {
                double norm = 0;
                for (int j = 0; j < 3; j++)
                {
                    x[j] += _settings.DeltaVStep;
                    Aim shifted = Evaluate(body, state, time, nodeTime, x[0], x[1], x[2], frame);
                    x[j] -= _settings.DeltaVStep;
                    g[j] = shifted.Reaches ? (shifted.Miss - aim.Miss) / _settings.DeltaVStep : 0.0;
                    norm += g[j] * g[j];
                }

                if (!(norm > 0))
                {
                    break;
                }

                double scale = -aim.Miss / norm;
                for (int j = 0; j < 3; j++)
                {
                    x[j] += MathD.Clamp(scale * g[j], -MaxDeltaVStep, MaxDeltaVStep);
                }

                aim = Evaluate(body, state, time, nodeTime, x[0], x[1], x[2], frame);
            }

            bool found = aim.Reaches && System.Math.Abs(aim.Miss) < _settings.PerigeeTolerance;
            return new ReturnProposal(found, nodeTime, frame, x[0], x[1], x[2], aim.EntryTime, aim.Gamma, aim.PerigeeAltitude, iteration);
        }

        /// <summary>
        /// The body whose frame a node at <paramref name="nodeTime"/> is in: the coast's patch then (the plan's anchoring rule — a correction
        /// soon after TEI may be about either body).
        /// </summary>
        BodyId FrameAt(BodyId body, StateVector state, double time, double nodeTime)
        {
            _predictor.Predict(new PredictionRequest(body, state, time, MaxPatches, nodeTime - time + 1.0, body, PredictionPrecision.Fine),
                System.Array.Empty<ManoeuvreNode>(), _prediction);
            return _prediction.TryGetPatchAt(nodeTime, out int index) ? _prediction.Patches[index].Body : body;
        }

        /// <summary>
        /// The next time from <paramref name="from"/> at which the vehicle is θ∞ before v∞'s projection on its orbit plane (the departure
        /// hyperbola's periapsis), with its radius and speed there. Mean motion first, then two Newton steps on the propagated angle.
        /// </summary>
        double PeriapsisPass(StateVector state, double time, double mu, double from, Vector3d excess, out double radius, out double speed)
        {
            Vector3d normal = Vector3d.Cross(state.Position, state.Velocity).Normalized;
            Vector3d inPlane = (excess - normal * Vector3d.Dot(normal, excess)).Normalized;
            StateVector at = _orbits.Propagate(state, mu, from - time);
            double r = at.Position.Magnitude;
            double e = 1.0 + r * excess.SqrMagnitude / mu;
            Vector3d periapsis = QuaternionD.AxisAngle(normal, -System.Math.Acos(-1.0 / e)).Rotate(inPlane);
            double n = at.Velocity.Magnitude / r;
            double t = from + MathD.WrapTwoPi(Angle(at.Position, periapsis, normal)) / n;
            for (int i = 0; i < 3; i++)
            {
                at = _orbits.Propagate(state, mu, t - time);
                t += MathD.WrapPi(Angle(at.Position, periapsis, normal)) / (at.Velocity.Magnitude / at.Position.Magnitude);
            }

            at = _orbits.Propagate(state, mu, t - time);
            radius = at.Position.Magnitude;
            speed = at.Velocity.Magnitude;
            return t;
        }

        /// <summary>The angle from <paramref name="from"/> to <paramref name="to"/> about <paramref name="axis"/>, rad in (−π, π].</summary>
        static double Angle(Vector3d from, Vector3d to, Vector3d axis)
        {
            Vector3d a = from.Normalized, b = to.Normalized;
            return System.Math.Atan2(Vector3d.Dot(axis, Vector3d.Cross(a, b)), Vector3d.Dot(a, b));
        }

        /// <summary>The aim of a burn (P, N, R) at <paramref name="nodeTime"/> on the coast from <paramref name="state"/>.</summary>
        Aim Evaluate(BodyId body, StateVector state, double time, double nodeTime, double prograde, double normal, double radial)
            => Evaluate(body, state, time, nodeTime, prograde, normal, radial, body);

        Aim Evaluate(BodyId body, StateVector state, double time, double nodeTime, double prograde, double normal, double radial, BodyId frame)
        {
            BodyId parent = _bodies.Get(body).Parent;
            BodyId target = parent == BodyId.None ? body : parent;
            _node[0] = new ManoeuvreNode(1, nodeTime, frame, prograde, normal, radial);
            double horizon = nodeTime - time + _settings.ReturnTime + HorizonMargin;
            _predictor.Predict(new PredictionRequest(body, state, time, MaxPatches, horizon, target, PredictionPrecision.Fine), _node, _prediction);
            IReadOnlyList<TrajectoryPatch> patches = _prediction.Patches;
            for (int i = 0; i < patches.Count; i++)
            {
                TrajectoryPatch patch = patches[i];
                if (patch.AfterNode < 0 || !IsEntryBody(patch.Body, body))
                {
                    continue;
                }

                return AimOn(patch);
            }

            return default;
        }

        /// <summary>The patch's body is one the return enters: an entry corridor, and not the body left (a correction on the way home may be about either).</summary>
        bool IsEntryBody(BodyId patchBody, BodyId from) => _bodies.Get(patchBody).Atmosphere.Entry.Exists && (patchBody != from || IsParentless(from));

        bool IsParentless(BodyId body) => _bodies.Get(body).Parent == BodyId.None || !_bodies.Get(_bodies.Get(body).Parent).Atmosphere.Entry.Exists;

        Aim AimOn(in TrajectoryPatch patch)
        {
            CelestialBodyDefinition earth = _bodies.Get(patch.Body);
            double mu = earth.GravitationalParameter, rEi = earth.Radius + earth.Atmosphere.Entry.InterfaceAltitude;
            StateVector start = patch.StartState;
            double energy = _orbits.SpecificEnergy(start, mu);
            double periapsis = _orbits.PeriapsisRadius(patch.Elements);
            double vEi = System.Math.Sqrt(System.Math.Max(0.0, 2.0 * (energy + mu / rEi)));
            double h = rEi * vEi * System.Math.Cos(_settings.TargetFlightPathAngle);
            double eTarget = System.Math.Sqrt(System.Math.Max(0.0, 1.0 + 2.0 * energy * h * h / (mu * mu)));
            double wanted = h * h / (mu * (1.0 + eTarget));
            double gamma = double.NaN, entry;
            if (_orbits.TryGetTimeToRadius(start, mu, rEi, RadialDirection.Inward, out double dt))
            {
                StateVector there = _orbits.Propagate(start, mu, dt);
                gamma = System.Math.Asin(MathD.Clamp(Vector3d.Dot(there.Position.Normalized, there.Velocity.Normalized), -1, 1));
                entry = patch.StartTime + dt;
            }
            else
            {
                entry = patch.StartTime + _orbits.TimeToPeriapsis(start, mu);
            }

            return new Aim(true, periapsis - wanted, entry, gamma, periapsis - earth.Radius);
        }
    }
}

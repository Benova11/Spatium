using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="IArrivalReadout"/>, <see cref="IFreeReturnPlanner"/> and <see cref="IArrivalCorrectionPlanner"/> (S5 T8: the one
    /// home of the solvers the reference mission and the game's <c>mission_moon</c> both used, review T8 note), through the trajectory
    /// predictor and the encounter analysis (model-agnostic: they read the predicted patches).
    /// <list type="bullet">
    /// <item><b>Free return</b> (brief §C): the node time first guessed by geometry (TLI ≈ 170.7° behind the target's place at the arrival); for
    /// the prograde first-guess Δv the time that gives the wanted periselene on the circumlunar (retrograde) side is bracketed by a scan
    /// (±20 min, 20 s) and bisected (periselene moves ~230 km per second of node time); a secant on the Δv then brings the return perigee to
    /// its aim (−10,300 km per m/s).</item>
    /// <item><b>Correction</b>: Newton on (prograde, normal, radial) with finite differences for the periselene, the return perigee (until a
    /// return exists, the periselene's time) and the site's crossrange at the landing — the plane chosen where it costs metres per second.</item>
    /// </list>
    /// Fixed iteration counts, no wall clock: deterministic. One thread (a scratch prediction and read-out).
    /// </summary>
    public sealed class OutboundPlanner : IArrivalReadout, IFreeReturnPlanner, IArrivalCorrectionPlanner
    {
        const double Day = 86400.0, Horizon = 30 * Day, ArrivalWithin = 5 * Day;
        const int MaxPatches = 5;

        /// <summary>
        /// Brief §C (planar free return): the target leads the vehicle by 132.83° at TLI and moves n_M × 69 h ≈ 37.9° until periselene, so TLI
        /// sits ≈ 170.7° behind the target's place at the arrival — the geometric first guess the scan refines.
        /// </summary>
        const double TliTrail = 170.7 * MathD.DegreesToRadians, TliToPeriselene = 69.0 * 3600.0;

        /// <summary>The scan around the geometric guess (±20 min of node time, 20 s apart) before the bisection takes over.</summary>
        const double ScanHalfWidth = 1200.0, ScanStep = 20.0;

        readonly ITrajectoryPredictor _predictor;
        readonly IEncounterAnalysis _encounters;
        readonly IEphemeris _ephemeris;
        readonly IBodyCatalog _bodies;
        readonly ISitePassPlanner _sites;
        readonly OutboundPlanningSettings _settings;
        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();
        readonly EncounterReadout _readout = new EncounterReadout();
        readonly ManoeuvreNode[] _node = new ManoeuvreNode[1];

        public OutboundPlanner(ITrajectoryPredictor predictor, IEncounterAnalysis encounters, IEphemeris ephemeris, IBodyCatalog bodies, ISitePassPlanner sites,
            OutboundPlanningSettings settings)
        {
            _predictor = predictor;
            _encounters = encounters;
            _ephemeris = ephemeris;
            _bodies = bodies;
            _sites = sites;
            _settings = settings;
        }

        public EncounterArrival Encounter(BodyId body, StateVector state, double time, IReadOnlyList<ManoeuvreNode> nodes, BodyId target, PredictionPrecision precision)
        {
            _predictor.Predict(new PredictionRequest(body, state, time, MaxPatches, Horizon, target, precision), nodes, _prediction);
            _encounters.Analyse(_prediction, PlanTarget.ForBody(target), _readout);
            Vector3d normal = Vector3d.Zero;
            for (int i = 0; i < _prediction.Patches.Count; i++)
            {
                TrajectoryPatch patch = _prediction.Patches[i];
                if (patch.Body == target)
                {
                    normal = Vector3d.Cross(patch.StartState.Position, patch.StartState.Velocity).Normalized;
                    break;
                }
            }

            return new EncounterArrival(_readout, normal);
        }

        public bool Solve(BodyId target, StateVector state, double time, double earliest, out double nodeTime, out double deltaV, out EncounterArrival arrival)
        {
            double guess = TliGuess(target, state, time, earliest);
            deltaV = _settings.FreeReturnGuess;
            if (!TimeForPeriselene(target, state, time, earliest, deltaV, guess - ScanHalfWidth, guess + ScanHalfWidth, ScanStep, out nodeTime, out arrival))
            {
                return false;
            }

            double aim = _settings.ReturnPerigee;
            double dv0 = deltaV, f0 = arrival.ReturnPerigee - aim, t0 = nodeTime;
            double dv1 = deltaV + (double.IsNaN(f0) || f0 > 0 ? 1.0 : -1.0);
            for (int iteration = 0; iteration < 16; iteration++)
            {
                if (!TimeForPeriselene(target, state, time, earliest, dv1, t0 - 20.0, t0 + 20.0, 2.0, out double t1, out EncounterArrival a1))
                {
                    return false;
                }

                double f1 = a1.ReturnPerigee - aim;
                deltaV = dv1;
                nodeTime = t1;
                arrival = a1;
                if (System.Math.Abs(f1) < 2000.0)
                {
                    return true;
                }

                double next = double.IsNaN(f0) || double.IsNaN(f1) || f1 == f0 ? dv1 + (double.IsNaN(f1) || f1 > 0 ? 1.0 : -1.0) : dv1 - f1 * (dv1 - dv0) / (f1 - f0);
                dv0 = dv1;
                f0 = f1;
                t0 = t1;
                dv1 = dv0 + Clamp(next - dv0, 5.0);
            }

            return System.Math.Abs(arrival.Periselene - _settings.Periselene) < 1000.0;
        }

        public bool ClosestPass(BodyId target, StateVector state, double time, double earliest, out double arrivalTime)
        {
            BodyId parent = _bodies.Get(target).Parent;
            double guess = TliGuess(target, state, time, earliest), least = double.PositiveInfinity;
            arrivalTime = double.NaN;
            for (double t = System.Math.Max(earliest, guess - ScanHalfWidth); t <= guess + ScanHalfWidth; t += ScanStep)
            {
                EncounterArrival a = Encounter(parent, state, time, Prograde(parent, t, _settings.FreeReturnGuess), target, PredictionPrecision.Dragging);
                if (a.Encounters && a.SoiEntry - t < ArrivalWithin && a.Periselene < least)
                {
                    least = a.Periselene;
                    arrivalTime = a.Time;
                }
            }

            return !double.IsNaN(arrivalTime);
        }

        public Vector3d Correct(StateVector state, double time, double at, double arrivalTime, in SurfaceSite site, double landing, out EncounterArrival arrival)
        {
            BodyId target = site.Body, parent = _bodies.Get(target).Parent;
            var x = new double[3];
            arrival = default;
            for (int iteration = 0; iteration < 20; iteration++)
            {
                arrival = Encounter(parent, state, time, Correction(parent, at, x), target, PredictionPrecision.Fine);
                // The return perigee once a return exists (the free return kept); until then the periselene's time.
                bool byReturn = !double.IsNaN(arrival.ReturnPerigee);
                double[] f = Targets(arrival, arrivalTime, site, landing, byReturn);
                if (byReturn && System.Math.Abs(f[0]) < 0.2 && System.Math.Abs(f[1]) < 0.05 && System.Math.Abs(f[2]) < 0.1)
                {
                    break;
                }

                var jacobian = new double[3, 3];
                for (int j = 0; j < 3; j++)
                {
                    double[] shifted = { x[0], x[1], x[2] };
                    shifted[j] += 0.01;
                    double[] g = Targets(Encounter(parent, state, time, Correction(parent, at, shifted), target, PredictionPrecision.Fine), arrivalTime, site, landing, byReturn);
                    for (int i = 0; i < 3; i++)
                    {
                        jacobian[i, j] = (g[i] - f[i]) / 0.01;
                    }
                }

                double[] step = Solve3(jacobian, f);
                for (int j = 0; j < 3; j++)
                {
                    x[j] -= double.IsNaN(step[j]) ? 0.0 : Clamp(step[j], 10.0);
                }
            }

            return new Vector3d(x[0], x[1], x[2]);
        }

        /// <summary>The first TLI time at or after <paramref name="earliest"/> where the vehicle trails the target's place at the arrival by <see cref="TliTrail"/>.</summary>
        double TliGuess(BodyId target, StateVector state, double time, double earliest)
        {
            BodyId parent = _bodies.Get(target).Parent;
            double mu = _bodies.Get(parent).GravitationalParameter, r = state.Position.Magnitude, n = System.Math.Sqrt(mu / (r * r * r));
            Vector3d normal = Vector3d.Cross(state.Position, state.Velocity).Normalized;
            Vector3d x = state.Position.Normalized, y = Vector3d.Cross(normal, x);
            double guess = earliest;
            for (int i = 0; i < 3; i++)
            {
                Vector3d moon = _ephemeris.StateRelativeTo(target, parent, guess + TliToPeriselene).Position;
                double angle = System.Math.Atan2(Vector3d.Dot(moon, y), Vector3d.Dot(moon, x)) - TliTrail;
                double wait = MathD.WrapTwoPi(angle - n * (earliest - time)) / n;
                guess = earliest + wait;
            }

            return guess;
        }

        /// <summary>
        /// At a fixed prograde <paramref name="deltaV"/>, the node time in [<paramref name="from"/>, <paramref name="to"/>] whose circumlunar
        /// encounter has its periselene at the aim: the first scan interval that enters the retrograde side above it, bisected to a microsecond.
        /// </summary>
        bool TimeForPeriselene(BodyId target, StateVector state, double time, double earliest, double deltaV, double from, double to, double step, out double nodeTime,
            out EncounterArrival arrival)
        {
            BodyId parent = _bodies.Get(target).Parent;
            double periselene = _settings.Periselene;
            bool Above(double t, out EncounterArrival a)
            {
                a = Encounter(parent, state, time, Prograde(parent, t, deltaV), target, PredictionPrecision.Fine);
                return a.Encounters && a.Retrograde && a.SoiEntry - t < ArrivalWithin && a.Periselene >= periselene;
            }

            from = System.Math.Max(from, earliest);
            bool previous = Above(from, out arrival);
            for (double t = from + step; t <= to; t += step)
            {
                bool now = Above(t, out EncounterArrival here);
                if (now && !previous)
                {
                    double lo = t - step, hi = t;
                    arrival = here;
                    while (hi - lo > 1e-6)
                    {
                        double m = 0.5 * (lo + hi);
                        if (Above(m, out EncounterArrival mid))
                        {
                            hi = m;
                            arrival = mid;
                        }
                        else
                        {
                            lo = m;
                        }
                    }

                    nodeTime = hi;
                    return true;
                }

                previous = now;
            }

            nodeTime = double.NaN;
            return false;
        }

        IReadOnlyList<ManoeuvreNode> Prograde(BodyId frame, double nodeTime, double deltaV)
        {
            _node[0] = new ManoeuvreNode(1, nodeTime, frame, deltaV, 0, 0);
            return _node;
        }

        IReadOnlyList<ManoeuvreNode> Correction(BodyId frame, double at, double[] pnr)
        {
            _node[0] = new ManoeuvreNode(1, at, frame, pnr[0], pnr[1], pnr[2]);
            return _node;
        }

        /// <summary>
        /// The correction's residuals: periselene (km); the return perigee (per 100 km: the free return kept) or, with no return yet, the
        /// periselene's time (min); the site's crossrange at the landing (km).
        /// </summary>
        double[] Targets(in EncounterArrival arrival, double arrivalTime, in SurfaceSite site, double landing, bool byReturn) => new[]
        {
            (arrival.Periselene - _settings.Periselene) / 1000.0,
            byReturn ? (arrival.ReturnPerigee - _settings.ReturnPerigee) / 100e3 : (arrival.Time - arrivalTime) / 60.0,
            _sites.Crossrange(site, arrival.PlaneNormal, landing) / 1000.0,
        };

        static double Clamp(double value, double limit) => System.Math.Max(-limit, System.Math.Min(limit, value));

        /// <summary>Solves the 3×3 system <paramref name="m"/>·x = <paramref name="b"/> by Cramer's rule.</summary>
        static double[] Solve3(double[,] m, double[] b)
        {
            double Det(double[,] a) =>
                a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0]) + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
            double d = Det(m);
            var x = new double[3];
            for (int j = 0; j < 3; j++)
            {
                var c = (double[,])m.Clone();
                for (int i = 0; i < 3; i++)
                {
                    c[i, j] = b[i];
                }

                x[j] = Det(c) / d;
            }

            return x;
        }
    }
}

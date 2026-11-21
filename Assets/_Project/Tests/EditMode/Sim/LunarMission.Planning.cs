using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Tests.EditMode.Core;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The mission's planning, as a player with the map would do it — through Core's own predictor and encounter analysis, with
    /// solvers standing in for the node dragging (as the captures' <c>ParkingOrbitStart.SolveFreeReturn</c>): the launch opportunity,
    /// the free-return TLI, the mid-course correction that also aims the lunar orbit's plane over the site, LOI, the passes over the
    /// site in lunar orbit, and the deorbit.
    /// </summary>
    public sealed partial class LunarMission
    {
        /// <summary>Brief §C: the free return's TLI (planar catalog), the periselene it aims at, its return perigee (m above the datum).</summary>
        const double FreeReturnGuess = 3158.7, Periselene = 110e3, ReturnPerigee = 50e3;

        /// <summary>
        /// Brief §C (planar free return): the Moon leads the vehicle by 132.83° at TLI and moves n_M × 69 h ≈ 37.9° until periselene, so
        /// TLI sits ≈ 170.7° behind the Moon's place at the arrival — the geometric first guess the scan refines.
        /// </summary>
        const double TliTrail = 170.7 * Degree, TliToPeriselene = 69.0 * 3600.0;

        /// <summary>The scan around the geometric guess (±20 min of node time, 20 s apart) before Newton takes over.</summary>
        const double ScanHalfWidth = 1200.0, ScanStep = 20.0;

        /// <summary>The deorbit is this far (orbit angle) before the site: half a revolution to periapsis, periapsis 16° before the site (as the landing LongRun).</summary>
        const double DeorbitLead = 196.0 * Degree;

        /// <summary>The descent orbit's periapsis above the datum (brief §D: 100 × 15 km), m.</summary>
        const double DescentPeriapsis = 15e3;

        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();
        readonly EncounterReadout _readout = new EncounterReadout();

        /// <summary>One planned encounter's numbers (copied out of the shared read-out).</summary>
        public readonly struct Arrival
        {
            public Arrival(EncounterReadout readout, Vector3d planeNormal)
            {
                Kind = readout.Kind;
                Periselene = readout.PeriapsisAltitude;
                Time = readout.PeriapsisTime;
                Speed = readout.PeriapsisSpeed;
                SoiEntry = readout.SoiEntryTime;
                Retrograde = readout.IsRetrograde;
                ReturnPerigee = readout.HasReturn ? readout.ReturnPeriapsisAltitude : double.NaN;
                FreeReturn = readout.IsFreeReturn;
                VInfinity = readout.VInfinity;
                Inclination = readout.Inclination;
                PlaneNormal = planeNormal;
            }

            public EncounterKind Kind { get; }
            public double Periselene { get; }
            public double Time { get; }
            public double Speed { get; }
            public double SoiEntry { get; }
            public bool Retrograde { get; }
            public double ReturnPerigee { get; }
            public bool FreeReturn { get; }
            public double VInfinity { get; }
            public double Inclination { get; }

            /// <summary>The selenocentric orbit's unit normal (Moon-centred inertial); zero without a lunar patch.</summary>
            public Vector3d PlaneNormal { get; }

            public bool Encounters => (Kind == EncounterKind.SphereOfInfluence || Kind == EncounterKind.Impact) && !double.IsNaN(Periselene);
        }

        /// <summary>A pass over the site in lunar orbit: when the vehicle is closest to it, and how far off its ground track the site lies.</summary>
        public readonly struct Pass
        {
            public Pass(double time, double crossrange, double sun)
            {
                Time = time;
                Crossrange = crossrange;
                Sun = sun;
            }

            public double Time { get; }

            /// <summary>The site's distance from the orbit plane along the surface (signed, + on the orbit normal's side), m.</summary>
            public double Crossrange { get; }

            /// <summary>The Sun's elevation over the site then, rad.</summary>
            public double Sun { get; }
        }

        /// <summary>The Moon encounter of the coast from <paramref name="state"/> (in <paramref name="body"/>'s frame at <paramref name="time"/>) through <paramref name="nodes"/>.</summary>
        Arrival Encounter(BodyId body, StateVector state, double time, IReadOnlyList<ManoeuvreNode> nodes, PredictionPrecision precision)
        {
            Sim.Predictor.Predict(new PredictionRequest(body, state, time, 5, 30 * TestBodies.Day, Moon, precision), nodes, _prediction);
            Sim.Encounters.Analyse(_prediction, PlanTarget.ForBody(Moon), _readout);
            Vector3d normal = Vector3d.Zero;
            for (int i = 0; i < _prediction.Patches.Count; i++)
            {
                TrajectoryPatch patch = _prediction.Patches[i];
                if (patch.Body == Moon)
                {
                    normal = Vector3d.Cross(patch.StartState.Position, patch.StartState.Velocity).Normalized;
                    break;
                }
            }

            return new Arrival(_readout, normal);
        }

        Arrival Encounter(BodyId body, StateVector state, double time, ManoeuvreNode node, PredictionPrecision precision) =>
            Encounter(body, state, time, new[] { node }, precision);

        /// <summary>
        /// The free-return TLI from a circular parking orbit (<paramref name="state"/> at <paramref name="time"/>, Earth frame), no earlier
        /// than <paramref name="earliest"/>. The node time is first guessed by geometry (<see cref="TliTrail"/>); for a prograde Δv the
        /// time that gives the wanted periselene on the circumlunar (retrograde) side is bracketed by a scan and bisected (periselene
        /// moves ~230 km per second of node time, brief §C); a secant on the Δv then brings the return perigee to <see cref="ReturnPerigee"/>
        /// (−10,300 km per m/s). False when no circumlunar encounter is found.
        /// </summary>
        bool SolveFreeReturn(StateVector state, double time, double earliest, out double nodeTime, out double deltaV, out Arrival arrival)
        {
            double guess = TliGuess(state, time, earliest);
            deltaV = FreeReturnGuess;
            nodeTime = guess;
            if (!TimeForPeriselene(state, time, earliest, deltaV, guess - ScanHalfWidth, guess + ScanHalfWidth, ScanStep, out nodeTime, out arrival))
            {
                return false;
            }

            double dv0 = deltaV, f0 = arrival.ReturnPerigee - ReturnPerigee, t0 = nodeTime;
            double dv1 = deltaV + (double.IsNaN(f0) || f0 > 0 ? 1.0 : -1.0);
            for (int iteration = 0; iteration < 16; iteration++)
            {
                if (!TimeForPeriselene(state, time, earliest, dv1, t0 - 20.0, t0 + 20.0, 2.0, out double t1, out Arrival a1))
                {
                    return false;
                }

                double f1 = a1.ReturnPerigee - ReturnPerigee;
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

            return System.Math.Abs(arrival.Periselene - Periselene) < 1000.0;
        }

        /// <summary>The first TLI time at or after <paramref name="earliest"/> where the vehicle trails the Moon's place at the arrival by <see cref="TliTrail"/>.</summary>
        double TliGuess(StateVector state, double time, double earliest)
        {
            double mu = TestBodies.EarthMu, r = state.Position.Magnitude, n = System.Math.Sqrt(mu / (r * r * r));
            Vector3d normal = Vector3d.Cross(state.Position, state.Velocity).Normalized;
            Vector3d x = state.Position.Normalized, y = Vector3d.Cross(normal, x);
            double guess = earliest;
            for (int i = 0; i < 3; i++)
            {
                Vector3d moon = Sim.Ephemeris.StateRelativeTo(Moon, Earth, guess + TliToPeriselene).Position;
                double angle = System.Math.Atan2(Vector3d.Dot(moon, y), Vector3d.Dot(moon, x)) - TliTrail;
                double wait = MathD.WrapTwoPi(angle - n * (earliest - time)) / n;
                guess = earliest + wait;
            }

            return guess;
        }

        /// <summary>
        /// When a TLI of the brief's Δv near the geometric guess meets the Moon closest (the least periselene of a scan, either side):
        /// the arrival a launch window must hold the Moon in the plane for. False without an encounter.
        /// </summary>
        bool ClosestPass(StateVector state, double time, double earliest, out double arrivalTime)
        {
            double guess = TliGuess(state, time, earliest), least = double.PositiveInfinity;
            arrivalTime = double.NaN;
            for (double t = System.Math.Max(earliest, guess - ScanHalfWidth); t <= guess + ScanHalfWidth; t += ScanStep)
            {
                Arrival a = Encounter(Earth, state, time, Tli(t, FreeReturnGuess), PredictionPrecision.Dragging);
                if (a.Encounters && a.SoiEntry - t < 5 * TestBodies.Day && a.Periselene < least)
                {
                    least = a.Periselene;
                    arrivalTime = a.Time;
                }
            }

            return !double.IsNaN(arrivalTime);
        }

        /// <summary>
        /// At a fixed prograde <paramref name="deltaV"/>, the node time in [<paramref name="from"/>, <paramref name="to"/>] whose circumlunar
        /// encounter has its periselene at <see cref="Periselene"/>: the first scan interval that enters the retrograde side above the
        /// periselene, bisected to a microsecond.
        /// </summary>
        bool TimeForPeriselene(StateVector state, double time, double earliest, double deltaV, double from, double to, double step, out double nodeTime,
            out Arrival arrival)
        {
            bool Above(double t, out Arrival a)
            {
                a = Encounter(Earth, state, time, Tli(t, deltaV), PredictionPrecision.Fine);
                return a.Encounters && a.Retrograde && a.SoiEntry - t < 5 * TestBodies.Day && a.Periselene >= Periselene;
            }

            from = System.Math.Max(from, earliest);
            bool previous = Above(from, out arrival);
            for (double t = from + step; t <= to; t += step)
            {
                bool now = Above(t, out Arrival here);
                if (now && !previous)
                {
                    double lo = t - step, hi = t;
                    arrival = here;
                    while (hi - lo > 1e-6)
                    {
                        double m = 0.5 * (lo + hi);
                        if (Above(m, out Arrival mid))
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

        static ManoeuvreNode Tli(double time, double deltaV) => new ManoeuvreNode(1, time, Earth, deltaV, 0, 0);

        /// <summary>
        /// The mid-course correction at <paramref name="at"/> (prograde, normal, radial; Newton with finite differences): the periselene
        /// back to <see cref="Periselene"/>, the free return kept (return perigee <see cref="ReturnPerigee"/>), and the lunar orbit's plane laid through the site
        /// as it stands at <paramref name="landing"/> (its crossrange to 0) — the plane is chosen here, where it costs metres per second,
        /// not after LOI. Returns the components.
        /// </summary>
        Vector3d SolveCorrection(StateVector state, double time, double at, double arrivalTime, double landing, out Arrival arrival)
        {
            var x = new double[3];
            arrival = default;
            for (int iteration = 0; iteration < 20; iteration++)
            {
                arrival = Encounter(Earth, state, time, Correction(at, x), PredictionPrecision.Fine);
                // The return perigee once a return exists (the free return kept); until then the periselene's time.
                bool byReturn = !double.IsNaN(arrival.ReturnPerigee);
                double[] f = Targets(arrival, arrivalTime, landing, byReturn);
                if (byReturn && System.Math.Abs(f[0]) < 0.2 && System.Math.Abs(f[1]) < 0.05 && System.Math.Abs(f[2]) < 0.1)
                {
                    break;
                }

                var jacobian = new double[3, 3];
                for (int j = 0; j < 3; j++)
                {
                    double[] shifted = { x[0], x[1], x[2] };
                    shifted[j] += 0.01;
                    double[] g = Targets(Encounter(Earth, state, time, Correction(at, shifted), PredictionPrecision.Fine), arrivalTime, landing, byReturn);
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

        static ManoeuvreNode Correction(double at, double[] pnr) => new ManoeuvreNode(1, at, Earth, pnr[0], pnr[1], pnr[2]);

        /// <summary>
        /// The correction's residuals: periselene (km); the return perigee (per 100 km: the free return kept) or, with no return yet,
        /// the periselene's time (min); the site's crossrange at the landing (km).
        /// </summary>
        double[] Targets(in Arrival arrival, double arrivalTime, double landing, bool byReturn) => new[]
        {
            (arrival.Periselene - Periselene) / 1000.0, byReturn ? (arrival.ReturnPerigee - ReturnPerigee) / 100e3 : (arrival.Time - arrivalTime) / 60.0,
            Crossrange(arrival.PlaneNormal, landing) / 1000.0,
        };

        /// <summary>The site's distance from a lunar orbit plane (unit normal, Moon-centred inertial) at <paramref name="time"/>, along the surface, m.</summary>
        double Crossrange(Vector3d normal, double time) =>
            TestBodies.MoonRadius * System.Math.Asin(MathD.Clamp(Vector3d.Dot(normal, SiteDirection(time)), -1.0, 1.0));

        /// <summary>The site's direction from the Moon's centre (inertial) at <paramref name="time"/>.</summary>
        Vector3d SiteDirection(double time) => Sim.Frames.SurfacePosition(Moon, new GeodeticCoordinate(SiteLatitude, SiteLongitude, 0), time).Normalized;

        /// <summary>The passes over the site of the lunar orbit through <paramref name="state"/> in the next <paramref name="span"/> seconds.</summary>
        List<Pass> Passes(StateVector state, double time, double span)
        {
            var passes = new List<Pass>();
            double mu = TestBodies.MoonMu;
            double Angle(double t) => Vector3d.Angle(Sim.OrbitMath.Propagate(state, mu, t - time).Position, SiteDirection(t));
            const double step = 15.0;
            double a0 = Angle(time), a1 = Angle(time + step);
            for (double t = time + 2 * step; t <= time + span; t += step)
            {
                double a2 = Angle(t);
                if (a1 <= a0 && a1 < a2)
                {
                    double lo = t - 2 * step, hi = t;
                    for (int i = 0; i < 60; i++)
                    {
                        double m1 = lo + (hi - lo) / 3, m2 = hi - (hi - lo) / 3;
                        if (Angle(m1) < Angle(m2)) hi = m2; else lo = m1;
                    }

                    double at = 0.5 * (lo + hi);
                    StateVector there = Sim.OrbitMath.Propagate(state, mu, at - time);
                    Vector3d normal = Vector3d.Cross(there.Position, there.Velocity).Normalized;
                    passes.Add(new Pass(at, Crossrange(normal, at), Sim.SiteReadouts.SunElevation(Moon, SiteLatitude, SiteLongitude, at)));
                }

                a0 = a1;
                a1 = a2;
            }

            return passes;
        }

        /// <summary>
        /// The deorbit for <paramref name="pass"/>: <see cref="DeorbitLead"/> of orbit angle before it, a prograde Δv (negative) that puts
        /// the periapsis <see cref="DescentPeriapsis"/> above the datum (secant on the post-burn conic).
        /// </summary>
        double SolveDeorbit(StateVector state, double time, in Pass pass, out double deorbitTime)
        {
            double mu = TestBodies.MoonMu, r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double period = MathD.TwoPi * System.Math.Sqrt(a * a * a / mu);
            deorbitTime = pass.Time - DeorbitLead / MathD.TwoPi * period;
            StateVector there = Sim.OrbitMath.Propagate(state, mu, deorbitTime - time);
            double target = TestBodies.MoonRadius + DescentPeriapsis;
            double Miss(double dv) => PeriapsisRadius(new StateVector(there.Position, there.Velocity + there.Velocity.Normalized * dv), mu) - target;
            double x0 = 0.0, x1 = -20.0, f0 = Miss(x0), f1 = Miss(x1);
            for (int i = 0; i < 30 && System.Math.Abs(f1) > 0.01; i++)
            {
                double x2 = x1 - f1 * (x1 - x0) / (f1 - f0);
                x0 = x1;
                f0 = f1;
                x1 = x2;
                f1 = Miss(x1);
            }

            return x1;
        }

        /// <summary>The periapsis radius of the conic through <paramref name="state"/>, m.</summary>
        static double PeriapsisRadius(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double e = System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a)));
            return a * (1 - e);
        }

        /// <summary>The apoapsis radius of the (bound) conic through <paramref name="state"/>, m.</summary>
        static double ApoapsisRadius(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double e = System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a)));
            return a * (1 + e);
        }

        /// <summary>The inclination of the conic through <paramref name="state"/> to the equator of the body whose pole is <paramref name="pole"/>, rad.</summary>
        static double Inclination(StateVector state, Vector3d pole) => Vector3d.Angle(Vector3d.Cross(state.Position, state.Velocity), pole);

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

using Spatium.Core.Math;

namespace Spatium.Core.Orbits
{
    /// <summary>
    /// The reference <see cref="IOrbitMath"/>: classical elements with robust handling of circular and
    /// equatorial orbits, and universal-variable propagation (Stumpff functions, bracketed Newton).
    /// </summary>
    public sealed class KeplerOrbitMath : IOrbitMath
    {
        /// <summary>Below this eccentricity an orbit is treated as circular (ω = 0, anomalies from the node).</summary>
        const double CircularEccentricity = 1e-14;

        /// <summary>Below this |node vector|/|h| an orbit is treated as equatorial (Ω = 0, node line = +X).</summary>
        const double EquatorialNodeRatio = 1e-15;

        const int MaxIterations = 200;

        /// <summary>
        /// Within this of e = 1 a conic is near-parabolic: states are built from periapsis by universal-variable propagation
        /// (the anomaly route divides by |1 − e|).
        /// </summary>
        const double NearParabolic = 1e-6;

        /// <summary>
        /// The closest to a parabola elements get: |e² − 1| is kept at least 2× this, on the hyperbolic side for an exact
        /// parabola, so a stays finite (|a| ≤ p / 2e-10). The energy this changes is ~1e-10 of μ/p.
        /// </summary>
        const double ParabolicFloor = 1e-10;

        public OrbitalElements ElementsFromState(StateVector state, double mu, double time)
        {
            Describe(state, mu, out double a, out double e, out double i, out double raan, out double argP, out double nu);
            double meanAnomaly = System.Math.Abs(e - 1.0) < NearParabolic
                ? TimeSincePeriapsis(state, mu, a, e) * System.Math.Sqrt(mu / System.Math.Abs(a * a * a))
                : MeanAnomalyFromTrue(nu, e);
            return new OrbitalElements(a, e, i, raan, argP, meanAnomaly, time);
        }

        public StateVector StateFromElements(OrbitalElements elements, double mu, double time)
        {
            double a = elements.SemiMajorAxis;
            double e = elements.Eccentricity;
            if (double.IsInfinity(a) || double.IsNaN(a) || a == 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(elements), "Elements need a finite, non-zero semi-major axis (an exact parabola cannot be expressed; see OrbitalElements).");
            }

            if (System.Math.Abs(e - 1.0) < NearParabolic)
            {
                return NearParabolicState(elements, mu, elements.MeanAnomalyAtEpoch / MeanMotion(elements, mu) + (time - elements.Epoch));
            }

            double meanAnomaly = MeanAnomalyAt(elements, mu, time);

            double anomaly = EccentricAnomalyFromMean(meanAnomaly, e);

            double x, y, vx, vy;
            if (e < 1.0)
            {
                double cosE = System.Math.Cos(anomaly);
                double sinE = System.Math.Sin(anomaly);
                double b = System.Math.Sqrt(1.0 - e * e);
                double r = a * (1.0 - e * cosE);
                double k = System.Math.Sqrt(mu * a) / r;
                x = a * (cosE - e);
                y = a * b * sinE;
                vx = -k * sinE;
                vy = k * b * cosE;
            }
            else
            {
                double absA = -a;
                double coshF = System.Math.Cosh(anomaly);
                double sinhF = System.Math.Sinh(anomaly);
                double b = System.Math.Sqrt(e * e - 1.0);
                double r = absA * (e * coshF - 1.0);
                double k = System.Math.Sqrt(mu * absA) / r;
                x = absA * (e - coshF);
                y = absA * b * sinhF;
                vx = -k * sinhF;
                vy = k * b * coshF;
            }

            PerifocalAxes(elements, out Vector3d p, out Vector3d q);
            return new StateVector(p * x + q * y, p * vx + q * vy);
        }

        public StateVector Propagate(StateVector state, double mu, double dt)
        {
            if (dt == 0.0)
            {
                return state;
            }

            Vector3d r0Vec = state.Position;
            Vector3d v0Vec = state.Velocity;
            double r0 = r0Vec.Magnitude;
            double sqrtMu = System.Math.Sqrt(mu);
            double rDotV = Vector3d.Dot(r0Vec, v0Vec);
            double sigma0 = rDotV / sqrtMu; // r0·vr0/√μ
            double alpha = 2.0 / r0 - v0Vec.SqrMagnitude / mu; // 1/a

            double lo, hi, chi;
            if (alpha * r0 > 1e-12)
            {
                // Ellipse: fold whole revolutions away so the solve sees at most half a period.
                double period = MathD.TwoPi / System.Math.Sqrt(mu * alpha * alpha * alpha);
                dt = System.Math.IEEERemainder(dt, period);
                if (dt == 0.0)
                {
                    return state;
                }

                // χ = √a·ΔE and |ΔE| ≤ π + 2e < 2π within half a period.
                double chiMax = MathD.TwoPi / System.Math.Sqrt(alpha);
                lo = dt > 0 ? 0.0 : -chiMax;
                hi = dt > 0 ? chiMax : 0.0;
                chi = sqrtMu * alpha * dt;
            }
            else
            {
                // Parabola or hyperbola: grow the bracket until the (monotone) residual changes sign.
                double guess = sqrtMu * System.Math.Abs(dt) / r0;
                if (!(guess > 0))
                {
                    return state;
                }

                double bound = guess;
                for (int n = 0; n < 2000; n++)
                {
                    double f = KeplerResidual(dt > 0 ? bound : -bound, r0, sigma0, alpha, sqrtMu * dt);
                    bool bracketed = dt > 0 ? (f >= 0 || double.IsNaN(f)) : (f <= 0 || double.IsNaN(f));
                    if (bracketed)
                    {
                        break;
                    }

                    bound *= 2.0;
                }

                lo = dt > 0 ? 0.0 : -bound;
                hi = dt > 0 ? bound : 0.0;
                chi = dt > 0 ? guess : -guess;
            }

            chi = SolveUniversalAnomaly(chi, lo, hi, r0, sigma0, alpha, sqrtMu * dt);

            double chi2 = chi * chi;
            double z = alpha * chi2;
            double c = StumpffFunctions.C(z);
            double s = StumpffFunctions.S(z);

            double f0 = 1.0 - chi2 / r0 * c;
            double g = dt - chi2 * chi * s / sqrtMu;
            Vector3d rVec = r0Vec * f0 + v0Vec * g;
            double r = rVec.Magnitude;
            double fDot = sqrtMu / (r * r0) * chi * (z * s - 1.0);
            double gDot = 1.0 - chi2 / r * c;
            return new StateVector(rVec, r0Vec * fDot + v0Vec * gDot);
        }

        /// <summary>The state <paramref name="sincePeriapsis"/> s after periapsis, by propagating the periapsis state (any conic).</summary>
        StateVector NearParabolicState(OrbitalElements elements, double mu, double sincePeriapsis)
        {
            double e = elements.Eccentricity;
            double p = elements.SemiMajorAxis * (1.0 - e) * (1.0 + e);
            double rp = p / (1.0 + e);
            double vp = System.Math.Sqrt(mu * p) / rp;
            PerifocalAxes(elements, out Vector3d axisP, out Vector3d axisQ);
            return Propagate(new StateVector(axisP * rp, axisQ * vp), mu, sincePeriapsis);
        }

        /// <summary>
        /// Signed time since periapsis by universal variables from periapsis (σ₀ = 0): χ²C(αχ²)(1 − αr_p) = r − r_p with
        /// sign(χ) = sign(r·v), then √μ·t = (1 − αr_p)χ³S + r_p·χ. Well conditioned at any e, unlike the anomaly route near 1.
        /// </summary>
        static double TimeSincePeriapsis(StateVector state, double mu, double a, double e)
        {
            double r = state.Position.Magnitude;
            double p = Vector3d.Cross(state.Position, state.Velocity).SqrMagnitude / mu;
            double rp = p / (1.0 + e);
            double alpha = 1.0 / a;
            double k = 1.0 - alpha * rp;
            double sign = Vector3d.Dot(state.Position, state.Velocity) < 0 ? -1.0 : 1.0;
            double chi = sign * System.Math.Sqrt(2.0 * System.Math.Max(0.0, r - rp) / k);
            for (int i = 0; i < 20; i++)
            {
                double next = sign * System.Math.Sqrt(System.Math.Max(0.0, r - rp) / (k * StumpffFunctions.C(alpha * chi * chi)));
                bool converged = System.Math.Abs(next - chi) <= 1e-15 * System.Math.Abs(next);
                chi = next;
                if (converged)
                {
                    break;
                }
            }

            double z = alpha * chi * chi;
            return (k * chi * chi * chi * StumpffFunctions.S(z) + rp * chi) / System.Math.Sqrt(mu);
        }

        public double SpecificEnergy(StateVector state, double mu) =>
            0.5 * state.Velocity.SqrMagnitude - mu / state.Position.Magnitude;

        public double PeriapsisRadius(OrbitalElements elements) => elements.SemiMajorAxis * (1.0 - elements.Eccentricity);

        public double ApoapsisRadius(OrbitalElements elements) =>
            elements.Eccentricity < 1.0 ? elements.SemiMajorAxis * (1.0 + elements.Eccentricity) : double.PositiveInfinity;

        public double Period(OrbitalElements elements, double mu) =>
            elements.Eccentricity < 1.0 ? MathD.TwoPi / MeanMotion(elements, mu) : double.PositiveInfinity;

        public double MeanMotion(OrbitalElements elements, double mu)
        {
            double absA = System.Math.Abs(elements.SemiMajorAxis);
            return System.Math.Sqrt(mu / (absA * absA * absA));
        }

        public double MeanAnomalyAt(OrbitalElements elements, double mu, double time)
        {
            double m = elements.MeanAnomalyAtEpoch + MeanMotion(elements, mu) * (time - elements.Epoch);
            return elements.Eccentricity < 1.0 ? MathD.WrapPi(m) : m;
        }

        public double TrueAnomalyAt(OrbitalElements elements, double mu, double time) =>
            TrueAnomalyFromMean(MeanAnomalyAt(elements, mu, time), elements.Eccentricity);

        public double TrueAnomalyOf(StateVector state, double mu)
        {
            Describe(state, mu, out _, out _, out _, out _, out _, out double nu);
            return nu;
        }

        public double EccentricAnomalyFromMean(double meanAnomaly, double eccentricity) =>
            eccentricity < 1.0
                ? SolveElliptic(MathD.WrapPi(meanAnomaly), eccentricity)
                : SolveHyperbolic(meanAnomaly, eccentricity);

        public double MeanAnomalyFromEccentric(double eccentricAnomaly, double eccentricity) =>
            eccentricity < 1.0
                ? eccentricAnomaly - eccentricity * System.Math.Sin(eccentricAnomaly)
                : eccentricity * System.Math.Sinh(eccentricAnomaly) - eccentricAnomaly;

        public double EccentricAnomalyFromTrue(double trueAnomaly, double eccentricity)
        {
            double e = eccentricity;
            double sinNu = System.Math.Sin(trueAnomaly);
            double cosNu = System.Math.Cos(trueAnomaly);
            if (e < 1.0)
            {
                return System.Math.Atan2(System.Math.Sqrt(1.0 - e * e) * sinNu, e + cosNu);
            }

            return MathD.Asinh(System.Math.Sqrt(e * e - 1.0) * sinNu / (1.0 + e * cosNu));
        }

        public double TrueAnomalyFromEccentric(double eccentricAnomaly, double eccentricity)
        {
            double e = eccentricity;
            if (e < 1.0)
            {
                double half = 0.5 * eccentricAnomaly;
                double nu = 2.0 * System.Math.Atan2(
                    System.Math.Sqrt(1.0 + e) * System.Math.Sin(half), System.Math.Sqrt(1.0 - e) * System.Math.Cos(half));
                return MathD.WrapPi(nu);
            }

            return 2.0 * System.Math.Atan(System.Math.Sqrt((e + 1.0) / (e - 1.0)) * System.Math.Tanh(0.5 * eccentricAnomaly));
        }

        public double TrueAnomalyFromMean(double meanAnomaly, double eccentricity) =>
            TrueAnomalyFromEccentric(EccentricAnomalyFromMean(meanAnomaly, eccentricity), eccentricity);

        public double MeanAnomalyFromTrue(double trueAnomaly, double eccentricity) =>
            MeanAnomalyFromEccentric(EccentricAnomalyFromTrue(trueAnomaly, eccentricity), eccentricity);

        public double TimeToPeriapsis(StateVector state, double mu)
        {
            OrbitalElements el = ElementsFromState(state, mu, 0.0);
            if (el.Eccentricity < CircularEccentricity)
            {
                return double.PositiveInfinity;
            }

            double n = MeanMotion(el, mu);
            double m = el.MeanAnomalyAtEpoch;
            if (el.Eccentricity < 1.0)
            {
                return MathD.WrapTwoPi(-m) / n;
            }

            return m <= 0.0 ? -m / n : double.PositiveInfinity;
        }

        public double TimeToApoapsis(StateVector state, double mu)
        {
            OrbitalElements el = ElementsFromState(state, mu, 0.0);
            if (el.Eccentricity < CircularEccentricity || el.Eccentricity >= 1.0)
            {
                return double.PositiveInfinity;
            }

            return MathD.WrapTwoPi(System.Math.PI - el.MeanAnomalyAtEpoch) / MeanMotion(el, mu);
        }

        public bool TryGetTimeToRadius(StateVector state, double mu, double radius, RadialDirection direction, out double dt)
        {
            dt = double.PositiveInfinity;
            OrbitalElements el = ElementsFromState(state, mu, 0.0);
            double e = el.Eccentricity;
            if (e < CircularEccentricity || !(radius > 0))
            {
                return false;
            }

            double p = Vector3d.Cross(state.Position, state.Velocity).SqrMagnitude / mu;
            double cosNu = (p / radius - 1.0) / e;
            if (cosNu > 1.0 + 1e-12 || cosNu < -1.0 - 1e-12)
            {
                return false;
            }

            double crossing = System.Math.Acos(MathD.Clamp(cosNu, -1.0, 1.0));
            double target = direction == RadialDirection.Outward ? crossing : -crossing;
            double deltaM = MeanAnomalyFromTrue(target, e) - el.MeanAnomalyAtEpoch;
            double n = MeanMotion(el, mu);

            if (e < 1.0)
            {
                dt = RefineTimeToRadius(state, mu, radius, MathD.WrapTwoPi(deltaM) / n);
                return true;
            }

            if (deltaM < 0.0)
            {
                return false;
            }

            dt = RefineTimeToRadius(state, mu, radius, deltaM / n);
            return true;
        }

        /// <summary>
        /// Newton on r(t) − radius from the anomaly-based estimate (two steps at most). Near-radial and near-parabolic
        /// conics lose digits in the anomaly route (p → 0, e → 1); the propagated radius does not.
        /// </summary>
        double RefineTimeToRadius(StateVector state, double mu, double radius, double dt)
        {
            for (int i = 0; i < 2; i++)
            {
                StateVector there = Propagate(state, mu, dt);
                double r = there.Position.Magnitude;
                double rate = Vector3d.Dot(there.Position, there.Velocity) / r;
                double correction = (radius - r) / rate;
                if (!(System.Math.Abs(rate) > 0) || double.IsNaN(correction) || System.Math.Abs(correction) > 1e-3 * System.Math.Max(1.0, System.Math.Abs(dt)))
                {
                    break;
                }

                dt += correction;
            }

            return dt;
        }

        public Vector3d PositionAtTrueAnomaly(OrbitalElements elements, double trueAnomaly)
        {
            double e = elements.Eccentricity;
            double cosNu = System.Math.Cos(trueAnomaly);
            double r = elements.SemiLatusRectum / (1.0 + e * cosNu);
            PerifocalAxes(elements, out Vector3d p, out Vector3d q);
            return p * (r * cosNu) + q * (r * System.Math.Sin(trueAnomaly));
        }

        /// <summary>The perifocal unit vectors: P towards periapsis, Q 90° ahead in the direction of motion.</summary>
        static void PerifocalAxes(OrbitalElements el, out Vector3d p, out Vector3d q)
        {
            double cO = System.Math.Cos(el.LongitudeOfAscendingNode);
            double sO = System.Math.Sin(el.LongitudeOfAscendingNode);
            double cw = System.Math.Cos(el.ArgumentOfPeriapsis);
            double sw = System.Math.Sin(el.ArgumentOfPeriapsis);
            double ci = System.Math.Cos(el.Inclination);
            double si = System.Math.Sin(el.Inclination);
            p = new Vector3d(cO * cw - sO * sw * ci, sO * cw + cO * sw * ci, sw * si);
            q = new Vector3d(-cO * sw - sO * cw * ci, -sO * sw + cO * cw * ci, cw * si);
        }

        /// <summary>The shape, orientation and true anomaly of a state, with the degenerate-case conventions of <see cref="OrbitalElements"/>.</summary>
        static void Describe(
            StateVector state, double mu,
            out double a, out double e, out double inclination, out double raan, out double argP, out double nu)
        {
            Vector3d r = state.Position;
            Vector3d v = state.Velocity;
            double rMag = r.Magnitude;
            double v2 = v.SqrMagnitude;

            Vector3d h = Vector3d.Cross(r, v);
            double hMag = h.Magnitude;
            Vector3d hHat = h / hMag;

            a = -mu / (2.0 * (0.5 * v2 - mu / rMag));
            Vector3d eVec = (r * (v2 - mu / rMag) - v * Vector3d.Dot(r, v)) / mu;
            e = eVec.Magnitude;

            // Near a parabola keep a finite and (a, e) consistent with p = h²/μ: e² − 1 = −p/a, |e² − 1| ≥ 2·floor.
            double p = hMag * hMag / mu;
            double x = -p / a;
            if (!(System.Math.Abs(x) >= 2.0 * ParabolicFloor))
            {
                x = x < 0 ? -2.0 * ParabolicFloor : 2.0 * ParabolicFloor;
                a = -p / x;
                e = System.Math.Sqrt(1.0 + x);
            }

            inclination = System.Math.Atan2(System.Math.Sqrt(h.X * h.X + h.Y * h.Y), h.Z);

            var node = new Vector3d(-h.Y, h.X, 0.0); // ẑ × h
            double nodeMag = node.Magnitude;
            Vector3d nodeHat;
            if (nodeMag < EquatorialNodeRatio * hMag)
            {
                raan = 0.0;
                nodeHat = Vector3d.UnitX;
            }
            else
            {
                nodeHat = node / nodeMag;
                raan = MathD.WrapTwoPi(System.Math.Atan2(node.Y, node.X));
            }

            Vector3d eHat;
            if (e < CircularEccentricity)
            {
                e = 0.0;
                argP = 0.0;
                eHat = nodeHat;
            }
            else
            {
                eHat = eVec / eVec.Magnitude;
                argP = MathD.WrapTwoPi(System.Math.Atan2(Vector3d.Dot(hHat, Vector3d.Cross(nodeHat, eHat)), Vector3d.Dot(nodeHat, eHat)));
            }

            Vector3d rHat = r / rMag;
            nu = MathD.WrapPi(System.Math.Atan2(Vector3d.Dot(hHat, Vector3d.Cross(eHat, rHat)), Vector3d.Dot(eHat, rHat)));
        }

        /// <summary>Universal Kepler equation residual: r0·σ0·χ²C + (1 − αr0)χ³S + r0χ − √μ·Δt (monotone increasing in χ).</summary>
        static double KeplerResidual(double chi, double r0, double sigma0, double alpha, double sqrtMuDt)
        {
            double chi2 = chi * chi;
            double z = alpha * chi2;
            return sigma0 * chi2 * StumpffFunctions.C(z) + (1.0 - alpha * r0) * chi2 * chi * StumpffFunctions.S(z) + r0 * chi - sqrtMuDt;
        }

        /// <summary>
        /// Newton on the universal Kepler equation, kept inside a sign-changing bracket: a step that leaves the
        /// bracket, or would not at least halve it (the residual grows exponentially on a hyperbola, where plain
        /// Newton crawls), is replaced by bisection.
        /// </summary>
        static double SolveUniversalAnomaly(double chi, double lo, double hi, double r0, double sigma0, double alpha, double sqrtMuDt)
        {
            if (!(chi > lo && chi < hi))
            {
                chi = 0.5 * (lo + hi);
            }

            double previousStep = hi - lo;
            for (int iteration = 0; iteration < MaxIterations; iteration++)
            {
                double chi2 = chi * chi;
                double z = alpha * chi2;
                double c = StumpffFunctions.C(z);
                double s = StumpffFunctions.S(z);
                double f = sigma0 * chi2 * c + (1.0 - alpha * r0) * chi2 * chi * s + r0 * chi - sqrtMuDt;
                if (f == 0.0)
                {
                    return chi;
                }

                if (f < 0.0 || double.IsNaN(f) && chi < 0.0)
                {
                    lo = chi;
                }
                else
                {
                    hi = chi;
                }

                // dF/dχ is the radius at χ.
                double radius = chi2 * c + sigma0 * chi * (1.0 - z * s) + r0 * (1.0 - z * c);
                double step = f / radius;
                double next = chi - step;
                if (!(next > lo && next < hi) || !(System.Math.Abs(2.0 * step) <= previousStep))
                {
                    next = 0.5 * (lo + hi);
                    previousStep = hi - lo;
                }
                else
                {
                    previousStep = System.Math.Abs(step);
                }

                if (System.Math.Abs(next - chi) <= 1e-15 * System.Math.Max(System.Math.Abs(next), 1e-300) || hi - lo <= 4e-16 * System.Math.Abs(hi))
                {
                    return next;
                }

                chi = next;
            }

            return chi;
        }

        /// <summary>Kepler's equation E − e·sin E = M for M in [-π, π): bracketed Newton.</summary>
        static double SolveElliptic(double m, double e)
        {
            double lo = m - e;
            double hi = m + e;
            double ecc = e < 0.8 ? m + e * System.Math.Sin(m) : (m >= 0 ? System.Math.PI : -System.Math.PI);
            ecc = MathD.Clamp(ecc, lo, hi);

            for (int iteration = 0; iteration < MaxIterations; iteration++)
            {
                double f = ecc - e * System.Math.Sin(ecc) - m;
                if (f == 0.0)
                {
                    return ecc;
                }

                if (f < 0.0)
                {
                    lo = ecc;
                }
                else
                {
                    hi = ecc;
                }

                double next = ecc - f / (1.0 - e * System.Math.Cos(ecc));
                if (!(next >= lo && next <= hi))
                {
                    next = 0.5 * (lo + hi);
                }

                if (System.Math.Abs(next - ecc) <= 1e-15 * System.Math.Max(1.0, System.Math.Abs(next)))
                {
                    return next;
                }

                ecc = next;
            }

            return ecc;
        }

        /// <summary>Kepler's hyperbolic equation e·sinh F − F = M: bracketed Newton (odd in M).</summary>
        static double SolveHyperbolic(double m, double e)
        {
            if (m == 0.0)
            {
                return 0.0;
            }

            double absM = System.Math.Abs(m);
            // e·sinh F − F ≤ e·sinh F and ≥ (e − 1)·sinh F bound the root.
            double lo = MathD.Asinh(absM / e);
            double hi = MathD.Asinh(absM / (e - 1.0));
            double f0 = MathD.Clamp(System.Math.Log(2.0 * absM / e + 1.8), lo, hi);

            for (int iteration = 0; iteration < MaxIterations; iteration++)
            {
                double f = e * System.Math.Sinh(f0) - f0 - absM;
                if (f == 0.0)
                {
                    break;
                }

                if (f < 0.0)
                {
                    lo = f0;
                }
                else
                {
                    hi = f0;
                }

                double next = f0 - f / (e * System.Math.Cosh(f0) - 1.0);
                if (!(next >= lo && next <= hi))
                {
                    next = 0.5 * (lo + hi);
                }

                bool done = System.Math.Abs(next - f0) <= 1e-15 * System.Math.Max(1.0, System.Math.Abs(next));
                f0 = next;
                if (done)
                {
                    break;
                }
            }

            return m < 0 ? -f0 : f0;
        }
    }
}

namespace Spatium.Core.Contact
{
    /// <summary>
    /// A full-thrust vertical stop with the mass falling as it burns (astrodynamics review of the S4 read-outs; the constant-mass
    /// v²/2(a − g) stopped the test lander 10.65 m high from 800 m). Vertical thrust F_v = F·cos(tilt), mass flow ṁ, mass m₀,
    /// gravity g; the effective vertical exhaust velocity c = F_v/ṁ. From a descent rate u at ignition:
    /// <list type="bullet">
    /// <item>v(t) = c·ln(m₀/m(t)) − g·t − u, m(t) = m₀ − ṁt; the stop t_s solves v(t_s) = 0 (Newton from u/(F_v/m₀ − g)).</item>
    /// <item>Height lost s = u·t_s + g·t_s²/2 − c·[t_s − (m₁/ṁ)·ln(m₀/m₁)], m₁ = m(t_s) (∫ of v), plus u·t_spool for the spool-up.</item>
    /// </list>
    /// A pure value; no thrust or no gain over gravity → cannot stop.
    /// </summary>
    public readonly struct StopBurn
    {
        const int NewtonSteps = 30;

        public StopBurn(double verticalThrust, double massFlow, double mass, double gravity, double spoolTime)
        {
            VerticalThrust = verticalThrust;
            MassFlow = massFlow;
            Mass = mass;
            Gravity = gravity;
            SpoolTime = spoolTime;
        }

        public double VerticalThrust { get; }
        public double MassFlow { get; }
        public double Mass { get; }
        public double Gravity { get; }
        public double SpoolTime { get; }

        /// <summary>True when full thrust beats gravity from now (F_v/m₀ &gt; g).</summary>
        public bool CanStop => VerticalThrust > 0 && MassFlow > 0 && Mass > 0 && VerticalThrust / Mass > Gravity;

        /// <summary>Seconds of burn to stop from descent rate <paramref name="descent"/> (m/s, positive down).</summary>
        public double StopTime(double descent)
        {
            double c = VerticalThrust / MassFlow;
            double t = descent / (VerticalThrust / Mass - Gravity);
            for (int i = 0; i < NewtonSteps; i++)
            {
                double m = Mass - MassFlow * t;
                if (!(m > 0))
                {
                    t = 0.5 * Mass / MassFlow;
                    continue;
                }

                double f = c * System.Math.Log(Mass / m) - Gravity * t - descent;
                double slope = c * MassFlow / m - Gravity;
                double step = f / slope;
                t -= step;
                if (System.Math.Abs(step) < 1e-12 * (1 + t))
                {
                    break;
                }
            }

            return System.Math.Max(0.0, t);
        }

        /// <summary>Height lost stopping from descent rate <paramref name="descent"/>, m.</summary>
        public double HeightLost(double descent)
        {
            if (!(descent > 0))
            {
                return 0.0;
            }

            double c = VerticalThrust / MassFlow;
            double t = StopTime(descent);
            double end = Mass - MassFlow * t;
            double burnt = c * (t - end / MassFlow * System.Math.Log(Mass / end));
            return descent * SpoolTime + descent * t + 0.5 * Gravity * t * t - burnt;
        }

        /// <summary>
        /// Seconds of free fall left from descent rate <paramref name="descent"/> at height <paramref name="height"/> before a stop
        /// started then ends at the ground (bisection on the coast time; the mass does not change while coasting); 0 when late.
        /// </summary>
        public double LatestIgnition(double descent, double height)
        {
            if (HeightLost(descent) >= height)
            {
                return 0.0;
            }

            double g = Gravity;
            double low = 0.0, high = g > 0 ? (System.Math.Max(0.0, -descent) + System.Math.Sqrt(descent * descent + 2.0 * g * height)) / g + 1.0 : 1e6;
            for (int i = 0; i < 60; i++)
            {
                double t = 0.5 * (low + high);
                double u = descent + g * t;
                double left = height - descent * t - 0.5 * g * t * t;
                if (left > HeightLost(u))
                {
                    low = t;
                }
                else
                {
                    high = t;
                }
            }

            return low;
        }
    }
}

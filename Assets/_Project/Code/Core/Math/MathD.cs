namespace Spatium.Core.Math
{
    /// <summary>Pure double-precision helpers: angle wrapping, clamps, unit conversions.</summary>
    public static class MathD
    {
        /// <summary>2π.</summary>
        public const double TwoPi = 2.0 * System.Math.PI;

        /// <summary>Radians per degree.</summary>
        public const double DegreesToRadians = System.Math.PI / 180.0;

        /// <summary>Degrees per radian.</summary>
        public const double RadiansToDegrees = 180.0 / System.Math.PI;

        /// <summary>The angle wrapped into [0, 2π).</summary>
        public static double WrapTwoPi(double angle)
        {
            double wrapped = angle - TwoPi * System.Math.Floor(angle / TwoPi);
            // Floor can leave exactly 2π through rounding for tiny negative inputs.
            return wrapped >= TwoPi ? 0.0 : wrapped;
        }

        /// <summary>The angle wrapped into [-π, π).</summary>
        public static double WrapPi(double angle) => WrapTwoPi(angle + System.Math.PI) - System.Math.PI;

        /// <summary><paramref name="value"/> limited to [<paramref name="min"/>, <paramref name="max"/>].</summary>
        public static double Clamp(double value, double min, double max) =>
            value < min ? min : value > max ? max : value;

        /// <summary><paramref name="value"/> limited to [0, 1].</summary>
        public static double Clamp01(double value) => Clamp(value, 0.0, 1.0);

        /// <summary>Linear interpolation, unclamped.</summary>
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// <summary>The inverse hyperbolic sine (stable for large and negative arguments).</summary>
        public static double Asinh(double x)
        {
            double ax = System.Math.Abs(x);
            double r = ax > 1e8 ? System.Math.Log(2.0 * ax) : System.Math.Log(ax + System.Math.Sqrt(ax * ax + 1.0));
            return x < 0 ? -r : r;
        }

        /// <summary>The inverse hyperbolic tangent, for |x| &lt; 1.</summary>
        public static double Atanh(double x) => 0.5 * System.Math.Log((1.0 + x) / (1.0 - x));
        /// <summary>Moves <paramref name="current"/> towards <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
        public static double MoveTowards(double current, double target, double maxDelta)
        {
            double delta = target - current;
            return System.Math.Abs(delta) <= maxDelta ? target : current + System.Math.Sign(delta) * maxDelta;
        }
    }
}

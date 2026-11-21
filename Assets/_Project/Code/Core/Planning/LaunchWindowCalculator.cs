using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="ILaunchWindowCalculator"/>: scans f(t) = N̂_site(t) · r̂_target(t + transit) — the site's local north
    /// at lift-off (the due-east plane's normal) against the target's direction at the arrival — in steps of 1/96 of the body's
    /// sidereal day for two days, and bisects the first sign change to 1 ms. When the target's declination is within a few tenths of a degree
    /// of the latitude the day's two roots fall inside one sample and are missed (no window reported). Allocation-free and deterministic.
    /// </summary>
    public sealed class LaunchWindowCalculator : ILaunchWindowCalculator
    {
        /// <summary>Scan samples per sidereal day: f has two roots a day, so a sample every 15 min brackets each.</summary>
        const int SamplesPerDay = 96;

        /// <summary>The search span, sidereal days: the two daily roots are never further apart than one day.</summary>
        const int Days = 2;

        /// <summary>The bisection's end, s.</summary>
        const double TimeTolerance = 1e-3;

        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly IEphemeris _ephemeris;

        public LaunchWindowCalculator(IBodyCatalog bodies, IBodyFrames frames, IEphemeris ephemeris)
        {
            _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
            _frames = frames ?? throw new ArgumentNullException(nameof(frames));
            _ephemeris = ephemeris ?? throw new ArgumentNullException(nameof(ephemeris));
        }

        public bool TryFindNext(ILaunchSite site, BodyId target, double after, double transit, out LaunchWindow window)
        {
            window = default;
            double day = System.Math.Abs(_bodies.Get(site.Body).SiderealRotationPeriod);
            double step = day / SamplesPerDay;
            double a = after, fa = Miss(site, target, a, transit);
            for (int i = 1; i <= Days * SamplesPerDay; i++)
            {
                double b = after + i * step, fb = Miss(site, target, b, transit);
                if (fa == 0 || (fa < 0) != (fb < 0))
                {
                    double launch = fa == 0 ? a : Bisect(site, target, a, b, fa, transit);
                    window = Window(site, target, launch, transit);
                    return true;
                }

                a = b;
                fa = fb;
            }

            return false;
        }

        double Bisect(ILaunchSite site, BodyId target, double a, double b, double fa, double transit)
        {
            while (b - a > TimeTolerance)
            {
                double m = 0.5 * (a + b), fm = Miss(site, target, m, transit);
                if ((fm < 0) == (fa < 0))
                {
                    a = m;
                    fa = fm;
                }
                else
                {
                    b = m;
                }
            }

            return 0.5 * (a + b);
        }

        /// <summary>N̂_site(t) · r̂_target(t + transit): the sine of the target's angle out of the due-east plane.</summary>
        double Miss(ILaunchSite site, BodyId target, double time, double transit) =>
            Vector3d.Dot(North(site, time), _ephemeris.StateRelativeTo(target, site.Body, time + transit).Position.Normalized);

        /// <summary>The site's local north (local Y) in the body's inertial axes at <paramref name="time"/>.</summary>
        Vector3d North(ILaunchSite site, double time) => _frames.LocalFrameToInertial(site.Body, site.Location, time).Rotate(Vector3d.UnitY);

        LaunchWindow Window(ILaunchSite site, BodyId target, double launch, double transit)
        {
            Vector3d pole = _bodies.Get(site.Body).RotationAxis.Normalized;
            Vector3d toTarget = _ephemeris.StateRelativeTo(target, site.Body, launch + transit).Position.Normalized;
            double declination = System.Math.Asin(MathD.Clamp(Vector3d.Dot(toTarget, pole), -1.0, 1.0));
            return new LaunchWindow(site.Body, target, launch, launch + transit, System.Math.Abs(site.Location.Latitude), North(site, launch), declination);
        }
    }
}

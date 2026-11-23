using System;
using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The outbound planners' tunables (one home, S5 T8; values from the M5/M4 briefs): the free return's aim, the descent orbit, and the
    /// reference mission's assumptions the launch planning solves TLI on before the ascent has flown.
    /// </summary>
    public sealed class OutboundPlanningSettings
    {
        public OutboundPlanningSettings(double freeReturnGuess, double periselene, double returnPerigee, double descentPeriapsis, double deorbitLead,
            double insertionDelay, double insertionArc, double parkingAltitude, double minimumCoast, double minimumStay, double maximumStay,
            double sunLow, double sunAim, double sunHigh, double sunBehindCone, double parkingShare = 0.5)
        {
            ParkingShare = parkingShare;
            if (!(sunBehindCone > 0) || !(sunBehindCone <= System.Math.PI))
            {
                throw new ArgumentOutOfRangeException(nameof(sunBehindCone));
            }

            if (!(freeReturnGuess > 0) || !(periselene > 0) || !(descentPeriapsis > 0) || !(deorbitLead > 0) || !(insertionDelay > 0) || !(parkingAltitude > 0)
                || !(minimumCoast >= 0) || !(maximumStay > minimumStay) || !(sunHigh > sunLow) || !(sunAim >= sunLow) || !(sunAim <= sunHigh))
            {
                throw new ArgumentOutOfRangeException(nameof(freeReturnGuess));
            }

            FreeReturnGuess = freeReturnGuess;
            Periselene = periselene;
            ReturnPerigee = returnPerigee;
            DescentPeriapsis = descentPeriapsis;
            DeorbitLead = deorbitLead;
            InsertionDelay = insertionDelay;
            InsertionArc = insertionArc;
            ParkingAltitude = parkingAltitude;
            MinimumCoast = minimumCoast;
            MinimumStay = minimumStay;
            MaximumStay = maximumStay;
            SunLow = sunLow;
            SunAim = sunAim;
            SunHigh = sunHigh;
            SunBehindCone = sunBehindCone;
        }

        /// <summary>
        /// Brief §C (free return 3,158.7 m/s planar, periselene 110 km, return perigee 50 km), brief §D (descent orbit 100 × 15 km, deorbit 196°
        /// before the site), the LV-9 ascent as flown (insertion 404 s after lift-off, 0.201 rad downrange, 200 km), the first TLI ≥ 1,500 s
        /// after insertion, 3–24 h in lunar orbit, the Sun 7–15° up at touchdown, aimed at 11°, and behind the approach: its azimuth within 30° of
        /// the ground track's tail (S6 T11; the reference mission's retrograde orbit and morning Sun put it 5–6° off the tail, so 30° leaves room for an
        /// orbit up to ~20° off the equator, and a Sun abeam or ahead fails).
        /// </summary>
        public static OutboundPlanningSettings Default => new OutboundPlanningSettings(3158.7, 110e3, 50e3, 15e3, 196.0 * MathD.DegreesToRadians,
            404.0, 0.201, 200e3, 1500.0, 3 * 3600.0, 24 * 3600.0, 7.0 * MathD.DegreesToRadians, 11.0 * MathD.DegreesToRadians, 15.0 * MathD.DegreesToRadians,
            30.0 * MathD.DegreesToRadians);

        /// <summary>The free return's prograde TLI first guess, m/s.</summary>
        public double FreeReturnGuess { get; }

        /// <summary>The periselene the free return and the correction aim at, m above the datum.</summary>
        public double Periselene { get; }

        /// <summary>The free return's perigee on the way back, m above the parent's datum.</summary>
        public double ReturnPerigee { get; }

        /// <summary>The descent orbit's periapsis above the datum, m.</summary>
        public double DescentPeriapsis { get; }

        /// <summary>The deorbit this far (orbit angle) before the site: half a revolution to periapsis, periapsis 16° before the site, rad.</summary>
        public double DeorbitLead { get; }

        /// <summary>The ascent as flown: orbit insertion this long after lift-off, s.</summary>
        public double InsertionDelay { get; }

        /// <summary>The ascent as flown: insertion this far downrange of the pad (orbit angle), rad.</summary>
        public double InsertionArc { get; }

        /// <summary>The parking orbit's altitude, m.</summary>
        public double ParkingAltitude { get; }

        /// <summary>The first TLI ignition no sooner than this after insertion, s.</summary>
        public double MinimumCoast { get; }

        /// <summary>Lunar orbit time between the arrival and the landing the plan accepts, s.</summary>
        public double MinimumStay { get; }

        public double MaximumStay { get; }

        /// <summary>The Sun's elevation over the site at touchdown: least, aimed at, greatest, rad.</summary>
        public double SunLow { get; }

        public double SunAim { get; }
        public double SunHigh { get; }

        /// <summary>
        /// The Sun's azimuth at touchdown at most this far off the approach's tail (<see cref="SitePass.SunOffTail"/>), rad: the Sun behind the
        /// vehicle, so the braking and approach are flown over sunlit ground and shadows give relief ahead (Apollo's geometry).
        /// </summary>
        public double SunBehindCone { get; }

        /// <summary>The pass-selection lighting rule (one home): the Sun in the band at the site and behind the approach.</summary>
        public bool AcceptsLighting(in SitePass pass) => pass.Sun >= SunLow && pass.Sun <= SunHigh && SunBehind(pass.SunOffTail);

        /// <summary>The Sun behind the approach: <paramref name="offTail"/> (rad off the track's tail) within <see cref="SunBehindCone"/>.</summary>
        public bool SunBehind(double offTail) => offTail <= SunBehindCone;

        /// <summary>A parking orbit for the free-return offer: bound, its apoapsis inside this share of the target's distance (S5 T8).</summary>
        public double ParkingShare { get; }
    }
}

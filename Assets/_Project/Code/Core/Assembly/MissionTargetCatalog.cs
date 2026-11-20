using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference mission targets (immutable; the one home of these numbers, built at composition from the launch site,
    /// the launch body and the ascent program's target orbit and azimuth). The in-space legs: reference mission spec
    /// 2026-11-21 §1.2 (architecture A), vacuum-equivalent including typical losses. The ascent leg is
    /// <see cref="AscentRequirement.ToCircularOrbit"/> with <see cref="AscentLossAllowance"/>; the stages fired on the pad
    /// carry their back-pressure loss themselves (<see cref="StageConditionKind.Ascent"/>).
    /// </summary>
    public sealed class MissionTargetCatalog
    {
        /// <summary>
        /// Gravity + steering + drag on the way to a 200 km orbit, m/s: the mean of the two stock vehicles as flown on their
        /// programs (LongRun <c>MissionRunTests</c> / <c>Lv9MissionTests</c>, 28.5° N due east): LV-1 (lift-off T/W 1.44)
        /// 1,351 + 89 + 38 = 1,478; LV-9 (T/W 1.32) 1,541 + 63 + 19 = 1,623. A vehicle near either flies within about ±75 m/s
        /// of it; a lower lift-off T/W loses more to gravity.
        /// </summary>
        public const double AscentLossAllowance = 1550;

        /// <summary>The ascent leg's stable id (the budget strip's tooltip explains this leg).</summary>
        public const string AscentLegId = "ascent";

        public MissionTargetCatalog(double ascentToOrbit, double orbitAltitude)
        {
            AscentToOrbit = ascentToOrbit;
            string name = "LEO " + System.Math.Round(orbitAltitude / 1000).ToString(System.Globalization.CultureInfo.InvariantCulture) + " km";
            LowOrbit = new MissionTargetDefinition("leo_200", name, new[]
            {
                new MissionLegDefinition(AscentLegId, "Ascent to " + name, ascentToOrbit),
            }, true);
            LunarLandingAndReturn = new MissionTargetDefinition("lunar_landing_return", "Lunar landing and return", new[]
            {
                new MissionLegDefinition(AscentLegId, "Ascent to " + name, ascentToOrbit),
                new MissionLegDefinition("tli", "Trans-lunar injection", 3200),
                new MissionLegDefinition("mcc_out", "Outbound corrections", 30),
                new MissionLegDefinition("loi", "Lunar orbit insertion", 940),
                new MissionLegDefinition("deorbit", "Deorbit", 20),
                new MissionLegDefinition("descent", "Powered descent", 1860),
                new MissionLegDefinition("hover", "Terminal descent and hover", 120),
                new MissionLegDefinition("lunar_ascent", "Lunar ascent", 1900),
                new MissionLegDefinition("tei", "Trans-Earth injection", 1000),
                new MissionLegDefinition("mcc_return", "Return corrections", 30),
                new MissionLegDefinition("entry", "Entry and splashdown", 0),
            }, true);
            All = new[] { MissionTargetDefinition.None, LowOrbit, LunarLandingAndReturn };
        }

        /// <summary>
        /// The catalogue for launches from <paramref name="site"/> on <paramref name="body"/> along <paramref name="azimuth"/>
        /// (rad) to a circular orbit of <paramref name="orbitAltitude"/> (m). From Earth at 28.5° N due east to 200 km:
        /// 7,784 − 409 + 1,550 = 8,926 m/s.
        /// </summary>
        public static MissionTargetCatalog For(CelestialBodyDefinition body, ILaunchSite site, double azimuth, double orbitAltitude) =>
            new MissionTargetCatalog(AscentRequirement.ToCircularOrbit(body, site.Location.Latitude, azimuth, orbitAltitude, AscentLossAllowance), orbitAltitude);

        /// <summary>The ascent leg's Δv: pad to the low circular orbit, m/s.</summary>
        public double AscentToOrbit { get; }

        /// <summary><c>leo_200</c>: one leg, the ascent to the low circular orbit.</summary>
        public MissionTargetDefinition LowOrbit { get; }

        /// <summary><c>lunar_landing_return</c>: the reference mission's legs 1–11 in flight order.</summary>
        public MissionTargetDefinition LunarLandingAndReturn { get; }

        /// <summary>None, LEO, lunar landing and return (the top bar's list; Custom is made by <see cref="MissionTargetDefinition.Custom"/>).</summary>
        public IReadOnlyList<MissionTargetDefinition> All { get; }
    }
}

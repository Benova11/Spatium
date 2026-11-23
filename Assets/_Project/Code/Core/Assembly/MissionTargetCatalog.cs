using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference mission targets (immutable; the one home of these numbers, built at composition from the launch site,
    /// the launch body and the ascent program's target orbit and azimuth). The in-space legs: reference mission spec
    /// 2026-11-21 §1.2 (architecture A), vacuum-equivalent including typical losses, aligned with the flight-dynamics brief's
    /// as-built values: TLI 3,240 m/s (the non-planar free return's 3,160–3,170 planned + the fixed-vector finite-burn loss
    /// predicted by <c>INodeBurnCalculator</c>, 66 with the second stage's last 106 m/s at 4 g, + 10; M5 brief finding 7),
    /// LOI 929 m/s (912 at the free return's v∞ 1.07 km/s + 5° of plane change, brief §D), deorbit 22 m/s from the 112 km orbit
    /// (M5 brief finding 7), lunar ascent 1,850 m/s including circularisation, TEI 950 m/s (a Δv budget, the flight time free: 2.5–2.9 d) and
    /// 30 m/s of corrections each way (M5 brief §J). The ascent leg is
    /// <see cref="AscentRequirement.ToCircularOrbit"/> without losses plus <see cref="AscentLoss"/> for the design's lift-off
    /// T/W (resolved by the budget); the stages fired on the pad carry their back-pressure loss themselves
    /// (<see cref="StageConditionKind.Ascent"/>).
    /// </summary>
    public sealed class MissionTargetCatalog
    {
        /// <summary>The ascent leg's stable id (the budget strip's tooltip explains this leg).</summary>
        public const string AscentLegId = "ascent";

        /// <param name="ascentToOrbit">The ascent's ideal Δv (orbital speed less the site's rotation), m/s.</param>
        /// <param name="orbitAltitude">The parking orbit's altitude, m.</param>
        /// <param name="ascentLoss">The ascent's loss by lift-off T/W (<see cref="AscentLossModel.Default"/>).</param>
        public MissionTargetCatalog(double ascentToOrbit, double orbitAltitude, AscentLossModel ascentLoss)
        {
            AscentToOrbit = ascentToOrbit;
            AscentLoss = ascentLoss ?? AscentLossModel.None;
            string name = "LEO " + System.Math.Round(orbitAltitude / 1000).ToString(System.Globalization.CultureInfo.InvariantCulture) + " km";
            LowOrbit = new MissionTargetDefinition("leo_200", name, new[]
            {
                new MissionLegDefinition(AscentLegId, "Ascent to " + name, ascentToOrbit, AscentLoss),
            }, true);
            LunarLandingAndReturn = new MissionTargetDefinition("lunar_landing_return", "Moon - land and return", new[]
            {
                new MissionLegDefinition(AscentLegId, "Ascent to " + name, ascentToOrbit, AscentLoss),
                new MissionLegDefinition("tli", "Trans-lunar injection", 3240),
                new MissionLegDefinition("mcc_out", "Outbound corrections", 30),
                new MissionLegDefinition("loi", "Lunar orbit insertion", 929),
                new MissionLegDefinition("deorbit", "Deorbit", 22),
                new MissionLegDefinition("descent", "Powered descent", 1860),
                new MissionLegDefinition("hover", "Terminal descent and hover", 120),
                new MissionLegDefinition("lunar_ascent", "Lunar ascent", 1850),
                new MissionLegDefinition("tei", "Trans-Earth injection", 950),
                new MissionLegDefinition("mcc_return", "Return corrections", 30),
                new MissionLegDefinition("entry", "Entry and splashdown", 0),
            }, true, LunarTimeline);
            All = new[] { MissionTargetDefinition.None, LowOrbit, LunarLandingAndReturn };
        }

        /// <summary>
        /// The catalogue for launches from <paramref name="site"/> on <paramref name="body"/> along <paramref name="azimuth"/>
        /// (rad) to a circular orbit of <paramref name="orbitAltitude"/> (m), with the default ascent-loss fit. From Earth at
        /// 28.5° N due east to 200 km: 7,784 − 409 = 7,375 m/s ideal, + 2,300/ψ₀ − 120 (LV-1 ψ₀ 1.44: 8,852; LV-9 1.32: 8,998).
        /// </summary>
        public static MissionTargetCatalog For(CelestialBodyDefinition body, ILaunchSite site, double azimuth, double orbitAltitude) =>
            new MissionTargetCatalog(AscentRequirement.ToCircularOrbit(body, site.Location.Latitude, azimuth, orbitAltitude, 0.0), orbitAltitude,
                AscentLossModel.Default);

        /// <summary>The ascent leg's ideal Δv: pad to the low circular orbit without losses, m/s.</summary>
        public double AscentToOrbit { get; }

        /// <summary>The ascent leg's loss by lift-off T/W.</summary>
        public AscentLossModel AscentLoss { get; }

        /// <summary><c>leo_200</c>: one leg, the ascent to the low circular orbit.</summary>
        public MissionTargetDefinition LowOrbit { get; }

        /// <summary><c>lunar_landing_return</c>: the reference mission's legs 1–11 in flight order.</summary>
        public MissionTargetDefinition LunarLandingAndReturn { get; }

        /// <summary>
        /// The lunar target's timeline (UX living-vehicle §8, §17.6; M6 brief §8): 7.0 d (the flown reference 6.9 d); the wings stowed for the first
        /// 2 h (to TLI's cut-off, brief calc.); separation at EI − 15 min; 15 min from the interface to splashdown; the 4 h recovery wait; the
        /// longest shadow in a 100 km lunar orbit; the Moon at its farthest, 405,500 km; a 2 h surface stay with the Sun 11° up (brief §1, §D).
        /// </summary>
        public static MissionTimeline LunarTimeline { get; } =
            new MissionTimeline(7.0 * 86400, 2 * 3600, 900, 900, 4 * 3600, new Bodies.BodyId("moon"), 100e3, 405.5e6, 2 * 3600, 11 * Math.MathD.DegreesToRadians);

        /// <summary>
        /// The hall's target when a design carries none (UX gate, the first 30 seconds): the game's one mission, so the hall opens on
        /// it (<c>Moon - land and return</c>).
        /// </summary>
        public MissionTargetDefinition Default => LunarLandingAndReturn;

        /// <summary>None, LEO, lunar landing and return (the top bar's list; Custom is made by <see cref="MissionTargetDefinition.Custom"/>).</summary>
        public IReadOnlyList<MissionTargetDefinition> All { get; }
    }
}

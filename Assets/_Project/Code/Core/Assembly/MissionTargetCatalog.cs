using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference mission targets (the one home of these numbers until the engine side's data asset maps onto
    /// <see cref="MissionTargetDefinition"/>). Values: reference mission spec 2026-11-21 §1.2 (architecture A), vacuum
    /// equivalent including typical losses — estimates for the <c>astrodynamicist</c> to confirm. The ascent leg is the
    /// middle of the spec's 9,300–9,600 m/s band (the UX placeholder, 9,400).
    /// </summary>
    public static class MissionTargetCatalog
    {
        /// <summary>Pad to a 200 km circular orbit at i = 28.5°, m/s.</summary>
        public const double AscentToLeo = 9400;

        /// <summary><c>leo_200</c>: one leg, ascent to LEO 200 km.</summary>
        public static readonly MissionTargetDefinition Leo200 = new MissionTargetDefinition("leo_200", "LEO 200 km", new[]
        {
            new MissionLegDefinition("ascent", "Ascent to LEO", AscentToLeo),
        }, true);

        /// <summary><c>lunar_landing_return</c>: the reference mission's legs 1–11 in flight order.</summary>
        public static readonly MissionTargetDefinition LunarLandingAndReturn = new MissionTargetDefinition("lunar_landing_return", "Lunar landing and return", new[]
        {
            new MissionLegDefinition("ascent", "Ascent to LEO", AscentToLeo),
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

        /// <summary>None, LEO 200 km, lunar landing and return (the top bar's list; Custom is made by <see cref="MissionTargetDefinition.Custom"/>).</summary>
        public static readonly IReadOnlyList<MissionTargetDefinition> All = new[] { MissionTargetDefinition.None, Leo200, LunarLandingAndReturn };
    }
}

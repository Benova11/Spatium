using Spatium.Core.Flight;

namespace Spatium.Core.Mission
{
    /// <summary>What the leg rules know of a finished burn.</summary>
    public readonly struct BurnFacts
    {
        public BurnFacts(bool aboutMoon, FlightProgramId program, bool boundAfter, double apoapsisAfter, double parentDistance)
        {
            AboutMoon = aboutMoon;
            Program = program;
            BoundAfter = boundAfter;
            ApoapsisAfter = apoapsisAfter;
            ParentDistance = parentDistance;
        }

        /// <summary>The burn was about a body with a parent (a moon), not about the planet.</summary>
        public bool AboutMoon { get; }

        /// <summary>The program engaged when it ended (None by hand).</summary>
        public FlightProgramId Program { get; }

        /// <summary>The orbit after it is bound to its body.</summary>
        public bool BoundAfter { get; }

        /// <summary>Its apoapsis radius after (m; +∞ unbound) …</summary>
        public double ApoapsisAfter { get; }

        /// <summary>… against the distance to the next body out (the Moon's from the planet, m).</summary>
        public double ParentDistance { get; }
    }

    /// <summary>Which mission leg a burn belongs to, and where the mission is after it (the one table of the lunar mission's legs).</summary>
    public interface IMissionLegRules
    {
        /// <summary>The leg id of a burn ending in <paramref name="progress"/> with <paramref name="facts"/>, and the progress after it.</summary>
        string Classify(MissionProgress progress, in BurnFacts facts, out MissionProgress next);
    }

    /// <summary>
    /// The reference <see cref="IMissionLegRules"/> (the catalogue's legs, <c>MissionTargetCatalog.LunarLandingAndReturn</c>): the Earth ascent
    /// until the parking orbit; there, a burn whose apoapsis reaches half the Moon's distance (or escapes) is TLI; on the way out every burn
    /// is a correction until one about the Moon leaves the vehicle bound (LOI); in lunar orbit DESCENT's burns are the descent and any
    /// other the deorbit; from the surface the ascent and its circularisation; a burn about the Moon that leaves it unbound is TEI; then
    /// corrections home. One table: the switch on <see cref="MissionProgress"/> lives here only.
    /// </summary>
    public sealed class MissionLegRules : IMissionLegRules
    {
        public string Classify(MissionProgress progress, in BurnFacts facts, out MissionProgress next)
        {
            next = progress;
            switch (progress)
            {
                case MissionProgress.Pad:
                case MissionProgress.Ascent:
                    return "ascent";
                case MissionProgress.ParkingOrbit:
                    if (!facts.BoundAfter || facts.ApoapsisAfter > 0.5 * facts.ParentDistance)
                    {
                        next = MissionProgress.Outbound;
                        return "tli";
                    }

                    return "ascent";
                case MissionProgress.Outbound:
                    if (facts.AboutMoon && facts.BoundAfter)
                    {
                        next = MissionProgress.MoonOrbit;
                        return "loi";
                    }

                    return "mcc_out";
                case MissionProgress.MoonOrbit:
                    return facts.Program == FlightProgramId.Descent ? "descent" : "deorbit";
                case MissionProgress.MoonSurface:
                case MissionProgress.MoonAscent:
                    if (facts.AboutMoon && !facts.BoundAfter)
                    {
                        next = MissionProgress.Return;
                        return "tei";
                    }

                    next = MissionProgress.MoonAscent;
                    return "lunar_ascent";
                default:
                    return "mcc_return";
            }
        }
    }
}

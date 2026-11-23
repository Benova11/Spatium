using Spatium.Core.Vehicles;

namespace Spatium.Meta.Saves
{
    /// <summary>What a save's vehicle was doing, as the save list and the load advisory word it (living-vehicle UX §11.3).</summary>
    public enum SaveSituationKind
    {
        /// <summary>Not known (a damaged or empty summary).</summary>
        Unknown = 0,

        /// <summary>Held on the pad.</summary>
        OnPad = 1,

        /// <summary>A bound orbit with its periapsis above the datum (<c>Orbit 108 x 112 km (Moon)</c>).</summary>
        Orbit = 2,

        /// <summary>Coasting on a path that meets the surface (periapsis below the datum).</summary>
        Suborbital = 3,

        /// <summary>Coasting on an unbound path (leaving the body).</summary>
        Escape = 4,

        /// <summary>Off rails: under thrust, in the air or under canopy.</summary>
        InFlight = 5,

        Landed = 6,
        Splashed = 7,

        /// <summary>The vehicle was destroyed (a save is refused after; an old file may still say so).</summary>
        Lost = 8,
    }

    /// <summary>
    /// The save list's situation from a save's summary (UX §11.3: "situation from Core"), the one rule (S6 T6b): Core's situation, and for a
    /// coast its periapsis and apoapsis — a bound orbit above the datum, a suborbital arc, or an escape (no apoapsis). Pure.
    /// </summary>
    public static class SaveSituation
    {
        public static SaveSituationKind Of(SaveSummary summary)
        {
            switch (summary.Situation)
            {
                case Situation.Prelaunch:
                    return summary.Body.IsNone ? SaveSituationKind.Unknown : SaveSituationKind.OnPad;
                case Situation.Landed:
                    return SaveSituationKind.Landed;
                case Situation.Splashed:
                    return SaveSituationKind.Splashed;
                case Situation.Destroyed:
                    return SaveSituationKind.Lost;
                case Situation.Flying:
                    return SaveSituationKind.InFlight;
                default:
                    return Coast(summary.PeriapsisAltitude, summary.ApoapsisAltitude);
            }
        }

        static SaveSituationKind Coast(double periapsis, double apoapsis)
        {
            if (double.IsNaN(periapsis))
            {
                return SaveSituationKind.Unknown;
            }

            if (double.IsNaN(apoapsis) || double.IsInfinity(apoapsis) || apoapsis < periapsis)
            {
                return SaveSituationKind.Escape;
            }

            return periapsis < 0 ? SaveSituationKind.Suborbital : SaveSituationKind.Orbit;
        }
    }
}

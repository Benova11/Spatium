namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's own time to touchdown (UX gate S6 re-run C2 (d): never radar altitude over the sink rate): in APPROACH the guidance's time-to-go
    /// to the low gate (its status, <see cref="ProgramStatusKind.SiteAhead"/>) plus TERMINAL's descent from the gate's height; in TERMINAL that
    /// descent from the radar altitude now (<see cref="ProgramStatusKind.RateOfDescent"/>). TERMINAL's law holds the upper rate down to the switch
    /// altitude and the lower one below it (<see cref="DescentTerminal"/>; the pilot's trim left out). None (NaN) in ARMED and BRAKING: BRAKING's
    /// guidance aims at the high gate, and the time after it is not the guidance's. Pure, SI.
    /// </summary>
    public static class DescentTimeToGo
    {
        /// <summary>TERMINAL's time from <paramref name="height"/> m of radar altitude to contact at <paramref name="law"/>'s rates, s.</summary>
        public static double Terminal(double height, DescentTerminal law)
        {
            if (!(height > 0))
            {
                return 0.0;
            }

            double upper = System.Math.Max(law.UpperRate, law.MinimumDescentRate);
            double lower = System.Math.Max(law.LowerRate, law.MinimumDescentRate);
            double below = System.Math.Min(height, law.RateSwitchAltitude);
            return (height - below) / upper + below / lower;
        }

        /// <summary>Seconds to touchdown from DESCENT's status <paramref name="status"/>; NaN where the guidance gives none.</summary>
        public static double Touchdown(in ProgramStatus status, DescentSettings settings)
        {
            if (status.Program != FlightProgramId.Descent)
            {
                return double.NaN;
            }

            if (status.Phase == ProgramPhase.DescentApproach && status.Kind == ProgramStatusKind.SiteAhead && status.Value2 >= 0)
            {
                return status.Value2 + Terminal(settings.LowGate.Height, settings.Terminal);
            }

            if (status.Phase == ProgramPhase.DescentTerminal && status.Kind == ProgramStatusKind.RateOfDescent)
            {
                return Terminal(status.Value2, settings.Terminal);
            }

            return double.NaN;
        }
    }
}

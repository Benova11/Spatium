using Spatium.Core.Contact;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Chooses what a touchdown report says (planning UX §7.6: "hard landing and tip-over name their causes"): a tip-over names the
    /// settled tilt against the tip angle; a hard landing its first exceeded limit in the order sink rate, horizontal speed, slope,
    /// then a bottomed or overloaded leg (a bottomed leg is named beside a speed cause too); a destruction its sink rate against the
    /// sink limit. Every limit is Core's (<see cref="TouchdownLimits"/>, the report's tip angle). Pure.
    /// </summary>
    public static class TouchdownMessages
    {
        /// <summary>The message for <paramref name="report"/> judged against <paramref name="limits"/>.</summary>
        public static TouchdownMessage Select(TouchdownReport report, TouchdownLimits limits)
        {
            int leg = 0;
            TouchdownLimit legCause = TouchdownLimit.None;
            for (int i = 0; i < report.Legs.Count && leg == 0; i++)
            {
                LegTouchdown peaks = report.Legs[i];
                if (peaks.Bottomed || peaks.Overloaded)
                {
                    leg = i + 1;
                    legCause = peaks.Bottomed ? TouchdownLimit.LegBottomed : TouchdownLimit.LegOverloaded;
                }
            }

            double sinkLimit = limits.SinkRateLimit(report.Slope);
            switch (report.Outcome)
            {
                case TouchdownOutcome.Tipped:
                    return new TouchdownMessage(report.Outcome, TouchdownLimit.None, report.SettledTilt, report.TipLimit, leg, legCause);
                case TouchdownOutcome.Destroyed:
                    return new TouchdownMessage(report.Outcome, TouchdownLimit.SinkRate, report.SinkRate, sinkLimit, leg, legCause);
                case TouchdownOutcome.HardLanding:
                    TouchdownLimit exceeded = report.Exceeded;
                    if ((exceeded & TouchdownLimit.SinkRate) != 0)
                    {
                        return new TouchdownMessage(report.Outcome, TouchdownLimit.SinkRate, report.SinkRate, sinkLimit, leg, legCause);
                    }

                    if ((exceeded & TouchdownLimit.HorizontalSpeed) != 0)
                    {
                        return new TouchdownMessage(report.Outcome, TouchdownLimit.HorizontalSpeed, report.HorizontalSpeed, limits.MaxHorizontalSpeed, leg, legCause);
                    }

                    if ((exceeded & TouchdownLimit.Slope) != 0)
                    {
                        return new TouchdownMessage(report.Outcome, TouchdownLimit.Slope, report.Slope, limits.MaxSlope, leg, legCause);
                    }

                    return new TouchdownMessage(report.Outcome, legCause, double.NaN, double.NaN, leg, legCause);
                default:
                    return new TouchdownMessage(report.Outcome, TouchdownLimit.None, report.SinkRate, sinkLimit, 0, TouchdownLimit.None);
            }
        }
    }
}

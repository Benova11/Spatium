using System.Collections.Generic;
using System.Text;
using Spatium.Core.Mission;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The mission summary's three systems lines after EARTH (UX living-vehicle §10, ≤ 100 characters each), from Core's mission record:
    /// <c>POWER  lowest 66% (T+ 1h 52m) · 88% at splashdown · 45% after 4 h of recovery (est.)</c>,
    /// <c>LIFE   left at splashdown O2 5.0 · H2O 10.0 · LiOH 3.2 kg · cabin CO2 peak 0.6 kPa</c>,
    /// <c>RCS    S11 RETURN 102 of 400 kg used · capsule 14 of 60 kg used · contact 91% of the flight</c>. A mission that ended without a
    /// splashdown says what was left at its end. A missing number is —, never 0.
    /// </summary>
    public sealed class MissionSystemsText
    {
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue();

        public MissionSystemsText(IUnitFormatter format)
        {
            _format = format;
        }

        public void Append(StringBuilder text, IMissionSystemsSummary summary, bool splashed)
        {
            MissionSystemsRecord s = summary.Systems;
            if (s == null || double.IsNaN(s.MinimumStateOfCharge))
            {
                return;
            }

            _format.Percent(s.MinimumStateOfCharge, _a);
            _format.TimeToShort(s.MinimumStateOfChargeAt - summary.LaunchTime, _b);
            text.Append("\nPOWER  lowest ").Append(_a.Text).Append("% (T+ ").Append(_b.Text).Append(')');
            if (splashed && !double.IsNaN(s.SplashStateOfCharge))
            {
                _format.Percent(s.SplashStateOfCharge, _a);
                text.Append(" · ").Append(_a.Text).Append("% at splashdown");
            }

            if (!double.IsNaN(summary.RecoveryStateOfCharge))
            {
                _format.Percent(System.Math.Max(0, summary.RecoveryStateOfCharge), _a);
                _format.TimeToShort(summary.RecoveryWait, _b);
                text.Append(" · ").Append(_a.Text).Append("% after ").Append(_b.Text).Append(" of recovery (est.)");
            }

            text.Append("\nLIFE   left at ").Append(splashed ? "splashdown " : "the end ");
            Pool(text, "O2 ", s.Oxygen, " · ");
            Pool(text, "H2O ", s.Water, " · ");
            Pool(text, "LiOH ", s.LithiumHydroxide, " kg");
            _format.PartialPressure(s.PeakCarbonDioxide, _a);
            text.Append(" · cabin CO2 peak ").Append(AlertText.WithUnit(_a));

            text.Append("\nRCS    ");
            IReadOnlyList<SummaryRcsUse> rcs = summary.Rcs;
            for (int i = 0; i < rcs.Count; i++)
            {
                _format.Consumable(rcs[i].Used, _a);
                _format.Consumable(rcs[i].Loaded, _b);
                // Two hosts a line (≤ 100 characters, §10): the rest wrap under the first, indented.
                if (i > 0 && i % 2 == 0)
                {
                    text.Append("\n       ");
                }

                text.Append(rcs[i].Label).Append(' ').Append(_a.Text).Append(" of ").Append(AlertText.WithUnit(_b)).Append(" used · ");
            }

            _format.Percent(s.Coverage, _a);
            text.Append("contact ").Append(_a.Text).Append("% of the flight");
        }

        void Pool(StringBuilder text, string name, double kg, string after)
        {
            _format.Consumable(kg, _a);
            text.Append(name).Append(_a.Text).Append(after);
        }
    }
}

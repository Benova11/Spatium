using System.Collections.Generic;
using System.Text;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The words of the hall's SYSTEMS section and its checklist facts (UX living-vehicle §8.1, §8.2): the one table that turns Core's
    /// <see cref="SystemsAnalysis"/> into the section's lines (≤ 40 characters, with each row's formula as its tooltip) and a
    /// <see cref="SystemsCheckKind"/> into its line. Numbers through the one formatter; strings built only when the model's revision changes.
    /// </summary>
    public sealed class SystemsHallText
    {
        /// <summary>The pools in <see cref="SystemsAnalysis.FirstPool"/>'s order (0 O2, 1 water, 2 LiOH).</summary>
        static readonly string[] PoolWords = { "O2", "water", "LiOH" };

        const string Indent = "       ";

        const string PowerTip = "Wings: their rated output square to the Sun at 1 AU. Load: everything on in flight (always, crewed, deployed). "
                                + "Alone: the charge above the floor at that load, after discharge losses. Shadow: the target's longest eclipse "
                                + "(circular orbit, Sun in its plane) and the charge it takes. Stowed to TLI: the charge left at TLI cut-off with the "
                                + "wings stowed from lift-off. Capsule alone: its own battery from separation through entry and the recovery wait.";

        const string LifeTip = "Days each supply lasts the crew at the nominal rates; the endurance is the first of O2, water and LiOH to run out "
                               + "(food has no consequence within a mission of this length). Need: the target's duration.";

        const string RcsTip = "Attitude propellant (MMH/NTO) in each stage's thruster host, as loaded.";

        const string CommsTip = "The antennas aboard and the best link tier at the target's farthest range to the best ground station.";

        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue();
        readonly FormattedValue _b = new FormattedValue();
        readonly FormattedValue _c = new FormattedValue();
        readonly StringBuilder _line = new StringBuilder(48);

        public SystemsHallText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>The header's words: <c>SYSTEMS  2 crew · target 7.0 d</c>.</summary>
        public string Title(ISystemsHallModel model)
        {
            SystemsAnalysis a = model.Analysis;
            string crew = a.Crew > 0 ? a.Crew + " crew" : "uncrewed";
            if (!model.Timeline.HasDuration)
            {
                return "SYSTEMS  " + crew;
            }

            _format.EnduranceDays(model.Timeline.Duration / 86400.0, _a);
            return "SYSTEMS  " + crew + " · target " + _a.Text + " d";
        }

        /// <summary>The verdict: <c>READY</c>, or the cautions counted (advisories inform only).</summary>
        public static string Verdict(ISystemsHallModel model) =>
            model.CautionCount == 0 ? "READY" : model.CautionCount + (model.CautionCount == 1 ? " CAUTION" : " CAUTIONS");

        /// <summary>Fills <paramref name="lines"/> and <paramref name="tips"/> with the section's rows.</summary>
        public void Rows(ISystemsHallModel model, List<string> lines, List<string> tips)
        {
            lines.Clear();
            tips.Clear();
            Power(model, lines, tips);
            Life(model.Analysis, model.Timeline, lines, tips);
            Rcs(model.Hosts, lines, tips);
            Comms(model, lines, tips);
        }

        void Power(ISystemsHallModel model, List<string> lines, List<string> tips)
        {
            SystemsAnalysis a = model.Analysis;
            _format.RatedPower(a.CruiseLoad, _b);
            if (a.WingsRated > 0)
            {
                _format.RatedPower(a.WingsRated, _a);
                Add(lines, tips, "POWER  wings " + _a.Text + " kW · load " + _b.Text + " kW", PowerTip);
            }
            else
            {
                Add(lines, tips, "POWER  no wings · load " + _b.Text + " kW", PowerTip);
            }

            if (a.BatteryCapacity > 0)
            {
                _format.Energy(a.BatteryCapacity, _a);
                _format.EnduranceTime(a.BatteryAlone, _b);
                Add(lines, tips, Indent + "battery " + _a.Text + " kWh · " + (double.IsInfinity(a.BatteryAlone) ? "no load" : _b.Text + " alone"), PowerTip);
            }
            else
            {
                Add(lines, tips, Indent + "no battery", PowerTip);
            }

            if (a.LongestShadow > 0 && a.BatteryCapacity > 0)
            {
                _format.EnduranceTime(a.LongestShadow, _a);
                _format.Percent(-a.LongestShadowDrain / a.BatteryCapacity, _b);
                string body = model.Body.Length > 0 ? " (" + model.Body + ")" : string.Empty;
                Add(lines, tips, Indent + "longest shadow " + _a.Text + body + ": " + _b.Text + "%", PowerTip);
            }

            if (model.Timeline.StowedFromLiftOff > 0 && a.BatteryCapacity > 0)
            {
                _format.Percent(a.LowestStowedToTli, _a);
                Add(lines, tips, Indent + "stowed to TLI: lowest " + _a.Text + "%", PowerTip);
            }

            if (!double.IsNaN(a.CapsuleAfterRecovery))
            {
                _format.Percent(a.CapsuleAfterRecovery, _a);
                Add(lines, tips, Indent + "capsule alone: " + _a.Text + "% after recovery", PowerTip);
            }
        }

        void Life(SystemsAnalysis a, MissionTimeline timeline, List<string> lines, List<string> tips)
        {
            if (a.Crew <= 0 || a.FirstPool < 0)
            {
                Add(lines, tips, a.Crew <= 0 ? "LIFE   no crew" : "LIFE   no life support", LifeTip);
                return;
            }

            _format.EnduranceDays(a.EnduranceDays, _a);
            string need = string.Empty;
            if (timeline.HasDuration)
            {
                _format.EnduranceDays(timeline.Duration / 86400.0, _b);
                need = " · need " + _b.Text;
            }

            Add(lines, tips, "LIFE   " + _a.Text + " d (" + PoolWords[a.FirstPool] + " first)" + need, LifeTip);
            _line.Clear().Append(Indent);
            // One space between pools: the spec's two would run the row to 46 characters, past the column (≤ 40 after the key).
            Pool(_line, "O2 ", a.OxygenDays).Append(' ');
            Pool(_line, "H2O ", a.WaterDays).Append(' ');
            Pool(_line, "LiOH ", a.LithiumHydroxideDays).Append(' ');
            Pool(_line, "food ", a.FoodDays);
            Add(lines, tips, _line.ToString(), LifeTip);
        }

        StringBuilder Pool(StringBuilder line, string word, double days)
        {
            _format.EnduranceDays(days, _c);
            return line.Append(word).Append(_c.Text);
        }

        void Rcs(IReadOnlyList<SystemsHostRow> hosts, List<string> lines, List<string> tips)
        {
            if (hosts.Count == 0)
            {
                Add(lines, tips, "RCS    none", RcsTip);
                return;
            }

            for (int i = 0; i < hosts.Count; i += 2)
            {
                _line.Clear().Append(i == 0 ? "RCS    " : Indent);
                Host(_line, hosts[i]);
                if (i + 1 < hosts.Count)
                {
                    Host(_line.Append(" · "), hosts[i + 1]);
                }

                Add(lines, tips, _line.Append(" kg").ToString(), RcsTip);
            }
        }

        void Host(StringBuilder line, SystemsHostRow host)
        {
            _format.Count(host.Kilograms, _c);
            line.Append(host.Stage.Length > 0 ? host.Stage : host.Capsule ? "capsule" : "unstaged").Append(' ').Append(_c.Text);
        }

        void Comms(ISystemsHallModel model, List<string> lines, List<string> tips)
        {
            SystemsAnalysis a = model.Analysis;
            string antennas = a.Omnis > 0 && a.Dishes > 0 ? "omni + HGA" : a.Dishes > 0 ? "HGA" : a.Omnis > 0 ? "omni" : "no antenna";
            string range = model.Timeline.FarthestRange > 0 && model.Body.Length > 0 ? " · " + model.Body + ": " + Tier(a.FarthestTier) : string.Empty;
            Add(lines, tips, "COMMS  " + antennas + range, CommsTip);
        }

        static string Tier(Spatium.Core.Comms.LinkTier tier) =>
            tier == Spatium.Core.Comms.LinkTier.High ? "HIGH" : tier == Spatium.Core.Comms.LinkTier.Low ? "LOW" : "NONE";

        /// <summary>A systems checklist line (UX §8.2), in the spec's words with Core's numbers.</summary>
        public string Check(in SystemsCheckRow row, ISystemsHallModel model)
        {
            SystemsCheck c = row.Check;
            SystemsAnalysis a = model.Analysis;
            MissionTimeline t = model.Timeline;
            string first = a.FirstPool >= 0 ? PoolWords[a.FirstPool] : "LiOH";
            switch (c.Kind)
            {
                case SystemsCheckKind.EnduranceShort:
                    return "Life support lasts " + Days(c.Value1, _a) + " d (" + first + " first) - the target takes " + Days(c.Value2, _b) + " d";
                case SystemsCheckKind.EnduranceMarginLow:
                    return "Life support margin " + Days(c.Value1, _a) + " d over the " + Days(c.Value2, _b) + " d target (" + first + " first)";
                case SystemsCheckKind.GenerationShort:
                    _format.RatedPower(c.Value1, _a);
                    _format.RatedPower(c.Value2, _b);
                    return "Solar wings give " + _a.Text + " kW; orbits at " + Body(model) + " need " + _b.Text + " kW - battery drains";
                case SystemsCheckKind.NoGeneration:
                    _format.EnduranceTime(c.Value1, _a);
                    return "No solar wings - the battery lasts " + _a.Text + "; the target takes " + Days(c.Value2 / 86400.0, _b) + " d";
                case SystemsCheckKind.ShadowExceedsBattery:
                    _format.EnduranceTime(a.LongestShadow, _a);
                    _format.Energy(c.Value1, _b);
                    _format.Energy(c.Value2, _c);
                    return "Longest shadow (" + model.Body + ", " + _a.Text + ") needs " + _b.Text + " kWh - battery holds " + _c.Text + " kWh";
                case SystemsCheckKind.StowedToTliLow:
                    _format.Percent(c.Value1, _a);
                    _format.Percent(model.Power.Floor, _b);
                    return "On battery to TLI: lowest " + _a.Text + "% - the bus fails at " + _b.Text + "%";
                case SystemsCheckKind.CapsuleShortOfRecovery:
                    _format.EnduranceTime(t.RecoveryWait, _a);
                    _format.EnduranceTime(t.SeparationLead, _b);
                    return "Capsule power ends inside the " + _a.Text + " recovery wait (separated at EI \u2212 " + _b.Text + ")";
                case SystemsCheckKind.ThrustersWithoutPropellant:
                    return (row.Stage.Length > 0 ? row.Stage : "Capsule") + " thrusters have no MMH/NTO - no attitude control on it";
                case SystemsCheckKind.SurfaceStayShort:
                    _format.EnduranceTime(c.Value1, _a);
                    _format.EnduranceTime(c.Value2, _b);
                    return "Battery lasts " + _a.Text + " on the worst landed heading - the stay is " + _b.Text;
                case SystemsCheckKind.CrewedNoTransceiver:
                    return "No transceiver - no ground contact; the crew flies on";
                case SystemsCheckKind.UncrewedNoLink:
                    return "No antenna reaches " + Body(model) + " - the vehicle cannot be commanded there";
                default:
                    return c.Kind.ToString();
            }
        }

        string Days(double days, FormattedValue into)
        {
            _format.EnduranceDays(days, into);
            return into.Text;
        }

        static string Body(ISystemsHallModel model) => model.Body.Length > 0 ? "the " + model.Body : "the target";

        static void Add(List<string> lines, List<string> tips, string line, string tip)
        {
            lines.Add(line);
            tips.Add(tip);
        }
    }
}

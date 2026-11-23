using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Mission;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The mission summary's words (UX return-and-entry §10.4, gate B9, S13): the title from the table of endings, the route and times,
    /// the leg table (PLANNED with <c>est.</c> for a program's prediction, FLOWN, Δ, STAGE; one <c>m/s</c>), the total with the margin, and
    /// the MOON / ENTRY / EARTH lines — every number Core's, a missing one <c>—</c>, never 0. Sentence case; tabular columns in the mono font.
    /// </summary>
    public sealed class MissionSummaryText
    {
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        const double G0 = Spatium.Core.Math.PhysicalConstants.StandardGravity;

        /// <summary>The table of endings' titles (one row per <see cref="MissionEnding"/>; the lost panel words its own).</summary>
        static readonly Dictionary<MissionEnding, string> Titles = new Dictionary<MissionEnding, string>
        {
            { MissionEnding.InFlight, "MISSION" },
            { MissionEnding.CompleteAtSea, "MISSION COMPLETE" },
            { MissionEnding.CompleteOnLand, "MISSION COMPLETE" },
            { MissionEnding.EndedCrewLimit, "MISSION ENDED - CREW LIMIT EXCEEDED" },
            { MissionEnding.EndedVehicleLost, "MISSION ENDED - VEHICLE LOST" },
        };

        /// <summary>The legs' names, sentence case (the leg ids are Core's, <c>MissionTargetCatalog</c> and the leg rules).</summary>
        static readonly Dictionary<string, string> LegNames = new Dictionary<string, string>
        {
            { "ascent", "Ascent to orbit" },
            { "tli", "TLI" },
            { "mcc_out", "Mid-course (out)" },
            { "loi", "Lunar orbit insertion" },
            { "deorbit", "Deorbit" },
            { "descent", "Powered descent" },
            { "lunar_ascent", "Lunar ascent" },
            { "circularise", "Circularise" },
            { "tei", "TEI" },
            { "mcc_return", "Mid-course (return)" },
        };

        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue();
        readonly MissionSummaryRow[] _rows = new MissionSummaryRow[24];

        public MissionSummaryText(IUnitFormatter format)
        {
            _format = format;
        }

        MissionSystemsText _systemsText;

        MissionSystemsText _systems => _systemsText ?? (_systemsText = new MissionSystemsText(_format));

        public string Title(MissionEnding ending) => Titles.TryGetValue(ending, out string title) ? title : "MISSION";

        /// <summary><c>LV-9 · capsule, 2 crew</c> (the crew is implied, ADR-0017).</summary>
        public string Subtitle(string vehicle, int crew) => crew > 0 ? vehicle + " · capsule, " + crew + " crew" : vehicle;

        public string Body(IMissionSummaryModel model, Func<BodyId, string> bodyName) => Body(model, bodyName, null);

        /// <summary>As <see cref="Body(IMissionSummaryModel, Func{BodyId, string})"/>, with the living vehicle's lines after EARTH (UX living-vehicle §10).</summary>
        public string Body(IMissionSummaryModel model, Func<BodyId, string> bodyName, IMissionSystemsSummary systems)
        {
            MissionRecord record = model.Record;
            var text = new StringBuilder(1024);
            if (model.Ending == MissionEnding.EndedCrewLimit)
            {
                CrewLoadReadout crew = model.Crew;
                text.Append("Crew limit exceeded - ").Append(EntryText.G(crew.LastExceedancePeak)).Append(" g for ")
                    .Append(Math.Round(crew.LastExceedanceDuration).ToString("0", Invariant)).Append("s (limit ")
                    .Append(Whole(crew.Limit.Acceleration / G0)).Append(" g) - the mission ends; the capsule came down whole\n");
            }

            Route(text, record, bodyName);
            Legs(text, model);
            Moon(text, record, bodyName);
            Entry(text, record, model);
            Earth(text, record, model.Ending, bodyName);
            if (systems != null)
            {
                _systems.Append(text, systems, record.TryGetFirst(MissionEventKind.Splashdown, out _));
            }

            return text.ToString();
        }

        void Route(StringBuilder text, MissionRecord record, Func<BodyId, string> bodyName)
        {
            BodyId last = BodyId.None;
            bool any = false;
            foreach (MissionEvent e in record.Events)
            {
                if (e.Body.IsNone || e.Body == last || e.Kind == MissionEventKind.VehicleLost)
                {
                    continue;
                }

                text.Append(any ? " → " : string.Empty).Append(bodyName(e.Body));
                last = e.Body;
                any = true;
            }

            double end = double.IsNaN(record.EndTime) ? double.NaN : record.EndTime;
            _format.Utc(record.LaunchTime, _a);
            text.Append(any ? "   " : string.Empty).Append(_a.Text).Append(Unit(_a));
            _format.Utc(end, _b);
            text.Append(" → ").Append(_b.Text).Append(Unit(_b));
            _format.TimeTo(end - record.LaunchTime, _a);
            text.Append("   ").Append(_a.Text).Append('\n');
        }

        void Legs(StringBuilder text, IMissionSummaryModel model)
        {
            int count = model.Rows(_rows);
            if (count == 0)
            {
                return;
            }

            text.Append('\n').Append("LEG".PadRight(24)).Append("PLANNED".PadLeft(12)).Append("FLOWN".PadLeft(10)).Append("Δ".PadLeft(8)).Append("   STAGE\n");
            for (int i = 0; i < count; i++)
            {
                MissionSummaryRow row = _rows[i];
                string name = LegNames.TryGetValue(row.LegId, out string known) ? known : row.LegId;
                text.Append(name.PadRight(24)).Append(Planned(row.Planned, row.Kind == PlannedKind.Estimate).PadLeft(12))
                    .Append(Number(row.Used).PadLeft(10)).Append(Signed(row.Difference).PadLeft(8)).Append("   ")
                    .Append(string.Join(", ", row.Stages)).Append('\n');
            }

            MissionSummaryTotals totals = model.Totals;
            MissionRecord record = model.Record;
            text.Append("TOTAL".PadRight(24)).Append(Planned(totals.Planned, totals.Estimated).PadLeft(12)).Append(Number(totals.Used).PadLeft(10))
                .Append(" m/s");
            if (!double.IsNaN(record.LaunchDeltaV))
            {
                text.Append("   of ").Append(Number(record.LaunchDeltaV));
                if (!double.IsNaN(record.DeltaVLeft))
                {
                    text.Append(" · ").Append(Number(record.DeltaVLeft)).Append(" m/s left unused");
                }
            }

            text.Append('\n');
        }

        void Moon(StringBuilder text, MissionRecord record, Func<BodyId, string> bodyName)
        {
            if (!record.TryGetFirst(MissionEventKind.Landing, out MissionEvent landing))
            {
                return;
            }

            text.Append('\n').Append(bodyName(landing.Body).ToUpperInvariant().PadRight(7))
                .Append(EntryText.Position(landing.Latitude * MathD.RadiansToDegrees, landing.Longitude * MathD.RadiansToDegrees));
            if (!double.IsNaN(landing.Value3))
            {
                _format.Distance(landing.Value3, _a);
                text.Append(" · ").Append(AlertText.WithUnit(_a)).Append(" from the site");
            }

            if (record.TryGetFirst(MissionEventKind.SurfaceLiftOff, out MissionEvent liftOff))
            {
                _format.TimeTo(liftOff.Value1, _a);
                text.Append(" · ").Append(_a.Text).Append(" on the surface");
            }

            if (!double.IsNaN(record.LandingSunElevation))
            {
                text.Append(" · Sun ").Append(Whole(record.LandingSunElevation * MathD.RadiansToDegrees)).Append(" deg");
            }
        }

        void Entry(StringBuilder text, MissionRecord record, IMissionSummaryModel model)
        {
            bool interfaced = record.TryGetFirst(MissionEventKind.EntryInterface, out MissionEvent ei);
            bool down = record.TryGetFirst(MissionEventKind.Splashdown, out MissionEvent splash);
            if (!interfaced && !down)
            {
                return;
            }

            // S13: a missing number reads —, never 0.00.
            _format.FlightPathAngle(interfaced ? ei.Value2 : double.NaN, _a);
            text.Append("\nENTRY  ").Append(AlertText.WithUnit(_a)).Append(" at EI");
            EntryCorridor corridor = model.Corridor;
            if (corridor != null && corridor.Exists)
            {
                text.Append(" (corridor ").Append(Tenths(corridor.ShallowLimit * MathD.RadiansToDegrees)).Append(" … ")
                    .Append(Tenths(corridor.SteepLimit * MathD.RadiansToDegrees)).Append(')');
            }

            if (down)
            {
                text.Append(" · peak ").Append(EntryText.G(splash.Value2)).Append(" g");
                if (!double.IsInfinity(model.CrewLimit) && !double.IsNaN(model.CrewLimit))
                {
                    text.Append(" (limit ").Append(Whole(model.CrewLimit / G0)).Append(')');
                }

                _format.HeatFlux(splash.Value3, _b);
                text.Append(" · ").Append(AlertText.WithUnit(_b));
            }

            if (!double.IsNaN(model.AblatorInitial) && model.AblatorInitial > 0)
            {
                text.Append(" · shield ").Append(Whole(model.Ablator)).Append('/').Append(Whole(model.AblatorInitial)).Append(" kg");
            }
        }

        void Earth(StringBuilder text, MissionRecord record, MissionEnding ending, Func<BodyId, string> bodyName)
        {
            if (!record.TryGetFirst(MissionEventKind.Splashdown, out MissionEvent splash))
            {
                return;
            }

            string where = EntryText.Position(splash.Latitude * MathD.RadiansToDegrees, splash.Longitude * MathD.RadiansToDegrees);
            _format.Speed(splash.Value1, _a);
            text.Append('\n').Append(bodyName(splash.Body).ToUpperInvariant().PadRight(7));
            if (splash.Surface != SurfaceKind.Water)
            {
                // S13: the land ending names itself and its limit.
                text.Append("Landed on land ").Append(AlertText.WithUnit(_a)).Append(" at ").Append(where).Append(Limit(splash.Value1, record.SplashLimit));
                return;
            }

            text.Append(where).Append(", ocean · ").Append(AlertText.WithUnit(_a));
            if (!double.IsNaN(record.SplashLimit))
            {
                text.Append(" (limit ").Append(Whole(record.SplashLimit)).Append(')');
            }
        }

        static string Limit(double speed, double limit) =>
            double.IsNaN(limit) ? string.Empty
            : speed <= limit ? " - within the " + Whole(limit) + " m/s capsule limit"
            : " - above the " + Whole(limit) + " m/s capsule limit";

        string Planned(double value, bool estimate) => double.IsNaN(value) ? FormattedValue.Unknown : Number(value) + (estimate ? " est." : "     ");

        static string Unit(FormattedValue value) => value.Unit.Length > 0 ? " " + value.Unit : string.Empty;

        /// <summary>A whole Δv, thin-grouped (<c>8 926</c>); — for a missing one.</summary>
        string Number(double value)
        {
            // Gate B9: a leg under 1 m/s (the return corrections, 0.1) keeps a decimal — never `0 / 0` for a leg that was flown.
            if (Math.Abs(value) < 0.95 && value != 0)
            {
                return Tenths(value);
            }

            _format.DeltaV(value, _b);
            return _b.Text;
        }

        static string Signed(double value) =>
            double.IsNaN(value) ? FormattedValue.Unknown : Math.Round(value) == 0 ? "0" : (value > 0 ? "+" : "−") + Math.Abs(Math.Round(value)).ToString("#,0", Invariant).Replace(",", " ");

        static string Whole(double value) => double.IsNaN(value) || double.IsInfinity(value) ? FormattedValue.Unknown : Math.Round(value).ToString("0", Invariant);

        static string Tenths(double value) => (value < 0 ? "−" : string.Empty) + Math.Abs(value).ToString("0.0", Invariant);
    }
}

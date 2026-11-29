using System.Globalization;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The company screens' words (year-one UX §9; S8 T3), the one table: the Board's labels, a job's rows and fit line, a Manifest row,
    /// a stop, a proof under way, the questions' answers and the placeholders. The glossary's words — speed to spare, fuel reserve, nose
    /// cover, tilt — and its number forms (<c>$21.8 M</c>, <c>1.15 t</c>, <c>260 m/s</c>, <c>2 Jul</c>): the company's units are
    /// formatted here, their one home (the flight formatter has no money and no calendar days).
    /// </summary>
    public static class BoardText
    {
        public const string TitleNewCompany = "NEW COMPANY";
        public const string TitleContinue = "CONTINUE";
        public static string TitleContinueOf(string company) => TitleContinue + "  " + company;

        public const string Cash = "CASH", Net = "NET", Rockets = "ROCKETS", Pad = "PAD";
        public const string TabBoard = "Board  B", TabDesign = "Design  D", TabRecord = "Record  R", TabMenu = "Menu  Esc";
        public const string Manifest = "MANIFEST · NEXT FLIGHTS", Jobs = "JOBS", Questions = "A QUESTION FOR YOU", NewsWire = "NEWS WIRE", Next = "NEXT";
        public const string TakeTheJob = "Take the job", Decline = "Decline", GoForLaunch = "Go for launch", Run = "Run  Enter";
        public const string Signed = "SIGNED", FirstFlight = "FIRST FLIGHT", RouteFlight = "route flight", BeingProven = "BEING PROVEN", Held = "held";
        public const string NoFlights = "Nothing is on the Manifest. A signed job goes on the first rocket that can carry it.";
        public const string NoJobs = "No open jobs.";
        public const string NoNews = "—";
        public const string RunHint = "Nothing needs you today. Press Enter to let time run. It stops when something needs you.";
        public const string HaltHint = "Enter to go on";
        public const string FlightResult = "THE FLIGHT";
        public const string YearOverHint = "The year is over. Press R for the Record.";
        public const string FlightWaitsForGo = "waits for your go";
        public const string RunningToNextStop = "Enter to run";

        public static string Money(double millions) =>
            (millions < 0 ? "−$" : "$") + System.Math.Abs(millions).ToString("0.0", CultureInfo.InvariantCulture) + " M";

        public static string SignedMoney(double millions) => (millions < 0 ? "−$" : "+$") + System.Math.Abs(millions).ToString("0.0", CultureInfo.InvariantCulture) + " M";

        public static string NetAMonth(double millions) => SignedMoney(millions) + " a month";

        public static string Tonnes(double kilograms) => (kilograms / 1000.0).ToString(kilograms >= 9995 ? "0.0" : "0.00", CultureInfo.InvariantCulture) + " t";

        public static string Speed(double metresPerSecond) => System.Math.Round(System.Math.Abs(metresPerSecond)).ToString("0", CultureInfo.InvariantCulture) + " m/s";

        public static string Days(int days) => days.ToString(CultureInfo.InvariantCulture) + " d";

        /// <summary><c>2 Jul</c>.</summary>
        public static string Date(ICompanyCalendar calendar, int dayOfYear)
        {
            calendar.ToDate(dayOfYear, out int month, out int day);
            return day.ToString(CultureInfo.InvariantCulture) + " " + calendar.ShortMonthName(month);
        }

        /// <summary><c>2031-07-02</c> (the top bar, in mono).</summary>
        public static string IsoDate(ICompanyCalendar calendar, int dayOfYear)
        {
            calendar.ToDate(dayOfYear, out int month, out int day);
            return calendar.Year.ToString("0000", CultureInfo.InvariantCulture) + "-" + (month + 1).ToString("00", CultureInfo.InvariantCulture) + "-" +
                   day.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string RocketsLine(FactoryAndPadView factory, ICompanyCalendar calendar) =>
            factory.RocketsReady.ToString(CultureInfo.InvariantCulture) + " ready · next " + Date(calendar, factory.NextReadyDay);

        public static string PadLine(FactoryAndPadView factory, ICompanyCalendar calendar, int today) =>
            factory.PadFreeFromDay <= today ? "free" : "busy until " + Date(calendar, factory.PadFreeFromDay) +
                                                       (string.IsNullOrEmpty(factory.PadBusyReason) ? string.Empty : " (" + factory.PadBusyReason + ")");

        // ---- Stops ---------------------------------------------------------------------------------------------------------------

        public static string HaltTitle(ICompanyCalendar calendar, int dayOfYear, int events) =>
            Date(calendar, dayOfYear) + " " + calendar.Year.ToString(CultureInfo.InvariantCulture) + " · " +
            (events == 1 ? "one thing needs you" : events.ToString(CultureInfo.InvariantCulture) + " things need you");

        public static string NextLine(ICompanyCalendar calendar, TimelineMarker marker, int today, string rivalShortName) =>
            (marker.Owner == Party.Rival ? rivalShortName + ": " : string.Empty) + marker.Label + " · " + Date(calendar, marker.Day) + " · in " + Days(System.Math.Max(0, marker.Day - today)) + " · " + RunningToNextStop;

        // ---- Jobs ----------------------------------------------------------------------------------------------------------------

        public static string JobHeading(JobView job) => job.DestinationName + " · " + job.Difficulty;

        public static string JobCustomer(JobView job) => job.Customer + " · " + job.What;

        public static string JobPayload(JobView job) => "Payload " + Tonnes(job.PayloadKg) + " to " + job.DestinationName.ToLowerInvariant();

        public static string JobTerms(JobView job, ICompanyCalendar calendar) =>
            "Pays " + Money(job.PayM) + " · Fly by " + Date(calendar, job.DeadlineDay) + " " + calendar.Year.ToString(CultureInfo.InvariantCulture);

        /// <summary>The rival's bid date on an open job; empty when it will not bid.</summary>
        public static string RivalBid(JobView job, string rivalShortName, int today) =>
            job.RivalBidDay < 0 ? string.Empty : rivalShortName + " bids in " + Days(System.Math.Max(0, job.RivalBidDay - today));

        public static string SignedOn(JobView job) => string.IsNullOrEmpty(job.ManifestEntryId) ? "not on a flight yet" : "on a flight";

        /// <summary>The fit line (UX §3): the state in a word, then m/s first and tonnes second; <c>est.</c> until the design is proven.</summary>
        public static string Fit(FitReadout fit)
        {
            string basis = fit.Basis == PerformanceBasis.Proven ? string.Empty : " · est.";
            switch (fit.State)
            {
                case FitState.Fits:
                    return "Fits · " + Speed(fit.SpeedToSpareMs) + " to spare" + (fit.SpareKg > 0 ? " · room for " + Tonnes(fit.SpareKg) + " more" : string.Empty) + basis;
                case FitState.Marginal:
                    return "Marginal · " + Speed(fit.SpeedToSpareMs) + " to spare · " + OneIn(fit.ShortfallChance) + " of falling short" + basis;
                case FitState.WillNotFit:
                    return "Cannot carry · needs another nose cover (" + fit.NeededFairingId + ")";
                default:
                    return "Cannot reach · " + Speed(fit.SpeedToSpareMs) + " short" + basis;
            }
        }

        static string OneIn(double chance) =>
            chance <= 0 ? "little chance" : "a 1 in " + System.Math.Max(1, (int)System.Math.Round(1 / chance)).ToString(CultureInfo.InvariantCulture) + " chance";

        // ---- Manifest ------------------------------------------------------------------------------------------------------------

        public static string ManifestRow(ManifestRowView row, ICompanyCalendar calendar, string destinationName) =>
            row.Position.ToString(CultureInfo.InvariantCulture) + "  " + row.DesignName + " B" + row.Block.ToString(CultureInfo.InvariantCulture) + " · " +
            Date(calendar, row.EstimatedDay) + " · " + destinationName + " · " + Tonnes(row.PayloadKg);

        /// <summary>A proof under way for a first flight: rehearsals flown of those planned, and the best so far in the glossary's words.</summary>
        public static string Proving(ProofActivity activity) =>
            BeingProven + " · rehearsal " + activity.Flights.ToString(CultureInfo.InvariantCulture) + " of " + activity.Planned.ToString(CultureInfo.InvariantCulture) +
            (double.IsNaN(activity.BestReserveMs) ? " · none has reached orbit yet" : " · best so far " + Speed(activity.BestReserveMs) + " to spare");

        /// <summary>The Board's proof line: which design and where, then <see cref="Proving"/>.</summary>
        public static string ProofLine(ProofActivity activity, string designName, string destinationName) =>
            "Proving " + designName + " to " + destinationName.ToLowerInvariant() + " in the simulation · " + Proving(activity).Substring(BeingProven.Length + 3);

        // ---- Questions -----------------------------------------------------------------------------------------------------------

        public static string Question(QuestionView question, ICompanyCalendar calendar, string engineName, string jobName)
        {
            switch (question.Kind)
            {
                case QuestionKind.ExpediteInvestigation:
                    return engineName + " is grounded while the failure is investigated. Expedite for " + Money(question.ExpediteCostM) + " and it is back on " +
                           Date(calendar, question.BackIfExpeditedDay) + "; at the normal pace, " + Date(calendar, question.BackAtNormalPaceDay) + ".";
                default:
                    return "The rival has cut its prices and " + jobName + "'s customer asks you to match: " + Money(question.MatchedPayM) + ", or keep the price by flying by " +
                           Date(calendar, question.PromisedDeadlineDay) + ", or let it go for the " + Money(question.BreakFeeM) + " break fee.";
            }
        }

        /// <summary>The one table from an answer to its button.</summary>
        public static string Answer(QuestionAnswer answer)
        {
            switch (answer)
            {
                case QuestionAnswer.Expedite: return "Expedite the investigation";
                case QuestionAnswer.NormalPace: return "Normal pace";
                case QuestionAnswer.MatchPrice: return "Match the price";
                case QuestionAnswer.PromiseEarlier: return "Promise it earlier";
                default: return "Let it go";
            }
        }

        // ---- News and placeholders -----------------------------------------------------------------------------------------------

        /// <summary>The one table from a sender to its tag.</summary>
        public static string Sender(NewsSender sender, string rivalShortName)
        {
            switch (sender)
            {
                case NewsSender.You: return "YOU";
                case NewsSender.Rival: return rivalShortName.ToUpperInvariant();
                default: return "MARKET";
            }
        }

        public static string News(NewsView item, ICompanyCalendar calendar, string rivalShortName) =>
            Date(calendar, item.Day) + "  " + Sender(item.Sender, rivalShortName) + "  " + item.Text;

        /// <summary>The one table from a screen that is not built yet to its placeholder's title.</summary>
        public static string PlaceholderTitle(CompanyScreen screen)
        {
            switch (screen)
            {
                case CompanyScreen.Design: return "DESIGN DESK";
                case CompanyScreen.Watch: return "WATCH";
                default: return "THE RECORD";
            }
        }

        public const string PlaceholderBody = "This screen is not built yet. Press B or Esc to go back to the Board.";

        public static string RecordBody(YearSummary summary, CompanyOutcome outcome) =>
            (outcome == CompanyOutcome.Running ? "The year so far: " : outcome == CompanyOutcome.Bankrupt ? "The company ran out of money. " : "The year is over. ") +
            summary.Flights.ToString(CultureInfo.InvariantCulture) + " flights · " + summary.Lost.ToString(CultureInfo.InvariantCulture) + " lost · cash " +
            Money(summary.StartCashM) + " to " + Money(summary.CashM) + " · " + summary.JobsWon.Count.ToString(CultureInfo.InvariantCulture) + " jobs delivered, " +
            summary.JobsToRival.Count.ToString(CultureInfo.InvariantCulture) + " to the rival.";
    }
}

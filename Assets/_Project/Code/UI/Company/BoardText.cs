using System.Collections.Generic;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Proving;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Board's words (year-one UX §9; S8 T3, T4), the one table: its labels, the fit line, a stop, a run of time, a proof under way,
    /// the questions' answers, the wire, the notifications and the map's names and card, in the glossary's words — speed to spare, tilt.
    /// Every number in them is formatted by <see cref="ICompanyFormatter"/> (<c>$21.8 M</c>, <c>1.15 t</c>, <c>260 m/s</c>, <c>2 Jul</c>),
    /// which the design desk's words share.
    /// </summary>
    public static class BoardText
    {
        public const string TitleNewCompany = "NEW COMPANY";
        public const string TitleContinue = "CONTINUE";
        public static string TitleContinueOf(string company) => TitleContinue + "  " + company;

        public const string Cash = "CASH", Net = "NET", Rockets = "ROCKETS", Pad = "PAD";
        public const string TabBoard = "Board  B", TabJobs = "Jobs  J", TabDesign = "Design  D", TabRecord = "Record  R", TabMenu = "Menu  Esc";
        public const string Questions = "A QUESTION FOR YOU", NewsWire = "NEWS WIRE", Next = "NEXT", Now = "NOW";
        public const string NextFlights = "NEXT FLIGHTS", OpenJobsButton = "Open jobs  J";
        public const string GoForLaunch = "Go for launch", Run = "Run  Enter", StopRun = "Stop  Space";
        public const string Signed = "SIGNED", FirstFlight = "FIRST FLIGHT", RouteFlight = "route flight", BeingProven = "BEING PROVEN", Held = "held";
        public const string NoFlights = "Nothing is on the Manifest. A signed job goes on the first rocket that can carry it.";
        public const string NoNews = "—";
        public const string RunHint = "Nothing needs you today. Press Enter to let time run. It stops when something needs you.";
        public const string HaltHint = "Enter to go on";
        public const string GoHint = "Enter: Go for launch · Space: not now";
        public const string GoForLaunchEnter = "Go for launch  Enter";
        public const string ShowMeTheJobs = "Show me the jobs  J";
        public const string YearOverHint = "The year is over. Press Enter for the Record.";
        public const string YearOver = "The year is over", TheRecord = "The Record  Enter";
        public const string FlightWaitsForGo = "waits for your go";
        public const string RunningToNextStop = "Enter to run";
        public const string TimeRunning = "Time is running. It stops when something needs you — or press Space.";
        public const string LegendYours = "Yours", LegendScale = "Orbits at true size around a true-size Earth. Markers are not to scale.";
        public const string Yours = "YOURS", Orbit = "Orbit", Earns = "Earns", Launched = "Launched", What = "What";
        public const string YourSatellite = "Your own satellite", CustomersPayload = "A customer's payload, delivered", SpentStage = "A spent upper stage";

        public static string NewsPanel(ICompanyFormatter f, int items) => NewsWire + " · THE LAST " + f.Count(items);

        public static string OpenJobsTitle(ICompanyFormatter f, int open) => "OPEN JOBS · " + f.Count(open);

        public static string NetAMonth(ICompanyFormatter f, double millions) => f.SignedMoney(millions) + " a month";

        public static string RocketsLine(ICompanyFormatter f, FactoryAndPadView factory) =>
            f.Count(factory.RocketsReady) + " ready · next " + f.Date(factory.NextReadyDay);

        public static string PadLine(ICompanyFormatter f, FactoryAndPadView factory, int today) =>
            factory.PadFreeFromDay <= today ? "free" : "busy until " + f.Date(factory.PadFreeFromDay) +
                                                       (string.IsNullOrEmpty(factory.PadBusyReason) ? string.Empty : " (" + factory.PadBusyReason + ")");

        // ---- Stops ---------------------------------------------------------------------------------------------------------------

        /// <summary>A stop's head: today's date (UX gate, must-fix 2: never a date still to come) and how much waits.</summary>
        public static string HaltTitle(ICompanyFormatter f, int today, int events) =>
            f.DateWithYear(today) + " · " + (events == 1 ? "one thing needs you" : f.Count(events) + " things need you");

        /// <summary>A stop's line: the event in the model's words, with its own date in the sentence when that is not today.</summary>
        public static string HaltLine(ICompanyFormatter f, CompanyEvent e, int today) =>
            e.DayOfYear == today ? e.Text : (e.DayOfYear > today ? "On " : "") + f.Date(e.DayOfYear) + ": " + e.Text;

        /// <summary>Under a first flight that waits for its go: a job it carries and that job's fit line, the card's own words.</summary>
        public static string GoFit(ICompanyFormatter f, string jobName, FitReadout fit) => jobName + " · " + Fit(f, fit);

        /// <summary>Under a first flight that waits for its go: the plan's own odds on the day, each as "1 in n"; empty when the plan has none.</summary>
        public static string GoOdds(ICompanyFormatter f, FlightPlan plan)
        {
            var odds = new System.Text.StringBuilder();
            void Add(double chance, string what)
            {
                if (chance > 0)
                {
                    odds.Append(odds.Length > 0 ? " · " : "The odds on the day: ").Append(OneIn(f, chance)).Append(' ').Append(what);
                }
            }

            Add(plan.FirstTimeChance, "that something flying for the first time fails");
            Add(plan.RoutineChance, "that a proven part fails");
            Add(plan.ShortfallChance, "of falling short of the orbit");
            return odds.ToString();
        }

        // ---- The opening cue (UX §1.2, cue 1) ------------------------------------------------------------------------------------

        public static string CueWho(string chiefEngineer) => chiefEngineer.ToUpperInvariant() + " · CHIEF ENGINEER";

        /// <summary>The line that teaches the factory, with the factory's own rate and next date.</summary>
        public static string FactoryCue(ICompanyFormatter f, string designName, FactoryAndPadView factory)
        {
            int months = System.Math.Max(1, (int)System.Math.Round(1.0 / System.Math.Max(1e-9, factory.RocketsPerMonth)));
            return "\"Our factory builds the rockets — a new " + designName + " about every " + (months == 1 ? "month" : f.Count(months) + " months") +
                   ", without being asked. You design them and choose what they fly. The next one is ready on " + f.Date(factory.NextReadyDay) + ".\"";
        }

        /// <summary>Who the rival is, once (UX gate, must-fix 2).</summary>
        public static string RivalCue(string rivalShortName) =>
            rivalShortName + " is a rival. If nobody has signed a job by its bid date, " + rivalShortName + " takes it.";

        public static string NextLine(ICompanyFormatter f, TimelineMarker marker, int today, string rivalShortName) =>
            MarkerName(marker, rivalShortName) + " · " + f.Date(marker.Day) + " · in " + f.Days(System.Math.Max(0, marker.Day - today)) + " · " + RunningToNextStop;

        /// <summary>A marker's words with whose it is: a flight of the rival's is named by what it carries, so the rival's name leads it (its bids name it already).</summary>
        public static string MarkerName(TimelineMarker marker, string rivalShortName) =>
            (marker.Kind == TimelineMarkerKind.RivalFlight ? rivalShortName + ": " : string.Empty) + marker.Label;

        // ---- Time running --------------------------------------------------------------------------------------------------------

        /// <summary>The calendar chip while time runs (UX §2.6): what it is running to, when that is known, and how to stop it.</summary>
        public static string RunningTo(ICompanyFormatter f, TimelineMarker next, string rivalShortName) =>
            (next == null ? "Time is running" : "Running to: " + MarkerName(next, rivalShortName) + " · " + f.Date(next.Day)) +
            " — Space to stop";

        // ---- The map ---------------------------------------------------------------------------------------------------------------

        /// <summary>What an orbital record is called on the map and its card: a satellite by its own name or its jobs', a stage by its rocket and flight.</summary>
        public static string AssetName(ICompanyFormatter f, MapAsset asset)
        {
            string flight = "flight " + f.Count(asset.FlightNumber);
            if (asset.Kind == MapAssetKind.UpperStage)
            {
                return asset.DesignName + " upper stage · " + flight;
            }

            return asset.OwnName.Length > 0 ? asset.OwnName : asset.JobNames.Count > 0 ? string.Join(" + ", asset.JobNames) : "Payload of " + flight;
        }

        /// <summary>The one table from what a record is to the card's line about it.</summary>
        public static string AssetKind(MapAsset asset) =>
            asset.Kind == MapAssetKind.UpperStage ? SpentStage : asset.OwnName.Length > 0 ? YourSatellite : CustomersPayload;

        public static string AssetLaunched(ICompanyFormatter f, MapAsset asset) =>
            asset.DesignName + " B" + f.Count(asset.Block) + " · flight " + f.Count(asset.FlightNumber);

        public static string AssetEarns(ICompanyFormatter f, MapAsset asset) => NetAMonth(f, asset.IncomeMPerMonth);

        /// <summary>The rival's payloads in orbit, counted by destination (the model has no orbit for them: they are listed, not drawn); empty for none.</summary>
        public static string RivalAssets(ICompanyFormatter f, string rivalShortName, IReadOnlyList<MapRivalGroup> groups, System.Func<string, string> destinationName)
        {
            if (groups.Count == 0)
            {
                return string.Empty;
            }

            var text = new System.Text.StringBuilder(rivalShortName);
            for (int i = 0; i < groups.Count; i++)
            {
                text.Append(" · ").Append(f.Count(groups[i].Count)).Append(" in ").Append(destinationName(groups[i].DestinationId).ToLowerInvariant());
            }

            return text.Append(" · not tracked on this map").ToString();
        }

        // ---- Notifications -------------------------------------------------------------------------------------------------------

        public static string NoticeWho(ICompanyFormatter f, NoticeView notice, string company, string rival) =>
            (notice.From == Party.Rival ? rival : company).ToUpperInvariant() + " · " + f.Date(notice.Day);

        // ---- Jobs ----------------------------------------------------------------------------------------------------------------

        public static string JobHeading(JobView job) => job.DestinationName + " · " + job.Difficulty;

        /// <summary>The rival's bid date on an open job; empty when it will not bid.</summary>
        public static string RivalBid(ICompanyFormatter f, JobView job, string rivalShortName, int today) =>
            job.RivalBidDay < 0 ? string.Empty : rivalShortName + " bids in " + f.Days(System.Math.Max(0, job.RivalBidDay - today));

        /// <summary>An open job on the Board's short list.</summary>
        public static string OpenJobLine(ICompanyFormatter f, JobView job, string rivalShortName, int today)
        {
            string bid = RivalBid(f, job, rivalShortName, today);
            return job.Title + " · " + job.DestinationName.ToLowerInvariant() + " · " + f.Money(job.PayM) + (bid.Length > 0 ? " · " + bid : string.Empty);
        }

        /// <summary>The fit line (UX §3): the state in a word, then m/s first and tonnes second; <c>est.</c> until the design is proven.</summary>
        public static string Fit(ICompanyFormatter f, FitReadout fit)
        {
            string basis = fit.Basis == PerformanceBasis.Proven ? string.Empty : " · est.";
            switch (fit.State)
            {
                case FitState.Fits:
                    return "Fits · " + f.Speed(fit.SpeedToSpareMs) + " to spare" + (fit.SpareKg > 0 ? " · room for " + f.Tonnes(fit.SpareKg) + " more" : string.Empty) + basis;
                case FitState.Marginal:
                    return "Marginal · " + f.Speed(fit.SpeedToSpareMs) + " to spare · " + OneIn(f, fit.ShortfallChance) + " of falling short" + basis;
                case FitState.WillNotFit:
                    return "Cannot carry · needs another nose cover (" + fit.NeededFairingId + ")";
                default:
                    return double.IsInfinity(fit.SpeedToSpareMs) ? "Cannot reach" + basis : "Cannot reach · " + f.Speed(fit.SpeedToSpareMs) + " short" + basis;
            }
        }

        /// <summary>The fit line's tone, beside its words above (✓ fits, ◆ marginal, ✕ anything short of the orbit or too wide for the nose cover).</summary>
        public static Tone FitTone(FitState state) => state == FitState.Fits ? Tone.Fits : state == FitState.Marginal ? Tone.Marginal : Tone.Short;

        static string OneIn(ICompanyFormatter f, double chance) =>
            chance <= 0 ? "little chance" : "a 1 in " + f.Count(System.Math.Max(1, (int)System.Math.Round(1 / chance))) + " chance";

        // ---- Manifest ------------------------------------------------------------------------------------------------------------

        public static string ManifestRow(ICompanyFormatter f, ManifestRowView row, string destinationName) =>
            f.Count(row.Position) + "  " + row.DesignName + " B" + f.Count(row.Block) + " · " + f.Date(row.EstimatedDay) + " · " + destinationName + " · " +
            f.Tonnes(row.PayloadKg);

        /// <summary>A Manifest row's status: a first flight waits for its go (or its proof, or says why not); a route flight flies itself unless held.</summary>
        public static string ManifestStatus(ICompanyFormatter f, ManifestRowView row, ProofActivity activity)
        {
            // A flight that has its go offered is proven already: a proof under way for the same rocket is a draft's on the desk.
            bool proving = !row.CanFlyNow && activity.Running && activity.DesignId == row.DesignId && activity.DestinationId == row.DestinationId;
            string why = row.Reasons.Count > 0 ? row.Reasons[0] : string.Empty;
            return row.FirstFlight
                ? FirstFlight + " · " + (proving ? Proving(f, activity) : row.CanFlyNow ? FlightWaitsForGo : why)
                : RouteFlight + (row.Hold == ManifestHold.Held ? " · " + Held : string.Empty) + (row.CanFlyNow || why.Length == 0 ? string.Empty : " · " + why);
        }

        /// <summary>A proof under way for a first flight: rehearsals flown of those planned, and the best so far in the glossary's words.</summary>
        public static string Proving(ICompanyFormatter f, ProofActivity activity) =>
            BeingProven + " · " + ProvingProgress(f, activity);

        /// <summary>Rehearsals flown of those planned, and the best so far (shared with the desk's progress line).</summary>
        public static string ProvingProgress(ICompanyFormatter f, ProofActivity activity) =>
            "rehearsal " + f.Count(activity.Flights) + " of " + f.Count(activity.Planned) +
            (double.IsNaN(activity.BestReserveMs) ? " · none has reached orbit yet" : " · best so far " + f.Speed(activity.BestReserveMs) + " to spare");

        /// <summary>The Board's proof line: which design and where, then <see cref="ProvingProgress"/>.</summary>
        public static string ProofLine(ICompanyFormatter f, ProofActivity activity, string designName, string destinationName) =>
            "Proving " + designName + " to " + destinationName.ToLowerInvariant() + " in the simulation · " + ProvingProgress(f, activity);

        // ---- Questions -----------------------------------------------------------------------------------------------------------

        public static string Question(ICompanyFormatter f, QuestionView question, string engineName, string jobName)
        {
            switch (question.Kind)
            {
                case QuestionKind.ExpediteInvestigation:
                    return engineName + " is grounded while the failure is investigated. Expedite for " + f.Money(question.ExpediteCostM) + " and it is back on " +
                           f.Date(question.BackIfExpeditedDay) + "; at the normal pace, " + f.Date(question.BackAtNormalPaceDay) + ".";
                default:
                    return "The rival has cut its prices and " + jobName + "'s customer asks you to match: " + f.Money(question.MatchedPayM) +
                           ", or keep the price by flying by " + f.Date(question.PromisedDeadlineDay) + ", or let it go for the " + f.Money(question.BreakFeeM) + " break fee.";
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

        public static string News(ICompanyFormatter f, NewsView item, string rivalShortName) =>
            f.Date(item.Day) + "  " + Sender(item.Sender, rivalShortName) + "  " + item.Text;

    }
}

using System.Collections.Generic;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Company.Reading
{
    // Read-only views for the screens (UX spec §14). Setters are internal: only the readers in this assembly fill them.
    // Days are days of the calendar year (0 = 1 January); money is M; mass is kg; speed is m/s.

    /// <summary>§14.1 — the company, the names table, cash, net a month, the date.</summary>
    public sealed class CompanyView
    {
        public string Name { get; internal set; }
        public string Colour { get; internal set; }
        public string Mark { get; internal set; }
        public string LaunchSite { get; internal set; }
        public double LaunchSiteLatitudeDeg { get; internal set; }
        public string ChiefEngineer { get; internal set; }
        public string Rival { get; internal set; }
        public string RivalShortName { get; internal set; }
        public string RivalFounder { get; internal set; }
        public double CashM { get; internal set; }

        /// <summary>Income a month from satellites now, minus fixed costs (what the top bar's "Net" shows).</summary>
        public double NetMPerMonth { get; internal set; }

        public double OverdraftFloorM { get; internal set; }
        public int Year { get; internal set; }
        public int Today { get; internal set; }
        public int YearStartDay { get; internal set; }
        public int YearEndDay { get; internal set; }
        public int Month { get; internal set; }
        public CompanyOutcome Outcome { get; internal set; }
    }

    /// <summary>§14.2–3 — the factory and the pad.</summary>
    public sealed class FactoryAndPadView
    {
        public int RocketsReady { get; internal set; }
        public double Progress { get; internal set; }
        public double RocketsPerMonth { get; internal set; }

        /// <summary>Estimated day the next rocket is finished (month ends are when the factory delivers).</summary>
        public int NextReadyDay { get; internal set; }

        /// <summary>Rockets are fitted to a design when they fly: a ready rocket is refitted for free on a block change.</summary>
        public bool ReadyRocketsRefittedOnBlockChange { get; internal set; }

        public double OvertimeCostM { get; internal set; }
        public double OvertimeBoost { get; internal set; }
        public bool OvertimeWorkedThisMonth { get; internal set; }
        public ShiftPattern Shift { get; internal set; }
        public double SecondShiftCostMPerMonth { get; internal set; }
        public double SecondShiftBoost { get; internal set; }
        public int PadSlotsPerMonth { get; internal set; }
        public int PadSlotsUsed { get; internal set; }

        /// <summary>The pad is free from this day (today when free).</summary>
        public int PadFreeFromDay { get; internal set; }

        public string PadBusyReason { get; internal set; }
        public int FirstFlightHoldsPadDays { get; internal set; }
        public int RouteFlightHoldsPadDays { get; internal set; }
    }

    /// <summary>§14.4 — a job card.</summary>
    public sealed class JobView
    {
        public string Id { get; internal set; }
        public string Title { get; internal set; }
        public string Customer { get; internal set; }
        public string What { get; internal set; }
        public string DestinationId { get; internal set; }
        public string DestinationName { get; internal set; }
        public string Difficulty { get; internal set; }
        public double PayloadKg { get; internal set; }
        public string FairingId { get; internal set; }
        public double PayM { get; internal set; }
        public int DeadlineDay { get; internal set; }

        /// <summary>The day the rival signs it if nobody has; -1 when it will not.</summary>
        public int RivalBidDay { get; internal set; }

        /// <summary>The rival's bid on this open job is within the warning the run stops for (UX spec §3: the card's amber line).</summary>
        public bool RivalBidNear { get; internal set; }

        /// <summary>When the rival has it, the day it flies; -1 otherwise.</summary>
        public int RivalFlyDay { get; internal set; }

        public JobStatus Status { get; internal set; }

        /// <summary>The player passed on it (it is still open to the rival's bid): off the open jobs' list.</summary>
        public bool Declined { get; internal set; }

        public bool IsPrize { get; internal set; }
        public bool Rideshare { get; internal set; }
        public string FollowOnOf { get; internal set; }
        public double PenaltyM { get; internal set; }
        public double BreakFeeM { get; internal set; }

        /// <summary>A lost payload is re-flown once at this fraction of the price; <see cref="ReflightUsed"/> when that has happened.</summary>
        public double ReflightPayFraction { get; internal set; }

        public bool ReflightUsed { get; internal set; }

        /// <summary>The Manifest flight it is on, or empty ("not on a flight yet").</summary>
        public string ManifestEntryId { get; internal set; }

        /// <summary>The day its flight is expected to fly (the Manifest row's own date); -1 when it is on no flight.</summary>
        public int FlightDay { get; internal set; }

        /// <summary>Its flight is planned for after the year's last month (<see cref="FlightDay"/> then stands at the last month's start).</summary>
        public bool FliesAfterTheYear { get; internal set; }

        /// <summary>Signed, and its flight is planned after <see cref="DeadlineDay"/>: unless the Manifest changes it is missed (the card's amber line).</summary>
        public bool FliesLate { get; internal set; }

        /// <summary>The fit on the first design, the one whose block the job card speaks of.</summary>
        public FitReadout Fit { get; internal set; }

        /// <summary>
        /// The most that design carries to the job's destination, kg (0 where it cannot reach): what the rocket has against what the job
        /// needs (<see cref="PayloadKg"/>). It rests on what the fit rests on (<see cref="FitReadout.Basis"/>).
        /// </summary>
        public double CarriesKg { get; internal set; }

        public string Blurb { get; internal set; }
    }

    /// <summary>§14.6 — a row of the Manifest.</summary>
    public sealed class ManifestRowView
    {
        public string EntryId { get; internal set; }
        public int Position { get; internal set; }
        public string DesignId { get; internal set; }
        public string DesignName { get; internal set; }
        public int Block { get; internal set; }
        public string DestinationId { get; internal set; }

        /// <summary>Today when it can fly now, else the estimated day its rocket is ready.</summary>
        public int EstimatedDay { get; internal set; }

        public IReadOnlyList<string> JobIds { get; internal set; }
        public int OwnSatellites { get; internal set; }
        public double MarketCargoKg { get; internal set; }
        public double PayloadKg { get; internal set; }
        public bool FirstFlight { get; internal set; }

        /// <summary>A route flight that is not held: it launches on its own when pad and rocket are ready.</summary>
        public bool LaunchesOnReady { get; internal set; }

        public ManifestHold Hold { get; internal set; }
        public SpareRoomUse SpareRoom { get; internal set; }
        public bool CanFlyNow { get; internal set; }
        public IReadOnlyList<string> Reasons { get; internal set; }
        public FlightPlan Plan { get; internal set; }

        /// <summary>It is planned for after the year's last month (<see cref="EstimatedDay"/> then stands at the last month's start).</summary>
        public bool FliesAfterTheYear { get; internal set; }

        /// <summary>It carries a signed job whose deadline falls before <see cref="EstimatedDay"/>: the row is amber and says both dates.</summary>
        public bool Late { get; internal set; }

        /// <summary>The job it would miss (the one due first); empty when not <see cref="Late"/>.</summary>
        public string LateJobId { get; internal set; }

        /// <summary>That job's deadline; -1 when not <see cref="Late"/>.</summary>
        public int LateDeadlineDay { get; internal set; }
    }

    /// <summary>§14.7 — one stage on the sheet.</summary>
    public sealed class StageView
    {
        public string EngineId { get; internal set; }
        public string EngineName { get; internal set; }
        public int EngineCount { get; internal set; }
        public int TankSteps { get; internal set; }
        public double TankLengthM { get; internal set; }
        public double PropellantKg { get; internal set; }

        /// <summary>Recovery is locked in year one: every stage is thrown away.</summary>
        public bool RecoveryLocked { get; internal set; }
    }

    public sealed class DesignBlockView
    {
        public int Block { get; internal set; }
        public int Flights { get; internal set; }
        public int Failures { get; internal set; }
        public int BuiltMonth { get; internal set; }
        public int ReplacedMonth { get; internal set; }
    }

    /// <summary>§14.7 — a design and its family.</summary>
    public sealed class DesignView
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public int Block { get; internal set; }
        public string VariantOf { get; internal set; }
        public StageView Booster { get; internal set; }
        public StageView Upper { get; internal set; }
        public string FairingId { get; internal set; }
        public FlightCostBreakdown CostToBuild { get; internal set; }
        public IReadOnlyList<string> Proven { get; internal set; }
        public int Flights { get; internal set; }
        public int Failures { get; internal set; }
        public int ReadyMonth { get; internal set; }

        /// <summary>The month the current block was ordered; −1 for the block the year opened with.</summary>
        public int BuiltMonth { get; internal set; }

        public IReadOnlyList<DesignBlockView> History { get; internal set; }
        public bool OneEngineOnEverything { get; internal set; }
    }

    /// <summary>§14.8 — what a sheet can do to one destination, against the previous block and the rival.</summary>
    public sealed class PerformanceRow
    {
        public string DestinationId { get; internal set; }
        public string DestinationName { get; internal set; }
        public double PayloadKg { get; internal set; }

        /// <summary>k$/kg (= M per tonne); null when it cannot reach.</summary>
        public double? CostPerKg { get; internal set; }

        public double PreviousPayloadKg { get; internal set; }
        public double? PreviousCostPerKg { get; internal set; }

        /// <summary>The rival's advertised price per kg (low orbit price for every destination it serves); null where it does not fly.</summary>
        public double? RivalCostPerKg { get; internal set; }

        /// <summary>The block has flown there: the route is open.</summary>
        public bool Proven { get; internal set; }

        /// <summary>What <see cref="PayloadKg"/> rests on: the instant estimate ("est."), awaited or for good, or the simulation's proof.</summary>
        public PerformanceBasis Basis { get; internal set; }

        /// <summary>The instant estimate's payload, kg (the result card's "the hall estimated 1.40 t; the flight found 1.45 t").</summary>
        public double EstimatePayloadKg { get; internal set; }

        /// <summary>The proof's reserve at the payload its vehicle was drawn for: m/s left at orbit and the share of the upper stage's Δv; 0 until proven.</summary>
        public double ReserveMs { get; internal set; }

        public double ReserveFraction { get; internal set; }
        public double DesignPayloadKg { get; internal set; }

        /// <summary>The proof's verdict as a kind with its numbers (why it was refused, what a near miss carries); unstated without a proof.</summary>
        public ProofVerdict Verdict { get; internal set; }

        /// <summary>Flights the proof flew (0 without one).</summary>
        public int ProofFlights { get; internal set; }

        /// <summary>What <see cref="PreviousPayloadKg"/> rests on (the current block's proof, or its estimate while that is awaited).</summary>
        public PerformanceBasis PreviousBasis { get; internal set; }

        /// <summary>
        /// Speed to spare carrying what the previous sheet carries there (<see cref="PreviousPayloadKg"/>), m/s: what the change buys on
        /// the same load. Negative: this sheet carries less than that.
        /// </summary>
        public double SpeedToSpareAtPreviousMs { get; internal set; }
    }

    /// <summary>How a job stands on a draft sheet, beside how it stands on the block as built.</summary>
    public sealed class DraftJobFit
    {
        public string JobId { get; internal set; }
        public string Title { get; internal set; }
        public string DestinationId { get; internal set; }
        public double PayloadKg { get; internal set; }
        public string FairingId { get; internal set; }
        public JobStatus Status { get; internal set; }
        public FitReadout Fit { get; internal set; }
        public FitReadout CurrentFit { get; internal set; }
    }

    /// <summary>What a stage's rows on the sheet may be set to: its engines, how many, and each tank step's length (index 0 = step 1), m.</summary>
    public sealed class StageOptions
    {
        public IReadOnlyList<string> EngineIds { get; internal set; }
        public int MaxEngines { get; internal set; }
        public IReadOnlyList<double> TankLengthsM { get; internal set; }

        /// <summary>The stage's diameter, m; 0 when the flight side does not say.</summary>
        public double DiameterM { get; internal set; }
    }

    /// <summary>The sheet's ranges (the scenario's limits and the flight side's tank lengths): fixed for a year, read once.</summary>
    public sealed class SheetOptions
    {
        public StageOptions Booster { get; internal set; }
        public StageOptions Upper { get; internal set; }
        public IReadOnlyList<string> FairingIds { get; internal set; }
    }

    /// <summary>The design desk's live read-outs for a draft sheet.</summary>
    public sealed class DraftReadout
    {
        public IReadOnlyList<string> SheetProblems { get; internal set; }
        public IReadOnlyList<string> NeedsQualification { get; internal set; }

        /// <summary>Why "Build" is refused (sheet problems, qualification, nothing changed); empty when it can be built.</summary>
        public IReadOnlyList<string> BuildRefusals { get; internal set; }

        public DesignChangeCost Change { get; internal set; }
        public FlightCostBreakdown CostToBuild { get; internal set; }
        public IReadOnlyList<FlightRisk> FirstTimeItems { get; internal set; }
        public IReadOnlyList<FlightRisk> RoutineParts { get; internal set; }
        public double LiftoffThrustToWeight { get; internal set; }
        public double LiftoffFloor { get; internal set; }
        public IReadOnlyList<PerformanceRow> Performance { get; internal set; }
        public FitReadout TargetFit { get; internal set; }
        public bool OneEngineOnEverything { get; internal set; }

        /// <summary>The upper stage's thrust-to-weight at ignition (with the target's payload aboard, or none).</summary>
        public double UpperThrustToWeight { get; internal set; }

        /// <summary>What the block as built costs a flight (beside <see cref="CostToBuild"/>).</summary>
        public FlightCostBreakdown PreviousCostToBuild { get; internal set; }

        /// <summary>Every job open or signed, on this sheet and on the block as built; empty for a sheet that cannot be built.</summary>
        public IReadOnlyList<DraftJobFit> JobFits { get; internal set; }
    }

    /// <summary>§14.9 — an engine line.</summary>
    public sealed class EngineLineView
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Kind { get; internal set; }
        public string Blurb { get; internal set; }
        public bool UpperStageOnly { get; internal set; }
        public int UnitsBuilt { get; internal set; }
        public double NextUnitCostM { get; internal set; }
        public int Failures { get; internal set; }
        public bool Qualified { get; internal set; }
        public bool Qualifying { get; internal set; }
        public double QualificationCostM { get; internal set; }
        public int QualificationMonths { get; internal set; }
        public double QualificationPaidM { get; internal set; }

        /// <summary>The day it becomes usable (the first day of the month after qualification ends); -1 when not under way.</summary>
        public int QualifiedFromDay { get; internal set; }

        /// <summary>Grounded through this day; -1 when not grounded.</summary>
        public int GroundedThroughDay { get; internal set; }

        public IReadOnlyList<string> DesignsUsing { get; internal set; }
    }

    /// <summary>§14.13 — an open question with its options.</summary>
    public sealed class QuestionView
    {
        public string Id { get; internal set; }
        public QuestionKind Kind { get; internal set; }
        public string EngineId { get; internal set; }
        public string JobId { get; internal set; }
        public IReadOnlyList<QuestionAnswer> Options { get; internal set; }
        public double ExpediteCostM { get; internal set; }

        /// <summary>Grounding: the day the engine is back if expedited, and if not.</summary>
        public int BackIfExpeditedDay { get; internal set; }

        public int BackAtNormalPaceDay { get; internal set; }

        /// <summary>Price cut: the pay if matched, the promised deadline day, the break fee.</summary>
        public double MatchedPayM { get; internal set; }

        public int PromisedDeadlineDay { get; internal set; }
        public double BreakFeeM { get; internal set; }
    }

    /// <summary>§2.4 — something that happened while time ran and did not stop it: whose it is, when, and the event's words.</summary>
    public sealed class NoticeView
    {
        public int Number { get; internal set; }
        public Party From { get; internal set; }
        public int Day { get; internal set; }
        public CompanyEventType Type { get; internal set; }
        public string Text { get; internal set; }
    }

    public sealed class NewsView
    {
        public int Day { get; internal set; }
        public NewsSender Sender { get; internal set; }
        public string Text { get; internal set; }
    }

    /// <summary>§14.16 — a constellation shell for placement.</summary>
    public sealed class ShellView
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public double InclinationDeg { get; internal set; }
        public double AltitudeKm { get; internal set; }
        public string DestinationId { get; internal set; }
        public string Description { get; internal set; }
    }

    public sealed class BandCoverageView
    {
        public string BandId { get; internal set; }
        public string Name { get; internal set; }
        public double DemandMPerMonth { get; internal set; }
        public double Coverage { get; internal set; }
        public double IncomeMPerMonth { get; internal set; }
    }

    /// <summary>§14.16 — coverage and income for (shell, n), with the marginal satellite's worth.</summary>
    public sealed class ConstellationQuote
    {
        public string ShellId { get; internal set; }
        public int Satellites { get; internal set; }
        public IReadOnlyList<BandCoverageView> Bands { get; internal set; }
        public double IncomeMPerMonth { get; internal set; }
        public double NextSatelliteAddsMPerMonth { get; internal set; }
    }

    public sealed class ConstellationView
    {
        public string ShellId { get; internal set; }
        public int Target { get; internal set; }
        public int Up { get; internal set; }

        /// <summary>The orbit is fixed once a satellite is up.</summary>
        public bool ShellFixed { get; internal set; }

        public int MinimumForService { get; internal set; }
        public int MaximumTarget { get; internal set; }
        public double SetupCostM { get; internal set; }
        public double SatelliteCostM { get; internal set; }
        public double SatelliteMassKg { get; internal set; }
        public double IncomeMPerMonth { get; internal set; }
        public IReadOnlyList<ShellView> Shells { get; internal set; }
    }

    /// <summary>§14.15 — an asset of yours or the rival's in orbit (the Board draws it; orbit elements come from the flight side's ephemeris).</summary>
    public sealed class AssetView
    {
        public Party Owner { get; internal set; }
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string DestinationId { get; internal set; }
        public string ShellId { get; internal set; }
        public double IncomeMPerMonth { get; internal set; }
        public bool InBand { get; internal set; }
        public int LaunchedMonth { get; internal set; }
    }

    /// <summary>§14.15 — a proven route: a design that has reached a destination with its current block.</summary>
    public sealed class RouteView
    {
        public string DesignId { get; internal set; }
        public string DesignName { get; internal set; }
        public int Block { get; internal set; }
        public string DestinationId { get; internal set; }
        public double? CostPerKg { get; internal set; }
        public double PayloadKg { get; internal set; }
        public int Flights { get; internal set; }
        public double MarketRoomKg { get; internal set; }
    }

    /// <summary>§14.17 — a rival flight.</summary>
    public sealed class RivalFlightView
    {
        public int Day { get; internal set; }
        public string Label { get; internal set; }
        public string DestinationId { get; internal set; }
        public RivalFlightKind Kind { get; internal set; }
        public bool Succeeded { get; internal set; }
        public string JobId { get; internal set; }
    }

    public sealed class PricePoint
    {
        public int Day { get; internal set; }
        public double CostPerKg { get; internal set; }
    }

    /// <summary>A mark on the calendar strip.</summary>
    public sealed class TimelineMarker
    {
        public int Day { get; internal set; }
        public Party Owner { get; internal set; }
        public TimelineMarkerKind Kind { get; internal set; }
        public string Label { get; internal set; }
        public string Subject { get; internal set; }
    }

    public enum TimelineMarkerKind
    {
        Deadline = 0,
        RivalBid = 1,
        RivalFlight = 2,
        PlannedFlight = 3,
        FactoryRocket = 4,
        QualificationDone = 5,
        FlightFlown = 6,
    }

    /// <summary>What a mark on the Record's timeline is.</summary>
    public enum RecordMarkKind
    {
        Flight = 0,
        FlightLost = 1,

        /// <summary>The first flight by anyone to a destination (<see cref="RecordMarkView.Owner"/> says whose).</summary>
        First = 2,
    }

    /// <summary>§14.18 — a mark on the Record's timeline: a flight of either company's, or a first, on its day.</summary>
    public sealed class RecordMarkView
    {
        public int Day { get; internal set; }
        public Party Owner { get; internal set; }
        public RecordMarkKind Kind { get; internal set; }

        /// <summary>The company's flight number (0 for the rival's flights and for firsts).</summary>
        public int FlightNumber { get; internal set; }

        public string DestinationId { get; internal set; }

        /// <summary>What flew: the jobs' names, the company's own satellite, the rival's own label; a first's label.</summary>
        public string Subject { get; internal set; }

        /// <summary>A lost flight's cause, in the model's words; empty otherwise.</summary>
        public string Cause { get; internal set; }
    }

    /// <summary>§14.18 — the year's summary for the Record's end-of-year panel.</summary>
    public sealed class YearSummary
    {
        public double StartCashM { get; internal set; }
        public double CashM { get; internal set; }
        public CompanyOutcome Outcome { get; internal set; }
        /// <summary>Every flight of the company's this year, the opening flight among them (the Record's header and its summary both say this).</summary>
        public int Flights { get; internal set; }

        public int Succeeded { get; internal set; }
        public int Lost { get; internal set; }

        /// <summary>The firsts that are the company's (the rival's are in <see cref="Firsts"/> too).</summary>
        public int YourFirsts { get; internal set; }

        public IReadOnlyList<string> JobsWon { get; internal set; }
        public IReadOnlyList<string> JobsToRival { get; internal set; }
        public IReadOnlyList<FirstRecord> Firsts { get; internal set; }
        public double StartCostPerKgLowOrbit { get; internal set; }
        public double? BestCostPerKgLowOrbit { get; internal set; }
        /// <summary>The company's own satellites in orbit: those launched singly (the opening flight's) and those of the band.</summary>
        public int OwnSatellitesInOrbit { get; internal set; }

        /// <summary>What they earn a month, $ M: trial contracts and the band's service.</summary>
        public double OwnSatelliteIncomeMPerMonth { get; internal set; }

        /// <summary>The band's satellites alone (the band is not offered in the year-one prototype's screens).</summary>
        public int SatellitesUp { get; internal set; }

        public double SatelliteIncomeMPerMonth { get; internal set; }
        public int RivalSuccesses { get; internal set; }
        public int RivalFailures { get; internal set; }
        public IReadOnlyList<KeyValuePair<LedgerCategory, double>> LedgerTotals { get; internal set; }
    }
}

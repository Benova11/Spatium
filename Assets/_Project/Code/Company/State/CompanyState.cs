using System;
using System.Collections.Generic;

namespace Spatium.Company.State
{
    /// <summary>
    /// The whole company game, as plain serializable data: public fields, lists in a fixed order, no dictionaries, no references
    /// to definitions (ids only), no engine types. Rules mutate a copy (<c>ICompanyStateCopier</c>); readers never get it. Months
    /// count from 0 = January; mass is kg; money is M (millions, <c>double</c>).
    /// </summary>
    [Serializable]
    public sealed class CompanyState
    {
        public string ScenarioId = string.Empty;
        public string Seed = string.Empty;
        public CompanyIdentity Identity = new CompanyIdentity();

        /// <summary>The current month, 0–11; 12 after the year closes.</summary>
        public int Month;

        public CompanyOutcome Outcome;
        public double CashM;

        /// <summary>The last month that opened with the cash warning; -1 = never (the warning is raised when the squeeze starts, not every month of it).</summary>
        public int CashWarningMonth = -1;
        public List<LedgerEntry> Ledger = new List<LedgerEntry>();
        public List<EngineLineState> Engines = new List<EngineLineState>();
        public HeritageState Heritage = new HeritageState();
        public List<DesignState> Designs = new List<DesignState>();

        /// <summary>What each sheet can do to each destination: the instant estimate until its proof is accepted (gate-4 S5), in request order.</summary>
        public List<DesignProof> Proofs = new List<DesignProof>();
        public int NextDesignNumber;
        public FactoryState Factory = new FactoryState();
        public PadState Pad = new PadState();
        public List<JobState> Jobs = new List<JobState>();
        public RivalState Rival = new RivalState();
        public ConstellationState Constellation = new ConstellationState();
        public List<MarketDelivery> Market = new List<MarketDelivery>();
        public List<OwnAsset> Assets = new List<OwnAsset>();
        public List<FlightRecord> Flights = new List<FlightRecord>();

        /// <summary>Flights the player's company has committed this year (the key of each flight's random stream; the opening flight has its own).</summary>
        public int CommittedFlights;

        public List<ManifestEntry> Manifest = new List<ManifestEntry>();
        public int NextManifestNumber;
        public List<OpenQuestion> Questions = new List<OpenQuestion>();
        public int NextQuestionNumber;
        public List<NewsItem> News = new List<NewsItem>();
        public List<FirstRecord> Firsts = new List<FirstRecord>();
        public List<CompanyEvent> Events = new List<CompanyEvent>();
        public List<DecisionRecord> Decisions = new List<DecisionRecord>();

        /// <summary>The first rocket's price per kg to low orbit when the year opened (k$/kg = M/t).</summary>
        public double StartCostPerKgLowOrbit;
    }

    public enum CompanyOutcome
    {
        Running = 0,
        YearEnded = 1,
        Bankrupt = 2,
    }

    [Serializable]
    public sealed class CompanyIdentity
    {
        public string Name = string.Empty;
        public string Colour = string.Empty;
        public string Mark = string.Empty;
    }

    public enum LedgerCategory
    {
        JobIncome = 0,
        MarketIncome = 1,
        SatelliteIncome = 2,
        TrialIncome = 3,
        FlightCost = 4,
        SatelliteCost = 5,
        DesignChange = 6,
        Qualification = 7,
        FixedCosts = 8,
        Overtime = 9,
        Penalty = 10,
        Interest = 11,
        Expedite = 12,
        GroundStations = 13,
        BreakFee = 14,
    }

    /// <summary>One movement of cash: signed amount (income positive), category, month, and a plain label.</summary>
    [Serializable]
    public sealed class LedgerEntry
    {
        public int Month;
        public LedgerCategory Category;
        public double AmountM;
        public string Label = string.Empty;
    }

    [Serializable]
    public sealed class EngineLineState
    {
        public string EngineId = string.Empty;
        public int UnitsBuilt;
        public bool Qualified;

        /// <summary>The month qualification completes (its end); -1 when not started.</summary>
        public int QualificationReadyMonth = -1;

        public double QualificationPaidM;

        /// <summary>Grounded through the end of this month; -1 = never grounded.</summary>
        public int GroundedThroughMonth = -1;

        public int Failures;
    }

    /// <summary>What the company has flown (paper <c>heritage</c>): new items on a design are judged against it.</summary>
    [Serializable]
    public sealed class HeritageState
    {
        public List<string> FlownEngines = new List<string>();
        public int LongestBoosterTankSteps;
        public int LongestUpperTankSteps;

        /// <summary>Booster engine clusters flown (engine, count).</summary>
        public List<EngineArrangement> BoosterClusters = new List<EngineArrangement>();

        /// <summary>Upper-stage engine arrangements flown.</summary>
        public List<EngineArrangement> UpperArrangements = new List<EngineArrangement>();

        public List<string> FlownFairings = new List<string>();
    }

    [Serializable]
    public sealed class EngineArrangement
    {
        public string EngineId = string.Empty;
        public int Count;
    }

    /// <summary>A design (the first rocket, or a variant): its current block's sheet, the orbits this block has proven, its history.</summary>
    [Serializable]
    public sealed class DesignState
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        public int Block;
        public DesignSheet Sheet = new DesignSheet();

        /// <summary>Destinations this block has reached: its routes. Empty = a new block whose first flight takes the pad for a month.</summary>
        public List<string> Proven = new List<string>();

        public int Flights;
        public int Failures;

        /// <summary>The month it can fly from.</summary>
        public int ReadyMonth;

        /// <summary>Standing down through this month after a non-engine failure; -1 = never.</summary>
        public int StandDownMonth = -1;

        /// <summary>The month this block was ordered (-1 = before the year).</summary>
        public int BuiltMonth = -1;

        /// <summary>The design it was derived from (empty for the first rocket).</summary>
        public string VariantOf = string.Empty;

        public List<DesignBlockRecord> History = new List<DesignBlockRecord>();
    }

    [Serializable]
    public sealed class DesignBlockRecord
    {
        public int Block;
        public DesignSheet Sheet = new DesignSheet();
        public int Flights;
        public int Failures;
        public int BuiltMonth;
        public int ReplacedMonth;
    }

    public enum ShiftPattern
    {
        Single = 0,
        Double = 1,
    }

    [Serializable]
    public sealed class FactoryState
    {
        public int RocketsReady;

        /// <summary>Progress on the next rocket, 0–1.</summary>
        public double Progress;

        public ShiftPattern Shift;

        /// <summary>The month overtime was last worked; -1 = never.</summary>
        public int OvertimeMonth = -1;

        /// <summary>The month a rocket last rolled out (at its end, or in it by overtime); -1 = none this year.</summary>
        public int LastBuiltMonth = -1;
    }

    /// <summary>The pad's half-month slots used this month.</summary>
    [Serializable]
    public sealed class PadState
    {
        public int SlotsUsed;
    }

    public enum JobStatus
    {
        /// <summary>Not offered yet.</summary>
        Hidden = 0,
        Open = 1,
        Signed = 2,
        Delivered = 3,

        /// <summary>Lost with no reflight, or missed with nobody to take it.</summary>
        Lost = 4,

        /// <summary>Signed by the rival, not flown yet.</summary>
        RivalSigned = 5,

        /// <summary>Delivered by the rival.</summary>
        RivalDelivered = 6,

        /// <summary>Closed unsigned.</summary>
        Expired = 7,
    }

    public enum Party
    {
        Nobody = 0,
        You = 1,
        Rival = 2,
    }

    /// <summary>A job's live state; its fixed data is the definition with the same id.</summary>
    [Serializable]
    public sealed class JobState
    {
        public string JobId = string.Empty;
        public JobStatus Status;
        public double PayM;
        public double BasePayM;
        public int DeadlineMonth;

        /// <summary>The month at whose end the rival signs it if still open; -1 = it will not.</summary>
        public int RivalBidMonth = -1;

        /// <summary>When the rival has it: the month it flies; -1 otherwise.</summary>
        public int RivalFlyMonth = -1;

        public Party DeliveredBy;
        public int DoneMonth = -1;
        public int SignedMonth = -1;

        /// <summary>The customer has already accepted one reflight after a loss.</summary>
        public bool Reflown;

        /// <summary>Back on the market after the rival lost it.</summary>
        public bool Reopened;

        /// <summary>Kept its price after the price cut by promising an earlier date.</summary>
        public bool PromisedEarly;

        public double PenaltyPaidM;

        /// <summary>
        /// The player passed on it while it was open (<c>DeclineJob</c>): it leaves the player's list and no longer stops a run when the
        /// rival's bid nears. The market does not know — it stays open to the rival's bid. Cleared if it is signed after all.
        /// </summary>
        public bool Declined;
    }

    [Serializable]
    public sealed class RivalState
    {
        /// <summary>The month from which its high reach is open (moves with its upper-stage test).</summary>
        public int UpperStageFromMonth;

        public List<RivalFlightRecord> Flights = new List<RivalFlightRecord>();
        public int Successes;
        public int Failures;

        /// <summary>The month it cut its prices; -1 = not yet.</summary>
        public int PriceCutMonth = -1;
    }

    public enum RivalFlightKind
    {
        Own = 0,
        UpperStageTest = 1,
        Customer = 2,
        PrizeAttempt = 3,
    }

    [Serializable]
    public sealed class RivalFlightRecord
    {
        public int Month;
        public string Label = string.Empty;
        public string DestinationId = string.Empty;
        public RivalFlightKind Kind;
        public string JobId = string.Empty;
        public bool Succeeded;
    }

    /// <summary>The constellation (the "band"): its shell (empty = none planned), the target count and how many are up.</summary>
    [Serializable]
    public sealed class ConstellationState
    {
        public string ShellId = string.Empty;
        public int Target;
        public int Up;
    }

    [Serializable]
    public sealed class MarketDelivery
    {
        public string DestinationId = string.Empty;
        public double DeliveredKg;
    }

    /// <summary>A satellite of the company's own outside the band (Relay-1): where it is, what it earns, whether it has joined the band.</summary>
    [Serializable]
    public sealed class OwnAsset
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        public string ShellId = string.Empty;
        public string DestinationId = string.Empty;
        public double TrialIncomeMPerMonth;
        public int LaunchedMonth;
        public bool JoinedBand;
    }
}

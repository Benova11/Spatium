using System;
using System.Collections.Generic;
using Spatium.Company.Flight;

namespace Spatium.Company.State
{
    public enum FlightOrigin
    {
        /// <summary>The scenario's scripted opening flight.</summary>
        Opening = 0,
        Company = 1,
    }

    /// <summary>One flight of the company's, flown: what, where, with what, how it went, what it cost and paid.</summary>
    [Serializable]
    public sealed class FlightRecord
    {
        public int Number;
        public FlightOrigin Origin;
        public int Month;

        /// <summary>Day of the year (0 = 1 January) the flight lifted off.</summary>
        public int DayOfYear;

        public string DesignId = string.Empty;
        public string DesignName = string.Empty;
        public int Block;
        public DesignSheet Sheet = new DesignSheet();
        public string DestinationId = string.Empty;

        /// <summary>The first flight of this block to this destination.</summary>
        public bool First;

        public List<string> JobIds = new List<string>();
        public int OwnSatellites;
        public string OwnAssetId = string.Empty;
        public double MarketCargoKg;
        public double PayloadKg;
        public double CostM;
        public double PaidM;
        public bool Succeeded;
        public FlightFailureKind FailureKind;
        public FlightBeat FailureBeat;
        public string FailurePart = string.Empty;
        public string FailureCause = string.Empty;
        public string FailureEngineId = string.Empty;
        public string FailureRiskKey = string.Empty;
        public double NominalSpeedToSpareMs;
        public double NominalReserveFraction;
        public double LiftoffThrustToWeight;
        public double ActualSpeedToSpareMs;
        public double ActualReserveFraction;
        public double ReserveAfterLiftoff;
        public double ReserveAfterStaging;
        public List<string> FirstTimeItems = new List<string>();

        /// <summary>This design's price per kg to low orbit when it flew (k$/kg): the Record's stepped line.</summary>
        public double CostPerKgLowOrbit;

        /// <summary>Watched, or skipped to its result (the app's own note, by command: <c>MarkFlightWatched</c>). No rule reads it.</summary>
        public bool Watched;

        /// <summary>What it left in orbit is settled with the orbital registry (<c>MarkFlightFiled</c>). No rule reads it.</summary>
        public bool Filed;
    }

    public enum ManifestHold
    {
        Active = 0,

        /// <summary>The player has held it: it does not launch on its own and keeps its place.</summary>
        Held = 1,
    }

    /// <summary>What a flight carries in the room its jobs leave (UX spec §3: own satellites by default when a band flies there; market cargo on routes only).</summary>
    public enum SpareRoomUse
    {
        LeaveEmpty = 0,
        OwnSatellites = 1,
        MarketCargo = 2,
        SatellitesThenMarketCargo = 3,
    }

    /// <summary>
    /// One planned flight on the Manifest (UX spec decision (c)), in pad order: the design, the destination, the signed jobs on it,
    /// what fills the spare room, and whether it is held. A route flight launches on its own when pad and rocket are ready; a first
    /// flight waits for the player's go.
    /// </summary>
    [Serializable]
    public sealed class ManifestEntry
    {
        public string Id = string.Empty;
        public string DesignId = string.Empty;
        public string DestinationId = string.Empty;
        public List<string> JobIds = new List<string>();
        public SpareRoomUse SpareRoom;
        public ManifestHold Hold;
    }

    public enum QuestionKind
    {
        /// <summary>An engine failed: expedite the investigation (pay, back next month) or wait.</summary>
        ExpediteInvestigation = 0,

        /// <summary>The rival cut its prices: match on the signed job, promise it earlier, or let it go for the break fee.</summary>
        RivalUndercut = 1,
    }

    [Serializable]
    public sealed class OpenQuestion
    {
        public string Id = string.Empty;
        public QuestionKind Kind;
        public int Month;
        public string EngineId = string.Empty;
        public string JobId = string.Empty;
    }

    public enum NewsSender
    {
        You = 0,
        Rival = 1,
        Market = 2,
    }

    [Serializable]
    public sealed class NewsItem
    {
        public int Month;

        /// <summary>Day of the month, 1–27 (the paper game's wire dates).</summary>
        public int Day;

        public NewsSender Sender;
        public string Text = string.Empty;
    }

    /// <summary>The first flight to a destination by anyone.</summary>
    [Serializable]
    public sealed class FirstRecord
    {
        public string DestinationId = string.Empty;
        public Party By;
        public int Month;
        public string Label = string.Empty;
    }

    /// <summary>
    /// Something that happened, typed, with its date and whether it stops "run to the next event" by default (UX spec §2.6; the
    /// defaults are one table, <c>CompanyEventTable</c>). Appended in order; the screens and telemetry read them.
    /// </summary>
    [Serializable]
    public sealed class CompanyEvent
    {
        public int Number;
        public CompanyEventType Type;
        public int Month;
        public int DayOfYear;
        public bool StopsByDefault;
        public string Text = string.Empty;
        public string Subject = string.Empty;
    }

    public enum CompanyEventType
    {
        QuestionRaised = 0,
        FirstFlightAwaitingGo = 1,
        RocketReadyWithNothingManifested = 2,
        RivalBidSoon = 3,
        DeadlineSoon = 4,
        NewJob = 5,
        DesignReady = 6,
        QualificationDone = 7,
        FlightSucceeded = 8,
        FlightFailed = 9,
        FirstAchieved = 10,
        CashLow = 11,
        YearEnded = 12,
        RoutineLaunch = 13,
        RivalSigned = 14,
        RivalFlight = 15,
        Income = 16,
        JobDelivered = 17,
        DeadlineMissed = 18,
        Bankrupt = 19,
        RocketBuilt = 20,

        /// <summary>The rival reaches a destination before you (yours is <see cref="FirstAchieved"/>).</summary>
        RivalFirstAchieved = 21,

        /// <summary>A new block was ordered and is being refitted (it is <see cref="DesignReady"/> when the refit ends).</summary>
        DesignOrdered = 22,
    }

    /// <summary>One accepted player decision, for the decision log and later telemetry: what, when, in words.</summary>
    [Serializable]
    public sealed class DecisionRecord
    {
        public int Index;
        public int Month;
        public int DayOfYear;
        public string Kind = string.Empty;
        public string Text = string.Empty;
    }
}

using System;
using System.Collections.Generic;

namespace Spatium.Company.Definitions
{
    /// <summary>
    /// The names the scenario uses, held once (UX spec §14 item 1, decision (e)): the player's default company, the launch site,
    /// the voices and the rival. Screens and the news wire read them from here; nothing else spells them.
    /// </summary>
    public sealed class ScenarioNames
    {
        public ScenarioNames(string companyDefault, string launchSite, double launchSiteLatitudeDeg, string chiefEngineer, string rival,
            string rivalShortName, string rivalFounder, string rivalRocket, int calendarYear)
        {
            CompanyDefault = companyDefault;
            LaunchSite = launchSite;
            LaunchSiteLatitudeDeg = launchSiteLatitudeDeg;
            ChiefEngineer = chiefEngineer;
            Rival = rival;
            RivalShortName = rivalShortName;
            RivalFounder = rivalFounder;
            RivalRocket = rivalRocket;
            CalendarYear = calendarYear;
        }

        public string CompanyDefault { get; }
        public string LaunchSite { get; }

        /// <summary>Degrees north. The paper game's 35° (the polar penalty in the destinations is tuned to it).</summary>
        public double LaunchSiteLatitudeDeg { get; }

        public string ChiefEngineer { get; }
        public string Rival { get; }

        /// <summary>How the news wire names the rival ("Kestrel").</summary>
        public string RivalShortName { get; }

        public string RivalFounder { get; }
        public string RivalRocket { get; }

        /// <summary>The year the scenario's calendar shows (dates are exposed in days of this year).</summary>
        public int CalendarYear { get; }
    }

    /// <summary>A place a rocket can be sent. Its physics (what it takes to get there) is the flight side's; this is the company's view.</summary>
    public sealed class DestinationDefinition
    {
        public DestinationDefinition(string id, string name, string description, string difficulty, int openFromMonth, string nextFrontierId)
        {
            Id = id;
            Name = name;
            Description = description;
            Difficulty = difficulty;
            OpenFromMonth = openFromMonth;
            NextFrontierId = nextFrontierId;
        }

        public string Id { get; }
        public string Name { get; }
        public string Description { get; }

        /// <summary>The plain difficulty phrase a job card leads with ("easy", "costly from your site").</summary>
        public string Difficulty { get; }

        /// <summary>The first month (0 = January) a flight there has a customer; 12 = not this year.</summary>
        public int OpenFromMonth { get; }

        /// <summary>The next destination up the ladder: the chief engineer's "capable" proposal is scored on what it can carry there.</summary>
        public string NextFrontierId { get; }
    }

    /// <summary>An engine design: the company's side of it (cost, reliability, qualification). Thrust and efficiency are the flight side's.</summary>
    public sealed class EngineDefinition
    {
        public EngineDefinition(string id, string name, string kind, bool upperStageOnly, double firstUnitCostM, double routineFailureChance,
            int unitsBuiltAtStart, bool qualifiedAtStart, double qualificationCostM, int qualificationMonths, double firstFlightFailureChance,
            string firstFlightCause, IReadOnlyList<string> routineCauses, string blurb)
        {
            Id = id;
            Name = name;
            Kind = kind;
            UpperStageOnly = upperStageOnly;
            FirstUnitCostM = firstUnitCostM;
            RoutineFailureChance = routineFailureChance;
            UnitsBuiltAtStart = unitsBuiltAtStart;
            QualifiedAtStart = qualifiedAtStart;
            QualificationCostM = qualificationCostM;
            QualificationMonths = qualificationMonths;
            FirstFlightFailureChance = firstFlightFailureChance;
            FirstFlightCause = firstFlightCause ?? string.Empty;
            RoutineCauses = routineCauses ?? Array.Empty<string>();
            Blurb = blurb;
        }

        public string Id { get; }
        public string Name { get; }
        public string Kind { get; }

        /// <summary>A vacuum engine: refused on the booster.</summary>
        public bool UpperStageOnly { get; }

        /// <summary>Cost of the first unit ever built, M; later units follow the learning curve.</summary>
        public double FirstUnitCostM { get; }

        /// <summary>Chance one unit fails on a routine flight.</summary>
        public double RoutineFailureChance { get; }

        public int UnitsBuiltAtStart { get; }
        public bool QualifiedAtStart { get; }
        public double QualificationCostM { get; }
        public int QualificationMonths { get; }

        /// <summary>Extra chance of failure the first time it ever flies.</summary>
        public double FirstFlightFailureChance { get; }

        public string FirstFlightCause { get; }
        public IReadOnlyList<string> RoutineCauses { get; }
        public string Blurb { get; }
    }

    /// <summary>A nose cover (fairing): the company's side (cost, first-flight risk). Its mass is the flight side's.</summary>
    public sealed class FairingDefinition
    {
        public FairingDefinition(string id, string name, double costM, double firstFlightFailureChance, bool flownAtStart, string description)
        {
            Id = id;
            Name = name;
            CostM = costM;
            FirstFlightFailureChance = firstFlightFailureChance;
            FlownAtStart = flownAtStart;
            Description = description;
        }

        public string Id { get; }
        public string Name { get; }
        public double CostM { get; }
        public double FirstFlightFailureChance { get; }
        public bool FlownAtStart { get; }
        public string Description { get; }
    }

    /// <summary>
    /// A job. Payload in kg; months 0 = January; pay in M. A prize job has no contract: the first to fly it wins. A follow-on job
    /// (<see cref="FollowOnOf"/>) goes to whoever flew its predecessor.
    /// </summary>
    public sealed class JobDefinition
    {
        public JobDefinition(string id, string name, string customer, string what, string destinationId, double payloadKg, string fairingId, double payM,
            int appearMonth, int deadlineMonth, int rivalBidMonth, bool isPrize, int rivalAttemptMonth, string followOnOf, bool rideshare, string blurb)
        {
            Id = id;
            Name = name;
            Customer = customer;
            What = what;
            DestinationId = destinationId;
            PayloadKg = payloadKg;
            FairingId = fairingId;
            PayM = payM;
            AppearMonth = appearMonth;
            DeadlineMonth = deadlineMonth;
            RivalBidMonth = rivalBidMonth;
            IsPrize = isPrize;
            RivalAttemptMonth = rivalAttemptMonth;
            FollowOnOf = followOnOf ?? string.Empty;
            Rideshare = rideshare;
            Blurb = blurb;
        }

        public string Id { get; }
        public string Name { get; }
        public string Customer { get; }
        public string What { get; }
        public string DestinationId { get; }
        public double PayloadKg { get; }

        /// <summary>The nose cover the payload needs; a design with a smaller one "will not fit".</summary>
        public string FairingId { get; }

        public double PayM { get; }
        public int AppearMonth { get; }
        public int DeadlineMonth { get; }

        /// <summary>The month at whose end the rival signs it if nobody has; -1 = never.</summary>
        public int RivalBidMonth { get; }

        public bool IsPrize { get; }

        /// <summary>For a prize: the month the rival attempts it; -1 = never.</summary>
        public int RivalAttemptMonth { get; }

        /// <summary>The job this one follows on from, or empty.</summary>
        public string FollowOnOf { get; }

        /// <summary>A small payload meant to share a flight with another to the same orbit.</summary>
        public bool Rideshare { get; }

        public string Blurb { get; }
    }

    /// <summary>A latitude band of customers for the constellation: what it pays a month at full coverage.</summary>
    public sealed class CoverageBand
    {
        public CoverageBand(string id, string name, double latitudeFromDeg, double latitudeToDeg, double demandMPerMonth, string description)
        {
            Id = id;
            Name = name;
            LatitudeFromDeg = latitudeFromDeg;
            LatitudeToDeg = latitudeToDeg;
            DemandMPerMonth = demandMPerMonth;
            Description = description;
        }

        public string Id { get; }
        public string Name { get; }
        public double LatitudeFromDeg { get; }
        public double LatitudeToDeg { get; }
        public double DemandMPerMonth { get; }
        public string Description { get; }
    }

    /// <summary>
    /// An orbit shell for the constellation. Coverage of band b with n satellites is <c>1 − exp(−k_b n)</c> (saturation);
    /// <see cref="CoverageRates"/> are the k_b, in <see cref="ScenarioDefinition.Bands"/> order.
    /// </summary>
    public sealed class ShellDefinition
    {
        public ShellDefinition(string id, string name, double inclinationDeg, double altitudeKm, string destinationId, IReadOnlyList<double> coverageRates,
            string description)
        {
            Id = id;
            Name = name;
            InclinationDeg = inclinationDeg;
            AltitudeKm = altitudeKm;
            DestinationId = destinationId;
            CoverageRates = coverageRates ?? Array.Empty<double>();
            Description = description;
        }

        public string Id { get; }
        public string Name { get; }
        public double InclinationDeg { get; }
        public double AltitudeKm { get; }

        /// <summary>The destination whose flights deploy it.</summary>
        public string DestinationId { get; }

        public IReadOnlyList<double> CoverageRates { get; }
        public string Description { get; }
    }

    /// <summary>Market cargo on a proven route: price per kg and how much the market takes in the year.</summary>
    public sealed class MarketDefinition
    {
        public MarketDefinition(string destinationId, double priceMPerKg, double demandKg)
        {
            DestinationId = destinationId;
            PriceMPerKg = priceMPerKg;
            DemandKg = demandKg;
        }

        public string DestinationId { get; }
        public double PriceMPerKg { get; }
        public double DemandKg { get; }
    }

    /// <summary>
    /// The scenario's scripted opening flight (UX spec decision (b)): a proven rocket carrying the company's own demonstrator,
    /// flown on the first day from a scenario-fixed seed so it never fails, earning a small trial income afterwards. Paid for and
    /// built before the year opens: it costs no cash, uses no factory rocket and no engine units (the starting heritage counts them).
    /// </summary>
    public sealed class OpeningFlightDefinition
    {
        public OpeningFlightDefinition(string assetId, string assetName, string destinationId, string shellId, double payloadKg, double trialIncomeMPerMonth,
            string streamKey, string description)
        {
            AssetId = assetId;
            AssetName = assetName;
            DestinationId = destinationId;
            ShellId = shellId;
            PayloadKg = payloadKg;
            TrialIncomeMPerMonth = trialIncomeMPerMonth;
            StreamKey = streamKey;
            Description = description;
        }

        public string AssetId { get; }
        public string AssetName { get; }
        public string DestinationId { get; }

        /// <summary>The constellation shell the demonstrator sits in; it joins a band planned on that shell.</summary>
        public string ShellId { get; }

        public double PayloadKg { get; }
        public double TrialIncomeMPerMonth { get; }

        /// <summary>The scenario's own seed for the flight (not the player's): chosen so the flight succeeds.</summary>
        public string StreamKey { get; }

        public string Description { get; }
    }
}

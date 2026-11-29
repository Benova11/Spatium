using System;
using System.Collections.Generic;

namespace Spatium.Company.Definitions
{
    /// <summary>
    /// Money and the bank. <b>Money is a <c>double</c> in millions (M)</b>, as in the paper game: sums of a few dozen terms of
    /// order 0.01–30 M keep ~1e-14 M of error, far below the 0.01 M the screens show; the few values the paper rounds (a reflight's
    /// pay, a penalty, a matched price) are rounded to 0.01 M half-up exactly as it does (<c>CompanyMath.Round2</c>).
    /// </summary>
    public sealed class EconomyTunables
    {
        public EconomyTunables(double startCashM, double monthlyFixedM, double overdraftFloorM, double monthlyInterest, double fixedPerFlightM,
            double learningRate, IReadOnlyList<double> tankCostMPerKgByStage)
        {
            StartCashM = startCashM;
            MonthlyFixedM = monthlyFixedM;
            OverdraftFloorM = overdraftFloorM;
            MonthlyInterest = monthlyInterest;
            FixedPerFlightM = fixedPerFlightM;
            LearningRate = learningRate;
            TankCostMPerKgByStage = tankCostMPerKgByStage ?? Array.Empty<double>();
        }

        public double StartCashM { get; }
        public double MonthlyFixedM { get; }

        /// <summary>Below this cash at a month's end the bank closes the credit line and the company stops.</summary>
        public double OverdraftFloorM { get; }

        /// <summary>Interest on a negative balance, per month.</summary>
        public double MonthlyInterest { get; }

        public double FixedPerFlightM { get; }

        /// <summary>Unit cost factor per doubling of units built (0.85: each doubling costs 15 % less).</summary>
        public double LearningRate { get; }

        /// <summary>Tank cost per kg of propellant, by stage (booster first).</summary>
        public IReadOnlyList<double> TankCostMPerKgByStage { get; }
    }

    /// <summary>The factory: build rate (rockets a month), overtime, the second shift.</summary>
    public sealed class FactoryTunables
    {
        public FactoryTunables(double rocketsPerMonth, double startProgress, int startReady, double overtimeCostM, double overtimeBoost,
            double secondShiftCostMPerMonth, double secondShiftBoost)
        {
            RocketsPerMonth = rocketsPerMonth;
            StartProgress = startProgress;
            StartReady = startReady;
            OvertimeCostM = overtimeCostM;
            OvertimeBoost = overtimeBoost;
            SecondShiftCostMPerMonth = secondShiftCostMPerMonth;
            SecondShiftBoost = secondShiftBoost;
        }

        public double RocketsPerMonth { get; }
        public double StartProgress { get; }
        public int StartReady { get; }
        public double OvertimeCostM { get; }

        /// <summary>Progress overtime adds at once (a fraction of a rocket).</summary>
        public double OvertimeBoost { get; }

        public double SecondShiftCostMPerMonth { get; }
        public double SecondShiftBoost { get; }
    }

    /// <summary>
    /// The pad, in half-month slots: a route flight takes one slot (two weeks), the first flight of a new design or block takes the
    /// whole month (checks, rehearsals, a long countdown).
    /// </summary>
    public sealed class PadTunables
    {
        public PadTunables(int slotsPerMonth, int firstFlightSlots, int routeFlightSlots, int daysPerSlot)
        {
            SlotsPerMonth = slotsPerMonth;
            FirstFlightSlots = firstFlightSlots;
            RouteFlightSlots = routeFlightSlots;
            DaysPerSlot = daysPerSlot;
        }

        public int SlotsPerMonth { get; }
        public int FirstFlightSlots { get; }
        public int RouteFlightSlots { get; }

        /// <summary>Days one slot holds the pad: the date a flight in the second slot of a month shows.</summary>
        public int DaysPerSlot { get; }
    }

    /// <summary>The design sheet's limits and what changes cost.</summary>
    public sealed class DesignTunables
    {
        public DesignTunables(int boosterMaxTankSteps, int upperMaxTankSteps, int boosterMaxEngines, int upperMaxEngines, double blockBaseM,
            double blockPerFieldM, double engineSwapM, double variantToolingM, int maxDesigns, int refitWeeks, int refitWeeksNewCount,
            int refitWeeksNewEngine, int refitMonths, int refitMonthsNewCount, int refitMonthsNewEngine)
        {
            BoosterMaxTankSteps = boosterMaxTankSteps;
            UpperMaxTankSteps = upperMaxTankSteps;
            BoosterMaxEngines = boosterMaxEngines;
            UpperMaxEngines = upperMaxEngines;
            BlockBaseM = blockBaseM;
            BlockPerFieldM = blockPerFieldM;
            EngineSwapM = engineSwapM;
            VariantToolingM = variantToolingM;
            MaxDesigns = maxDesigns;
            RefitWeeks = refitWeeks;
            RefitWeeksNewCount = refitWeeksNewCount;
            RefitWeeksNewEngine = refitWeeksNewEngine;
            RefitMonths = refitMonths;
            RefitMonthsNewCount = refitMonthsNewCount;
            RefitMonthsNewEngine = refitMonthsNewEngine;
        }

        public int BoosterMaxTankSteps { get; }
        public int UpperMaxTankSteps { get; }
        public int BoosterMaxEngines { get; }
        public int UpperMaxEngines { get; }

        /// <summary>A new block costs this plus <see cref="BlockPerFieldM"/> per changed field and <see cref="EngineSwapM"/> per engine type swapped.</summary>
        public double BlockBaseM { get; }

        public double BlockPerFieldM { get; }
        public double EngineSwapM { get; }
        public double VariantToolingM { get; }

        /// <summary>Designs (the first rocket and its variants) the factory can tool for.</summary>
        public int MaxDesigns { get; }

        /// <summary>Refit time shown for a change: tanks or nose cover only, a new engine count, a new engine type (weeks).</summary>
        public int RefitWeeks { get; }

        public int RefitWeeksNewCount { get; }
        public int RefitWeeksNewEngine { get; }

        /// <summary>
        /// Whole months before a changed block can fly, by the same three classes of change. The paper game makes every change ready at
        /// once (0, 0, 0: its weeks are only shown); the real-numbers year makes the factory wait (S8 T2), so an engine swap costs time as
        /// well as money. A scenario states both from one table (weeks shown = the months the rule applies).
        /// </summary>
        public int RefitMonths { get; }

        public int RefitMonthsNewCount { get; }
        public int RefitMonthsNewEngine { get; }
    }

    /// <summary>First-time risks of a design (company heritage) and the routine structural risk.</summary>
    public sealed class ReliabilityTunables
    {
        public ReliabilityTunables(double structureFailureChance, double boosterStretch, double upperStretch, double boosterNewCluster,
            double upperNewArrangement, int groundingMonths)
        {
            StructureFailureChance = structureFailureChance;
            BoosterStretch = boosterStretch;
            UpperStretch = upperStretch;
            BoosterNewCluster = boosterNewCluster;
            UpperNewArrangement = upperNewArrangement;
            GroundingMonths = groundingMonths;
        }

        /// <summary>Tanks, valves, avionics on any flight.</summary>
        public double StructureFailureChance { get; }

        public double BoosterStretch { get; }
        public double UpperStretch { get; }
        public double BoosterNewCluster { get; }
        public double UpperNewArrangement { get; }

        /// <summary>An engine failure grounds every design using it through the end of the following month (1).</summary>
        public int GroundingMonths { get; }
    }

    /// <summary>Contracts: reflights, penalties, expediting, the rival's price cut, the break fee.</summary>
    public sealed class JobTunables
    {
        public JobTunables(double reflightPayFraction, int reflightExtraMonths, double missPenaltyFraction, double expediteCostM, double undercutFraction,
            int undercutMonth, double breakFeeM)
        {
            ReflightPayFraction = reflightPayFraction;
            ReflightExtraMonths = reflightExtraMonths;
            MissPenaltyFraction = missPenaltyFraction;
            ExpediteCostM = expediteCostM;
            UndercutFraction = undercutFraction;
            UndercutMonth = undercutMonth;
            BreakFeeM = breakFeeM;
        }

        /// <summary>A customer whose payload was lost re-flies once at this fraction of the price.</summary>
        public double ReflightPayFraction { get; }

        /// <summary>The reflight's deadline is at least this many months after the loss.</summary>
        public int ReflightExtraMonths { get; }

        /// <summary>A missed deadline costs this fraction of the original pay.</summary>
        public double MissPenaltyFraction { get; }

        public double ExpediteCostM { get; }
        public double UndercutFraction { get; }

        /// <summary>The month the rival cuts its prices (announced as that month opens).</summary>
        public int UndercutMonth { get; }

        /// <summary>What you keep when a customer moves a signed job to the rival after the price cut.</summary>
        public double BreakFeeM { get; }
    }

    /// <summary>The constellation: satellites, ground stations, service.</summary>
    public sealed class ConstellationTunables
    {
        public ConstellationTunables(double satelliteMassKg, double satelliteCostM, double setupCostM, int minimumForService, int maximumTarget)
        {
            SatelliteMassKg = satelliteMassKg;
            SatelliteCostM = satelliteCostM;
            SetupCostM = setupCostM;
            MinimumForService = minimumForService;
            MaximumTarget = maximumTarget;
        }

        public double SatelliteMassKg { get; }
        public double SatelliteCostM { get; }
        public double SetupCostM { get; }
        public int MinimumForService { get; }
        public int MaximumTarget { get; }
    }

    /// <summary>
    /// The chief engineer's search: which candidates count and how the three proposals are scored (paper <c>proposals</c>).
    /// </summary>
    public sealed class ChiefEngineerTunables
    {
        public ChiefEngineerTunables(int boosterMinTankSteps, double candidateMinMarginMs, double cheapMinMarginMs, double reliableMinMarginMs,
            double cheapChangeDivisor, double reliableRiskWeight, double reliableChangeWeight, double reliableFlightCostWeight, double reliableMarginCapMs,
            double reliableMarginDivisor, double capableCostFactor, double capableCostAddM, CapableMeasure capableMeasure)
        {
            BoosterMinTankSteps = boosterMinTankSteps;
            CandidateMinMarginMs = candidateMinMarginMs;
            CheapMinMarginMs = cheapMinMarginMs;
            ReliableMinMarginMs = reliableMinMarginMs;
            CheapChangeDivisor = cheapChangeDivisor;
            ReliableRiskWeight = reliableRiskWeight;
            ReliableChangeWeight = reliableChangeWeight;
            ReliableFlightCostWeight = reliableFlightCostWeight;
            ReliableMarginCapMs = reliableMarginCapMs;
            ReliableMarginDivisor = reliableMarginDivisor;
            CapableCostFactor = capableCostFactor;
            CapableCostAddM = capableCostAddM;
            CapableMeasure = capableMeasure;
        }

        public int BoosterMinTankSteps { get; }
        public double CandidateMinMarginMs { get; }
        public double CheapMinMarginMs { get; }

        /// <summary>Also the floor for "capable".</summary>
        public double ReliableMinMarginMs { get; }

        public double CheapChangeDivisor { get; }
        public double ReliableRiskWeight { get; }
        public double ReliableChangeWeight { get; }
        public double ReliableFlightCostWeight { get; }
        public double ReliableMarginCapMs { get; }
        public double ReliableMarginDivisor { get; }

        /// <summary>"Capable" may cost at most max(cheap × factor, cheap + add) a flight.</summary>
        public double CapableCostFactor { get; }

        public double CapableCostAddM { get; }

        /// <summary>What "capable" is measured in when the target is already the top of the ladder.</summary>
        public CapableMeasure CapableMeasure { get; }
    }

    /// <summary>
    /// The unit of the chief engineer's "capable" score. Below the top of the ladder it is always the payload to the next destination
    /// up, kg; at the top the paper game switches to speed to spare on the target, m/s (kept for the port), and the real-numbers year
    /// stays in the one unit the player reads: payload to the destination, kg.
    /// </summary>
    public enum CapableMeasure
    {
        /// <summary>The paper game: kg to the next destination up, or m/s to spare on the target at the top.</summary>
        PayloadOrSpeedToSpareAtTheTop = 0,

        /// <summary>Always kg: to the next destination up, or to the target itself at the top.</summary>
        Payload = 1,
    }

    /// <summary>
    /// The fit line's threshold (UX spec decision (f)): speed to spare at or above this is "fits", below it "marginal". Also the
    /// margin market cargo and "fill spare room" load to. One home: the flight side receives it as an argument.
    /// </summary>
    public sealed class FitTunables
    {
        public FitTunables(double safeMarginMs)
        {
            SafeMarginMs = safeMarginMs;
        }

        public double SafeMarginMs { get; }
    }

    /// <summary>Every company tunable of a scenario, grouped (one home per number). The constellation's are on <see cref="ConstellationDefinition"/>.</summary>
    public sealed class CompanyTunables
    {
        public CompanyTunables(EconomyTunables economy, FactoryTunables factory, PadTunables pad, DesignTunables design, ReliabilityTunables reliability,
            JobTunables jobs, ChiefEngineerTunables chiefEngineer, FitTunables fit)
        {
            Economy = economy;
            Factory = factory;
            Pad = pad;
            Design = design;
            Reliability = reliability;
            Jobs = jobs;
            ChiefEngineer = chiefEngineer;
            Fit = fit;
        }

        public EconomyTunables Economy { get; }
        public FactoryTunables Factory { get; }
        public PadTunables Pad { get; }
        public DesignTunables Design { get; }
        public ReliabilityTunables Reliability { get; }
        public JobTunables Jobs { get; }
        public ChiefEngineerTunables ChiefEngineer { get; }
        public FitTunables Fit { get; }
    }
}

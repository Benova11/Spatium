using System.Collections.Generic;
using Spatium.Core.Comms;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The hall's SYSTEMS section (UX living-vehicle §8.1; M6 brief §1–§5): crew; power (wings at 1 AU square to the Sun, the cruise load, the bank,
    /// how long the bank alone lasts, the longest shadow's drain and the generation the target's worst orbit needs, the lowest state of charge
    /// stowed to TLI, the capsule's after the recovery wait); life support (days per pool for the crew, the endurance = min of O₂, water and LiOH,
    /// which runs first); RCS per host (part instance id, kg); comms (antennas, the tier at the target's farthest range); and the checklist facts.
    /// SI: W, J, s, kg; states of charge 0..1.
    /// </summary>
    public sealed class SystemsAnalysis
    {
        public static readonly SystemsAnalysis None = new SystemsAnalysis();

        public int Crew { get; set; }

        public double WingsRated { get; set; }
        public double CruiseLoad { get; set; }
        public double BatteryCapacity { get; set; }
        public double BatteryAlone { get; set; } = double.PositiveInfinity;
        public double LongestShadow { get; set; }
        public double LongestShadowDrain { get; set; }
        public double WorstOrbitGeneration { get; set; }
        public double LowestStowedToTli { get; set; } = 1;
        public double CapsuleAfterRecovery { get; set; } = double.NaN;

        /// <summary>
        /// On an airless surface (the target's Sun elevation e): the load (cruise + surface operations, W), what the wings give with the boom along
        /// the Sun's azimuth (sin ψ = sin e: the worst landed heading) and across it (sin ψ = 1), and how long the bank lasts on the worst heading
        /// from full (s; +∞ when the wings carry the load). Brief §1: the landed heading matters.
        /// </summary>
        public double SurfaceLoad { get; set; }
        public double SurfaceWorstGeneration { get; set; }
        public double SurfaceBestGeneration { get; set; }
        public double SurfaceEnduranceWorstHeading { get; set; } = double.PositiveInfinity;

        /// <summary>Days per pool for the crew: O₂, water, LiOH, food (+∞ for none drawn).</summary>
        public double OxygenDays { get; set; } = double.PositiveInfinity;
        public double WaterDays { get; set; } = double.PositiveInfinity;
        public double LithiumHydroxideDays { get; set; } = double.PositiveInfinity;
        public double FoodDays { get; set; } = double.PositiveInfinity;
        public double EnduranceDays { get; set; } = double.PositiveInfinity;

        /// <summary>The pool that runs out first (0 O₂, 1 water, 2 LiOH; −1 none).</summary>
        public int FirstPool { get; set; } = -1;

        public List<RcsHostLoad> RcsHosts { get; } = new List<RcsHostLoad>();
        public int Omnis { get; set; }
        public int Dishes { get; set; }
        public LinkTier FarthestTier { get; set; }

        public List<SystemsCheck> Checks { get; } = new List<SystemsCheck>();
    }

    /// <summary>One RCS host's load in the design.</summary>
    public readonly struct RcsHostLoad
    {
        public RcsHostLoad(int partInstanceId, double kilograms)
        {
            PartInstanceId = partInstanceId;
            Kilograms = kilograms;
        }

        public int PartInstanceId { get; }
        public double Kilograms { get; }
    }

    /// <summary>A systems checklist fact (UX §8.2; none blocks launch): its kind and the numbers its words need.</summary>
    public readonly struct SystemsCheck
    {
        public SystemsCheck(SystemsCheckKind kind, double value1, double value2 = double.NaN, int part = -1)
        {
            Kind = kind;
            Value1 = value1;
            Value2 = value2;
            Part = part;
        }

        public SystemsCheckKind Kind { get; }
        public double Value1 { get; }
        public double Value2 { get; }
        public int Part { get; }
    }

    /// <summary>The systems checklist's kinds (UX §8.2), the numbers in brackets.</summary>
    public enum SystemsCheckKind
    {
        /// <summary>Caution: endurance (days) under the target's duration (days).</summary>
        EnduranceShort = 1,

        /// <summary>Advisory: endurance within 30 % over the duration (margin days, duration days).</summary>
        EnduranceMarginLow = 2,

        /// <summary>Caution: wings give less than the worst orbit needs (W given, W needed).</summary>
        GenerationShort = 3,

        /// <summary>Caution: no wings and the target outlasts the battery (battery-alone s, duration s).</summary>
        NoGeneration = 4,

        /// <summary>Caution: the longest shadow needs more than the bank holds above its floor (J needed, J usable).</summary>
        ShadowExceedsBattery = 5,

        /// <summary>Caution: on the battery to TLI the state of charge falls under 20 % (lowest 0..1).</summary>
        StowedToTliLow = 6,

        /// <summary>Caution: the capsule's power ends inside the recovery wait (its state of charge after it).</summary>
        CapsuleShortOfRecovery = 7,

        /// <summary>Caution: thrusters with no MMH/NTO in their host (the part).</summary>
        ThrustersWithoutPropellant = 8,

        /// <summary>Caution: on the worst landed heading the bank does not last the surface stay (endurance s, stay s).</summary>
        SurfaceStayShort = 11,

        /// <summary>Advisory: crewed with no transceiver.</summary>
        CrewedNoTransceiver = 9,

        /// <summary>Caution: uncrewed with no link at the target's farthest range.</summary>
        UncrewedNoLink = 10,
    }
}

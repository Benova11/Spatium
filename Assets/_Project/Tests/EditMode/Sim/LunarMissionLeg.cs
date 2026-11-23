namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// One leg of the end-to-end lunar mission (<see cref="LunarMission"/>) as flown: when, the Δv planned and used against the
    /// reference mission's budget line, the propellant left per stage at its end, the outcome, and a bit-exact hash of the universe
    /// at its end (determinism across runs). SI; NaN where a value does not apply (a stage already gone, no plan).
    /// </summary>
    public sealed class LunarMissionLeg
    {
        public LunarMissionLeg(string name, double budget)
        {
            Name = name;
            Budget = budget;
        }

        /// <summary>The leg's name in the report.</summary>
        public string Name { get; }

        /// <summary>The reference mission's Δv budget line for the leg (RM §1.2 as amended by the brief), m/s; NaN for none.</summary>
        public double Budget { get; }

        /// <summary>Simulation time at the leg's start and end, s since J2000.</summary>
        public double Start { get; set; } = double.NaN;

        public double End { get; set; } = double.NaN;

        /// <summary>The Δv planned (the node's, or the program's ideal), m/s.</summary>
        public double Planned { get; set; } = double.NaN;

        /// <summary>The Δv flown: the sensed (non-gravitational) Δv over the burn, m/s.</summary>
        public double Used { get; set; } = double.NaN;

        /// <summary>EXEC's remaining measure at its cut-off (the energy measure for large along-track burns, else Δv_go·û), m/s.</summary>
        public double Residual { get; set; } = double.NaN;

        /// <summary>The orbit at the leg's end about the vehicle's reference body: periapsis and apoapsis above the datum, m.</summary>
        public double Periapsis { get; set; } = double.NaN;

        public double Apoapsis { get; set; } = double.NaN;

        /// <summary>The stage that flew it (words for the report).</summary>
        public string Stage { get; set; } = "";

        /// <summary>The flight program's outcome, or the leg's result in words.</summary>
        public string Outcome { get; set; } = "";

        /// <summary>Propellant left at the leg's end on the second, third, descent and return stages, kg (NaN once the stage is gone).</summary>
        public double SecondStage { get; set; } = double.NaN;

        public double ThirdStage { get; set; } = double.NaN;

        public double Descent { get; set; } = double.NaN;

        public double Return { get; set; } = double.NaN;

        /// <summary>The universe's state hash at the leg's end (<see cref="Core.Support.StateHash"/>).</summary>
        public ulong Hash { get; set; }

        /// <summary>The bus state of charge's lowest and highest over the leg (0..1; NaN without batteries).</summary>
        public double SocMin { get; set; } = double.NaN;

        public double SocMax { get; set; } = double.NaN;

        /// <summary>MMH/NTO left at the leg's end in S2's mount, S3's tank, the return stage and the capsule, kg (NaN once gone).</summary>
        public double RcsS2 { get; set; } = double.NaN;

        public double RcsS3 { get; set; } = double.NaN;

        public double RcsR { get; set; } = double.NaN;

        public double RcsC { get; set; } = double.NaN;

        /// <summary>What else the leg measured, for the report.</summary>
        public string Notes { get; set; } = "";
    }
}

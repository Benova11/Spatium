namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One propulsive stage of a vehicle as it stands now: the engines that burn together, at full throttle, with vacuum
    /// Isp, on the propellant their sections hold (SI). Produced by <see cref="IStageStack"/>.
    /// </summary>
    public readonly struct StageSummary
    {
        public StageSummary(int activation, string engineName, bool burning, double propellantFraction, double deltaV, double burnTime)
        {
            Activation = activation;
            EngineName = engineName;
            Burning = burning;
            PropellantFraction = propellantFraction;
            DeltaV = deltaV;
            BurnTime = burnTime;
        }

        /// <summary>Index in the vehicle's activation list of the activation that ignites these engines (S1 = 0).</summary>
        public int Activation { get; }

        /// <summary>The definition name of the stage's first engine (presentation picks its label from it).</summary>
        public string EngineName { get; }

        /// <summary>True when the engines are ignited now.</summary>
        public bool Burning { get; }

        /// <summary>Propellant left in the stage's sections over their capacity, 0..1.</summary>
        public double PropellantFraction { get; }

        /// <summary>Vacuum Δv by the rocket equation, m/s, carrying everything still attached when the stage burns.</summary>
        public double DeltaV { get; }

        /// <summary>Time to burn the stage's propellant at full throttle, s.</summary>
        public double BurnTime { get; }
    }

    /// <summary>What the vehicle's next activation does (for the "next: separate S1" hint).</summary>
    public readonly struct StageActivation
    {
        public StageActivation(int index, bool ignites, bool separates, bool releases)
        {
            Index = index;
            Ignites = ignites;
            Separates = separates;
            Releases = releases;
        }

        /// <summary>The activation's index; −1 when no activation is left.</summary>
        public int Index { get; }

        public bool Ignites { get; }

        public bool Separates { get; }

        public bool Releases { get; }
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One propulsive stage of a vehicle as it stands now: the engines that burn together, at full throttle, with vacuum
    /// Isp, on the propellant their sections hold (SI). Produced by <see cref="IStageStack"/>.
    /// </summary>
    public readonly struct StageSummary
    {
        public StageSummary(int activation, string engineName, bool burning, double propellantFraction, double deltaV, double burnTime)
            : this(activation, engineName, burning, propellantFraction, deltaV, burnTime, 0.0)
        {
        }

        public StageSummary(int activation, string engineName, bool burning, double propellantFraction, double deltaV, double burnTime, double exhaustVelocity)
        {
            ExhaustVelocity = exhaustVelocity;
            Activation = activation;
            EngineName = engineName;
            Burning = burning;
            PropellantFraction = propellantFraction;
            DeltaV = deltaV;
            BurnTime = burnTime;
        }

        /// <summary>The engines' combined vacuum exhaust velocity F/ṁ, m/s (0 when unknown).</summary>
        public double ExhaustVelocity { get; }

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
            : this(index, ignites, separates, releases, false)
        {
        }

        public StageActivation(int index, bool ignites, bool separates, bool releases, bool dropsRunningEngine)
        {
            Index = index;
            Ignites = ignites;
            Separates = separates;
            Releases = releases;
            DropsRunningEngine = dropsRunningEngine;
        }

        /// <summary>The activation's index; −1 when no activation is left.</summary>
        public int Index { get; }

        public bool Ignites { get; }

        public bool Separates { get; }

        public bool Releases { get; }

        /// <summary>The activation cuts off a section with an engine that is lit now.</summary>
        public bool DropsRunningEngine { get; }

        /// <summary>Separates something and nothing else: no ignition, no clamp release, no lit engine dropped (a fairing).</summary>
        public bool IsPureJettison => Index >= 0 && Separates && !Ignites && !Releases && !DropsRunningEngine;
    }
}

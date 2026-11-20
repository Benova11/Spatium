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
            : this(activation, engineName, burning, propellantFraction, deltaV, burnTime, exhaustVelocity,
                burning ? StageEngineCondition.Running : StageEngineCondition.Ready, -1)
        {
        }

        public StageSummary(int activation, string engineName, bool burning, double propellantFraction, double deltaV, double burnTime,
            double exhaustVelocity, StageEngineCondition condition, int restartsLeft,
            double thrust = 0, double massFlow = 0, double massAtIgnition = 0, double massAtBurnout = 0, double dryMassAtIgnition = 0,
            double spoolTime = 0)
        {
            SpoolTime = spoolTime;
            Thrust = thrust;
            MassFlow = massFlow;
            MassAtIgnition = massAtIgnition;
            MassAtBurnout = massAtBurnout;
            DryMassAtIgnition = dryMassAtIgnition;
            Condition = condition;
            RestartsLeft = restartsLeft;
            ExhaustVelocity = exhaustVelocity;
            Activation = activation;
            EngineName = engineName;
            Burning = burning;
            PropellantFraction = propellantFraction;
            DeltaV = deltaV;
            BurnTime = burnTime;
        }

        /// <summary>
        /// The engines' combined effective exhaust velocity ΣF/Σṁ at the stage's ambient pressure (vacuum in flight), m/s
        /// (0 when unknown).
        /// </summary>
        public double ExhaustVelocity { get; }
        /// <summary>The engines' combined thrust at the stage's ambient pressure and their limited throttle, N (counted engines only).</summary>
        public double Thrust { get; }
        /// <summary>Their combined propellant mass flow at that throttle, kg/s.</summary>
        public double MassFlow { get; }
        /// <summary>Vehicle mass when the stage lights (everything not yet dropped), kg.</summary>
        public double MassAtIgnition { get; }
        /// <summary>Vehicle mass when it burns out, kg.</summary>
        public double MassAtBurnout { get; }
        /// <summary>Dry mass of everything not yet dropped when the stage lights, kg.</summary>
        public double DryMassAtIgnition { get; }
        /// <summary>The slowest of the stage's engines' spool times (0 to full throttle), s.</summary>
        public double SpoolTime { get; }

        /// <summary>Index in the vehicle's activation list of the activation that ignites these engines (S1 = 0).</summary>
        public int Activation { get; }

        /// <summary>The definition name of the stage's first engine (presentation picks its label from it).</summary>
        public string EngineName { get; }

        /// <summary>True when the engines are ignited now.</summary>
        public bool Burning { get; }

        /// <summary>Propellant left in the stage's sections over their capacity, 0..1.</summary>
        public double PropellantFraction { get; }

        /// <summary>Δv by the rocket equation at the stage's ambient pressure (vacuum in flight), m/s, carrying everything still attached when the stage burns.</summary>
        public double DeltaV { get; }

        /// <summary>Time to burn the stage's propellant at full throttle (capped by each engine's thrust limit), s.</summary>
        public double BurnTime { get; }

        /// <summary>
        /// What the stage's engines can still do: <see cref="StageEngineCondition.ShutDown"/> stages count as relit at full
        /// throttle; <see cref="StageEngineCondition.OutOfRestarts"/> and <see cref="StageEngineCondition.FlamedOut"/>
        /// stages have Δv 0 and say why.
        /// </summary>
        public StageEngineCondition Condition { get; }

        /// <summary>
        /// Relights the stage's engines still allow after their next shutdown (the fewest among its engines; before the first
        /// light, the full restart count); −1 when unlimited.
        /// </summary>
        public int RestartsLeft { get; }

        /// <summary>True when the stage can still fire (it has an engine that is running, ready or restartable).</summary>
        public bool CanFire => Condition == StageEngineCondition.Ready || Condition == StageEngineCondition.Running || Condition == StageEngineCondition.ShutDown;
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

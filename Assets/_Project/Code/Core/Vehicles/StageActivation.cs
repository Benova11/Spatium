namespace Spatium.Core.Vehicles
{
    /// <summary>What one activation of a vehicle does (the next one: <see cref="IStageStack.Next"/>; any one: <see cref="IStageActivations"/>).</summary>
    public readonly struct StageActivation
    {
        public StageActivation(int index, bool ignites, bool separates, bool releases)
            : this(index, ignites, separates, releases, false)
        {
        }

        public StageActivation(int index, bool ignites, bool separates, bool releases, bool dropsRunningEngine)
            : this(index, ignites, separates, releases, dropsRunningEngine, -1, 0.0)
        {
        }

        public StageActivation(int index, bool ignites, bool separates, bool releases, bool dropsRunningEngine, int droppedStage, double ignitionSpoolTime,
            bool deploysParachutes = false, double droppedMass = 0.0)
        {
            DroppedMass = droppedMass;
            DeploysParachutes = deploysParachutes;
            Index = index;
            Ignites = ignites;
            Separates = separates;
            Releases = releases;
            DropsRunningEngine = dropsRunningEngine;
            DroppedStage = droppedStage;
            IgnitionSpoolTime = ignitionSpoolTime;
        }

        /// <summary>The activation's index; −1 when no activation is left.</summary>
        public int Index { get; }

        /// <summary>The activation lights engines.</summary>
        public bool Ignites { get; }

        /// <summary>The activation fires a decoupler that has not fired.</summary>
        public bool Separates { get; }

        /// <summary>The activation releases launch clamps still holding.</summary>
        public bool Releases { get; }

        /// <summary>The activation cuts off a section with an engine that is lit now.</summary>
        public bool DropsRunningEngine { get; }

        /// <summary>
        /// The propulsive stage the activation drops: the activation that lit (or lights) an engine in a section it cuts off — the
        /// <see cref="StageSummary.Activation"/> of that stage; −1 when it drops no engine (a shell, or nothing).
        /// </summary>
        public int DroppedStage { get; }

        /// <summary>The slowest spool time (0 to full throttle) of the engines the activation ignites, s; 0 when it ignites none.</summary>
        public double IgnitionSpoolTime { get; }

        /// <summary>The activation asks for the next parachute set (chutes are flown on their own key, not by staging: UX return-and-entry §3).</summary>
        public bool DeploysParachutes { get; }

        /// <summary>
        /// The mass the activation cuts off as the vehicle stands now, kg: the dry mass and tank contents of every section it drops
        /// (0 when it separates nothing). What a burn stops carrying when the activation fires.
        /// </summary>
        public double DroppedMass { get; }

        /// <summary>Separates something and nothing else: no ignition, no clamp release, no lit engine dropped (a fairing).</summary>
        public bool IsPureJettison => Index >= 0 && Separates && !Ignites && !Releases && !DropsRunningEngine;
    }
}

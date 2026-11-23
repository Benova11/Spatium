namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A parachute set's runtime state (saved): its canopy state, the current inflation stage (its start time, the drag area it
    /// fills from and its fill time) and the last step's load. Written only by <c>Recovery.ParachutePhase</c>.
    /// </summary>
    public sealed class ParachuteModuleState : IPartModuleState
    {
        public ParachuteCanopyState State { get; set; }

        /// <summary>Simulation time the current inflation stage began (line stretch, then disreef), s.</summary>
        public double StageStart { get; set; }

        /// <summary>C_D·S at the stage's start, m².</summary>
        public double StageFromArea { get; set; }

        /// <summary>The stage's fill time t_f = n·D₀/v, s.</summary>
        public double StageFillTime { get; set; }

        /// <summary>C_D·S the last step flew, m².</summary>
        public double DragArea { get; set; }

        /// <summary>The set's drag force the last step, N (riser load, all canopies).</summary>
        public double Load { get; set; }

        /// <summary>The largest load so far, N.</summary>
        public double PeakLoad { get; set; }

        /// <summary>Time of line stretch (deployment), s; NaN while packed.</summary>
        public double DeployTime { get; set; } = double.NaN;

        /// <summary>Dynamic pressure at deployment (or when torn), Pa.</summary>
        public double DeployDynamicPressure { get; set; }

        /// <summary>True while the set flies a canopy (reefed or full).</summary>
        public bool IsOut => State == ParachuteCanopyState.Reefed || State == ParachuteCanopyState.Full;
    }
}

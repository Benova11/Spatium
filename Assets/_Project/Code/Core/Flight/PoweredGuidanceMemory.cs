using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The memory of a powered-explicit-guidance burn (UPFG; flight-dynamics brief §A), carried from step to step on the
    /// vehicle's <see cref="ControlInput"/> — guidance services hold no state (rules §11.1). A plain value: the program copies
    /// it, updates the copy and writes it back with its command. <c>default</c> is <see cref="PoweredGuidanceStatus.Idle"/>.
    /// Inertial vectors are in the reference body's frame (SI).
    /// </summary>
    public struct PoweredGuidanceMemory
    {
        public PoweredGuidanceStatus Status;

        /// <summary>The insertion mode in force (<see cref="InsertionMode.Direct"/> or, once latched, <see cref="InsertionMode.ViaApoapsis"/>).</summary>
        public InsertionMode Mode;

        /// <summary>î_h: the target plane's unit normal, frozen when the burn starts (r × v then).</summary>
        public Vector3d PlaneNormal;

        /// <summary>v_go: the velocity the engines still have to add, m/s.</summary>
        public Vector3d VelocityToGo;

        /// <summary>r_grav: gravity's share of the position change over the remaining burn, m.</summary>
        public Vector3d GravityPosition;

        /// <summary>r_bias: the position correction for the thrust direction's turning, m.</summary>
        public Vector3d PositionBias;

        /// <summary>r_d: the cut-off position aimed at, m.</summary>
        public Vector3d DesiredPosition;

        /// <summary>t_go of the last cycle, s.</summary>
        public double TimeToGo;

        /// <summary>The simulation time of the last cycle, s.</summary>
        public double CycleTime;

        /// <summary>λ: the unit reference thrust direction (along v_go) of the last cycle.</summary>
        public Vector3d Lambda;

        /// <summary>λ̇: its rate, 1/s.</summary>
        public Vector3d LambdaRate;

        /// <summary>t_λ: the time at which the steering points along λ, s. The command is unit(λ + λ̇(t − t_λ)).</summary>
        public double LambdaTime;

        /// <summary>The vehicle's sensed Δv at the last cycle, m/s (step 1 subtracts what was sensed since).</summary>
        public Vector3d SensedAtCycle;

        /// <summary>True once the solution has converged: from then on the vehicle steers on it, re-converging included.</summary>
        public bool HasConverged;

        /// <summary>Consecutive cycles that met the convergence test.</summary>
        public int ConvergedCycles;

        /// <summary>Consecutive cycles in which t_go grew.</summary>
        public int GrowingCycles;

        /// <summary>When the solution last started converging afresh (the burn's start or an ignition), s.</summary>
        public double ConvergingSince;

        /// <summary>
        /// The vehicle's stage index at the last powered cycle; <see cref="Unpowered"/> once thrust stopped (a staging gap):
        /// the next powered cycle is an ignition and re-converges.
        /// </summary>
        public int StageIndex;

        /// <summary>Since when (s) the last stage of the plan has been short of |v_go| without a break (<see cref="IsShort"/>).</summary>
        public double ShortSince;

        /// <summary>True while the last stage is short of |v_go| (from <see cref="ShortSince"/>).</summary>
        public bool IsShort;

        /// <summary><see cref="StageIndex"/> through a gap without thrust.</summary>
        public const int Unpowered = -1;
    }
}

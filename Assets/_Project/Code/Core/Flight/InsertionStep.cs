using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One step of the ascent's closed loop (<see cref="IAscentInsertion"/>): the guidance memory to carry on, and what to
    /// fly — the solution's thrust direction once it has converged (else none: the caller holds its open-loop direction), or
    /// the cut-off.
    /// </summary>
    public readonly struct InsertionStep
    {
        public InsertionStep(in PoweredGuidanceMemory memory, bool steers, Vector3d direction)
            : this(in memory, steers, direction, double.NaN, ProgramOutcome.None, 0.0)
        {
        }

        public InsertionStep(in PoweredGuidanceMemory memory, bool steers, Vector3d direction, double shutdownTime, ProgramOutcome verdict, double shortfall)
        {
            Memory = memory;
            Steers = steers;
            Direction = direction;
            ShutdownTime = shutdownTime;
            Verdict = verdict;
            Shortfall = shortfall;
        }

        /// <summary>The cut-off instant inside this step (the shared in-step cut-off, brief §B), s; NaN when the cut was not this step.</summary>
        public double ShutdownTime { get; }

        /// <summary>
        /// Why the closed loop gives up, if it does: <see cref="ProgramOutcome.GuidanceDidNotConverge"/> or
        /// <see cref="ProgramOutcome.InsufficientDeltaV"/> (with <see cref="Shortfall"/>); None otherwise.
        /// </summary>
        public ProgramOutcome Verdict { get; }

        /// <summary>|v_go| beyond the stages' capacity, m/s (with <see cref="ProgramOutcome.InsufficientDeltaV"/>).</summary>
        public double Shortfall { get; }

        public PoweredGuidanceMemory Memory { get; }

        /// <summary>True when <see cref="Direction"/> is the solution's (converged or frozen).</summary>
        public bool Steers { get; }

        /// <summary>The thrust direction to command (inertial unit vector) when <see cref="Steers"/>.</summary>
        public Vector3d Direction { get; }

        /// <summary>True once the engines are to be cut off (and stay off).</summary>
        public bool CutOff => Memory.Status == PoweredGuidanceStatus.CutOff;
    }
}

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
        {
            Memory = memory;
            Steers = steers;
            Direction = direction;
        }

        public PoweredGuidanceMemory Memory { get; }

        /// <summary>True when <see cref="Direction"/> is the solution's (converged or frozen).</summary>
        public bool Steers { get; }

        /// <summary>The thrust direction to command (inertial unit vector) when <see cref="Steers"/>.</summary>
        public Vector3d Direction { get; }

        /// <summary>True once the engines are to be cut off (and stay off).</summary>
        public bool CutOff => Memory.Status == PoweredGuidanceStatus.CutOff;
    }
}

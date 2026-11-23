using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The memory of ASCENT from a surface (<see cref="SurfaceAscentProgram"/>), carried on the vehicle's
    /// <see cref="FlightProgramState.SurfaceAscent"/> (saved; the powered-guidance solution is <see cref="FlightProgramState.Guidance"/>).
    /// A plain value; <c>default</c> is "not run yet" (<see cref="Phase"/> None). Inertial vectors in the body's frame (SI).
    /// <para>The program's needs are state (M5 T4 brief: the staging prompt rules are another task's): <see cref="WantsIgnition"/> — the
    /// departing stage's engines are to be lit ahead of their turn with the stage below attached; <see cref="WantsRelease"/> — its thrust
    /// has reached the release T/W and the stage below is still attached; <see cref="ThrustToWeight"/> now.</para>
    /// </summary>
    public struct SurfaceAscentMemory
    {
        /// <summary><see cref="ProgramPhase.SurfaceLiftOff"/> … <see cref="ProgramPhase.SurfaceCutOff"/>; None before the first run.</summary>
        public ProgramPhase Phase;

        /// <summary>The body lifted off from.</summary>
        public BodyId Body;

        /// <summary>The target plane's unit normal (inertial), fixed at lift-off by the plane rule.</summary>
        public Vector3d PlaneNormal;

        /// <summary>The activation that releases the stage left below (−1: none — the vehicle stands on its own stage).</summary>
        public int ReleaseActivation;

        /// <summary>The activation whose engines fly the ascent.</summary>
        public int IgnitionActivation;

        /// <summary>The departing stage's mass (what the release leaves flying), kg — for its T/W before the release.</summary>
        public double DepartingMass;

        /// <summary>The departing engines are to be lit now (ahead of their turn).</summary>
        public bool WantsIgnition;

        /// <summary>The departing stage's T/W has reached the release value and the stage below is attached: release it.</summary>
        public bool WantsRelease;

        /// <summary>The departing stage's thrust-to-weight now (local gravity).</summary>
        public double ThrustToWeight;

        /// <summary>When the engines were found lit, and when the stage below was released, s (NaN before).</summary>
        public double IgnitionTime, ReleaseTime;

        /// <summary>When the guided insertion cut the engines, s (NaN before).</summary>
        public double CutOffTime;

        /// <summary>Δv spent since lift-off (Σ |Δ sensed| per step), m/s, and the sensed Δv at the last step.</summary>
        public double DeltaVUsed;

        public Vector3d SensedLast;
    }
}

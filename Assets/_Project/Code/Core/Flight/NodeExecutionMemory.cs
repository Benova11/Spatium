using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The memory of the EXEC program (<see cref="NodeExecutionProgram"/>), carried from step to step on the vehicle's
    /// <see cref="FlightProgramState.Execution"/> (saved) — the program keeps no state (rules §11.1). A plain value; <c>default</c> is "not
    /// run yet" (<see cref="Phase"/> None). Inertial vectors are in <see cref="Body"/>'s BCI frame (SI).
    /// </summary>
    public struct NodeExecutionMemory
    {
        /// <summary>The phase (<see cref="ProgramPhase.ExecOrient"/> … <see cref="ProgramPhase.ExecCutOff"/>); None before the first run.</summary>
        public ProgramPhase Phase;

        /// <summary>The plan node being flown (its id; the plan may renumber, the id is stable).</summary>
        public int NodeId;

        /// <summary>The body whose inertial frame the burn vector is in (the node's anchor body).</summary>
        public BodyId Body;

        /// <summary>The node's Δv as an inertial vector (brief §B: hold the inertial node vector), m/s.</summary>
        public Vector3d DeltaV;

        /// <summary>The node's (prograde, normal, radial) basis at its anchor, for the residual's components.</summary>
        public Vector3d Prograde, Normal, Radial;

        /// <summary>The planned post-node specific orbital energy ε = v²/2 − μ/r, J/kg (the energy cut-off's target).</summary>
        public double PlannedEnergy;

        /// <summary>μ of <see cref="Body"/>, m³/s².</summary>
        public double GravitationalParameter;

        /// <summary>True when the burn cuts off on the planned energy (|Δv| over the threshold, along-track enough); else on Δv_go·û.</summary>
        public bool EnergyCutOff;

        /// <summary>t_n − t½: when the engine lights, s (brief §B).</summary>
        public double IgnitionTime;

        /// <summary>The sensed Δv when the burn started (Δv_go = Δv_node − (sensed − this)), m/s.</summary>
        public Vector3d SensedAtIgnition;

        /// <summary>When the throttle was first opened for the burn (or a staged stage's thrust was awaited), s.</summary>
        public double ThrottleOpenedAt;

        /// <summary>The cut-off instant commanded inside a step, s.</summary>
        public double CutOffTime;

        /// <summary>The remaining Δv at the last step, m/s (the cut-off criterion's own measure).</summary>
        public double Remaining;

        /// <summary>In STAGE: the activation index of the stage that ran dry.</summary>
        public int DryStage;

        /// <summary>The direction the burn steers along (unit, inertial): the remaining Δv's, zero before ignition.</summary>
        public Vector3d Steering;

        /// <summary>True once the steering is frozen for the cut-off (less than the freeze time of thrust left).</summary>
        public bool SteeringFrozen;

        /// <summary>The thrust line in the vehicle frame, filtered over the freeze window (the sensed acceleration; S5 T9 A8): the trimmed thrust axis.</summary>
        public Vector3d ThrustAxis;
    }
}

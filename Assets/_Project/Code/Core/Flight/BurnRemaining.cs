using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one home of "how much of the node is left" (brief §B "Cut-off, fixed vector"), pure: from EXEC's memory and the
    /// vehicle's state and sensed Δv.
    /// <list type="bullet">
    /// <item>Δv_go = Δv_node − (S − S_ignition), the inertial vector still to add (before ignition, the whole node).</item>
    /// <item>The remaining measure along û = unit(Δv_node): on Δv_go·û; or, for an energy cut-off, the energy-equivalent Δv to go
    /// (ε_plan − ε)/|v| (signed with v·û; ε = v²/2 − μ/r) — with an energy cut-off the sensed |Δv| passes the node's Δv some
    /// 62 m/s before cut-off on TLI (the gravity loss it recovers), so a gauge on |Δv_node − sensed| would run past zero; this
    /// one reaches 0 at the planned post-node energy. The cut-off itself solves the exact quadratic
    /// (<see cref="NeededAlongNose"/>).</item>
    /// <item>The remaining vector shown on the ADI and reported as the residual: Δv_go with its along-û part replaced by that
    /// measure — so it is the measure along the burn, plus whatever was burnt across it.</item>
    /// </list>
    /// </summary>
    public static class BurnRemaining
    {
        /// <summary>The cut-off measure, m/s (positive while short of the target, negative past it).</summary>
        public static double Along(in NodeExecutionMemory memory, Vector3d position, Vector3d velocity, Vector3d sensed)
        {
            Vector3d unit = memory.DeltaV.Normalized;
            if (memory.EnergyCutOff)
            {
                double energy = 0.5 * velocity.SqrMagnitude - memory.GravitationalParameter / position.Magnitude;
                double speed = velocity.Magnitude * System.Math.Sign(Vector3d.Dot(velocity, unit));
                return speed != 0 ? (memory.PlannedEnergy - energy) / speed : 0.0;
            }

            return Vector3d.Dot(ToGo(in memory, sensed), unit);
        }

        /// <summary>Δv_go = Δv_node − (sensed − sensed at ignition), m/s, inertial; the node's Δv before ignition.</summary>
        public static Vector3d ToGo(in NodeExecutionMemory memory, Vector3d sensed) =>
            IsIgnited(in memory) ? memory.DeltaV - (sensed - memory.SensedAtIgnition) : memory.DeltaV;

        /// <summary>The remaining vector (UX §4.2 ADI marker; the residual): Δv_go across û plus the cut-off measure along it, m/s.</summary>
        public static Vector3d Vector(in NodeExecutionMemory memory, Vector3d position, Vector3d velocity, Vector3d sensed)
        {
            Vector3d unit = memory.DeltaV.Normalized;
            Vector3d toGo = ToGo(in memory, sensed);
            return toGo - unit * Vector3d.Dot(toGo, unit) + unit * Along(in memory, position, velocity, sensed);
        }

        /// <summary>
        /// The Δv still to burn along the nose <paramref name="nose"/> to meet the cut-off target, m/s — what the cut-off forecast is
        /// compared with: on Δv_go, (Δv_go·û)/(n̂·û); on the energy, the root D of (v + D·n̂)²/2 − v²/2 = ε_plan − ε nearest 0,
        /// D = −w + sgn(w)·√(w² + 2Δε) with w = v·n̂ (the energy grows as v·Δv + Δv²/2; gravity leaves ε as it is).
        /// </summary>
        public static double NeededAlongNose(in NodeExecutionMemory memory, Vector3d position, Vector3d velocity, Vector3d sensed, Vector3d nose)
        {
            if (memory.EnergyCutOff)
            {
                double gap = memory.PlannedEnergy - (0.5 * velocity.SqrMagnitude - memory.GravitationalParameter / position.Magnitude);
                double w = Vector3d.Dot(velocity, nose);
                double discriminant = w * w + 2.0 * gap;
                return discriminant > 0 ? -w + System.Math.Sign(w) * System.Math.Sqrt(discriminant) : -w;
            }

            double gain = Vector3d.Dot(nose, memory.DeltaV.Normalized);
            return gain > 0 ? Along(in memory, position, velocity, sensed) / gain : double.PositiveInfinity;
        }

        /// <summary>
        /// A node's remaining Δv by its burn record (<see cref="Planning.NodeBurnRecord"/>, whoever flies it): Δv_node − (sensed − sensed at
        /// the start) once the record covers the node, the whole <paramref name="nodeDeltaV"/> before, m/s inertial. The same baseline as
        /// EXEC's (its ignition seeds the record), so a take-over mid-burn continues the count. Once the record's credit window has closed
        /// the sensed Δv counts only up to the close (<see cref="Planning.NodeBurnRecord.Credited"/>).
        /// </summary>
        public static Vector3d SinceStart(int nodeId, Vector3d nodeDeltaV, Vector3d sensed, in Planning.NodeBurnRecord record) =>
            record.Covers(nodeId) ? nodeDeltaV - record.Credited(sensed) : nodeDeltaV;

        /// <summary>True once the burn has started (the phases from BURN on).</summary>
        public static bool IsIgnited(in NodeExecutionMemory memory) =>
            memory.Phase == ProgramPhase.ExecBurn || memory.Phase == ProgramPhase.ExecStage || memory.Phase == ProgramPhase.ExecTrim
            || memory.Phase == ProgramPhase.ExecCutOff;
    }
}

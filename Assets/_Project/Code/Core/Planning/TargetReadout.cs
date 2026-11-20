using Spatium.Core.Bodies;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The target read-out (UX §12 "Target"), an immutable value. SI; angles in radians; times are durations from the
    /// instant it was computed for. NaN where a field does not apply (the target does not orbit the vehicle's reference body,
    /// or a node lies on an open path behind the vehicle).
    /// </summary>
    public readonly struct TargetReadout
    {
        public TargetReadout(
            TargetKind kind,
            BodyId body,
            bool isReferenceBody,
            double distance,
            double relativeInclination,
            bool hasPhaseAngle,
            double phaseAngle,
            double timeToAscendingNode,
            double timeToDescendingNode,
            double planeChangeAtAscendingNode,
            double planeChangeAtDescendingNode)
        {
            Kind = kind;
            Body = body;
            IsReferenceBody = isReferenceBody;
            Distance = distance;
            RelativeInclination = relativeInclination;
            HasPhaseAngle = hasPhaseAngle;
            PhaseAngle = phaseAngle;
            TimeToAscendingNode = timeToAscendingNode;
            TimeToDescendingNode = timeToDescendingNode;
            PlaneChangeAtAscendingNode = planeChangeAtAscendingNode;
            PlaneChangeAtDescendingNode = planeChangeAtDescendingNode;
        }

        /// <summary><c>target.kind</c>.</summary>
        public TargetKind Kind { get; }

        /// <summary><c>target.id</c> (the name comes from the body catalog).</summary>
        public BodyId Body { get; }

        /// <summary><c>target.is_ref_body</c>: the target is the vehicle's reference body (encounter rows hide).</summary>
        public bool IsReferenceBody { get; }

        /// <summary><c>target.distance_m</c>: vehicle to target centre, m.</summary>
        public double Distance { get; }

        /// <summary><c>target.rel_inclination_rad</c>: angle between the vehicle's orbit plane and the target's, rad in [0, π].</summary>
        public double RelativeInclination { get; }

        /// <summary>True when <see cref="PhaseAngle"/> applies (the target orbits the vehicle's reference body).</summary>
        public bool HasPhaseAngle { get; }

        /// <summary>
        /// <c>target.phase_angle_rad</c>: the target's lead over the vehicle, measured about the reference body in the
        /// vehicle's orbit plane in its direction of motion (target projected into that plane), rad in [0, 2π). The brief §C
        /// "Moon lead at TLI φ" (132.83° for the free return).
        /// </summary>
        public double PhaseAngle { get; }

        /// <summary><c>target.rel_an_time_s</c>: time until the vehicle crosses the target's plane northward (relative AN), s.</summary>
        public double TimeToAscendingNode { get; }

        /// <summary><c>target.rel_dn_time_s</c>: time until the relative descending node, s.</summary>
        public double TimeToDescendingNode { get; }

        /// <summary>
        /// <c>target.plane_change_dv_at_node_mps</c> at the relative AN: Δv = 2·v_h·sin(Δi/2), v_h the horizontal speed there
        /// (rotating the velocity about the radius; Vallado, <i>Fundamentals of Astrodynamics</i> §6.4), m/s.
        /// </summary>
        public double PlaneChangeAtAscendingNode { get; }

        /// <summary>The same at the relative DN, m/s.</summary>
        public double PlaneChangeAtDescendingNode { get; }
    }
}

using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The contact force laws (M4 brief §D, §H), pure functions of one point's state. s is the penetration along the ground
    /// normal and ṡ = −v·n its rate (positive while pressing in); dt the step; the point's masses (<see cref="ContactMass"/>):
    /// its share M/n of the vehicle and its apparent mass m_app along the normal. Every element is a penalty spring-damper with
    /// no tension, its stiffness capped at m_app·ω_max² and its damping at m_app/dt (<see cref="ContactLaws"/>).
    /// </summary>
    public static class ContactForces
    {
        /// <summary>
        /// The masses a contact point works against (normal direction): its <see cref="ContactMass.Share"/> M/n of the vehicle,
        /// and its <see cref="ContactMass.Apparent"/> mass (<see cref="EffectiveMass"/>), never more than the share.
        /// </summary>
        public static ContactMass Masses(Vector3d arm, Vector3d normal, double inverseMass, in Matrix3d inverseInertia, int points) =>
            new ContactMass(1.0 / (points * inverseMass), EffectiveMass(arm, normal, inverseMass, in inverseInertia, points));

        /// <summary>
        /// The mass a point's share of the contact sees along a direction: the rigid body's apparent mass at arm ρ from its centre
        /// of mass along unit d, 1/(1/M + (ρ×d)·J⁻¹(ρ×d)) (the impulse that changes the point's velocity along d by 1 m/s), shared
        /// over the <paramref name="points"/> in contact. Vehicle frame throughout. Using the translational mass alone overstates it
        /// for a point below a tall centre of mass (rocking), and a velocity clamp built on it would overshoot.
        /// </summary>
        public static double EffectiveMass(Vector3d arm, Vector3d direction, double inverseMass, in Matrix3d inverseInertia, int points)
        {
            Vector3d lever = Vector3d.Cross(arm, direction);
            return 1.0 / (points * (inverseMass + Vector3d.Dot(lever, inverseInertia * lever)));
        }

        /// <summary>
        /// A leg's pad: F = max(0, k·min(s, stroke) + c·ṡ + bump), with the bump stop k_b(s − stroke) + c_b·ṡ once s passes the
        /// stroke (c_b = 2ζ_b√(k_b·M/n)). Returns F ≥ 0, N; <paramref name="compression"/> = min(s, stroke).
        /// </summary>
        public static double Leg(LandingLegModuleDefinition leg, double depth, double rate, in ContactMass mass, double dt, ContactLaws laws,
            out double compression, out bool bottomed)
        {
            compression = System.Math.Min(depth, leg.Stroke);
            bottomed = depth >= leg.Stroke;
            double stiffnessCap = mass.Apparent * laws.MaxContactFrequency * laws.MaxContactFrequency;
            double spring = System.Math.Min(leg.SpringStiffness, stiffnessCap) * compression;
            double damping = leg.Damping;
            if (bottomed)
            {
                double bump = System.Math.Min(laws.BumpStopStiffness, stiffnessCap);
                spring += bump * (depth - leg.Stroke);
                damping += 2.0 * laws.BumpStopDampingRatio * System.Math.Sqrt(bump * mass.Share);
            }

            return System.Math.Max(0.0, spring + System.Math.Min(damping, mass.Apparent / dt) * rate);
        }

        /// <summary>
        /// A hull rim point: F = max(0, k·s + c·ṡ) with k = min(k_rim, m_app·ω_max²) and c = min(2ζ√(k·M/n), m_app/dt): the damping
        /// ratio holds for the points' common (bounce) mode, the caps for the point's own apparent mass (rocking), N.
        /// </summary>
        public static double Hull(double depth, double rate, in ContactMass mass, double dt, ContactLaws laws)
        {
            double k = System.Math.Min(laws.HullStiffness, mass.Apparent * laws.MaxContactFrequency * laws.MaxContactFrequency);
            double c = System.Math.Min(2.0 * laws.HullDampingRatio * System.Math.Sqrt(k * mass.Share), mass.Apparent / dt);
            return System.Math.Max(0.0, k * depth + c * rate);
        }

        /// <summary>
        /// Coulomb friction, regularised as a stick spring ("bristle"): while it holds, a point is tied to its anchor on the
        /// ground by F_t = −k_t·δ − c_t·v_t (δ the tangential offset from the anchor, v_t the tangential slip; k_t = m·ω_s²,
        /// c_t = min(2ζ_s√(k_t·m), m/dt) on the point's apparent tangential mass m); past μF_n it slides at F_t = μF_n along
        /// that direction (the caller then moves the anchor to keep k_t|δ| = μF_n). A point at rest on a slope below the
        /// friction angle stays put (a velocity-level clamp alone, brief §D, lets a coupled rigid body creep: a pad below a tall
        /// centre of mass stops by pitching, not by holding the body). Returns F_t, N; <paramref name="stiffness"/> is k_t.
        /// </summary>
        public static Vector3d Friction(Vector3d offset, Vector3d slip, double normalForce, double tangentialMass, double dt, ContactLaws laws,
            out double stiffness, out bool sliding)
        {
            stiffness = tangentialMass * laws.StickFrequency * laws.StickFrequency;
            double damping = System.Math.Min(2.0 * laws.StickDampingRatio * System.Math.Sqrt(stiffness * tangentialMass), tangentialMass / dt);
            Vector3d force = offset * -stiffness - slip * damping;
            double limit = laws.Friction * normalForce;
            double size = force.Magnitude;
            sliding = size > limit;
            return sliding ? (size > 0 ? force * (limit / size) : Vector3d.Zero) : force;
        }
    }
}

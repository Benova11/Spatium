using System;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The contact force laws' tunables (M4 brief §D, §H), one home; the leg's own spring and damper are leg data.
    /// <para><b>Stability at the fixed step</b> (brief §H): the force is held over the step (explicit), which feeds in ≈ ½k v² dt²
    /// per step against c v² dt removed — dissipative while ζ ≥ ω·dt/4. Every element is therefore capped on the apparent mass
    /// m_app its point sees (the rigid body's 1/(1/M + (ρ×d)·J⁻¹(ρ×d)), shared over the n loaded points: smaller than M/n for a
    /// point under a tall centre of mass, which rocks): k ≤ m_app·<see cref="MaxContactFrequency"/>² (rule 1, ω·dt ≤ 0.5 at
    /// 50 Hz) and c ≤ m_app/dt (an explicit damper never reverses the velocity it acts on). Neither cap touches the reference
    /// lander's legs (28.9 t: ω·dt 0.074); they keep a light part on a stiff rim stable.</para>
    /// </summary>
    public sealed class ContactLaws
    {
        public ContactLaws(
            double hullStiffness,
            double hullDampingRatio,
            double bumpStopStiffness,
            double bumpStopDampingRatio,
            double friction,
            double maxContactFrequency,
            double stickFrequency,
            double stickDampingRatio)
        {
            if (!(stickFrequency > 0) || !(stickDampingRatio >= 0)) throw new ArgumentOutOfRangeException(nameof(stickFrequency));
            StickFrequency = stickFrequency;
            StickDampingRatio = stickDampingRatio;
            if (!(hullStiffness > 0) || !(bumpStopStiffness > 0) || !(maxContactFrequency > 0)) throw new ArgumentOutOfRangeException(nameof(hullStiffness));
            if (!(hullDampingRatio >= 0) || !(bumpStopDampingRatio >= 0) || !(friction >= 0)) throw new ArgumentOutOfRangeException(nameof(friction));
            HullStiffness = hullStiffness;
            HullDampingRatio = hullDampingRatio;
            BumpStopStiffness = bumpStopStiffness;
            BumpStopDampingRatio = bumpStopDampingRatio;
            Friction = friction;
            MaxContactFrequency = maxContactFrequency;
        }

        /// <summary>
        /// The design values (brief §D/§H): hull rim k 2e6 N/m at ζ 0.5; leg bump stop k 1e6 N/m at ζ 0.5; Coulomb μ 0.6
        /// (regolith on aluminium pads, uncertain); ω_max 25 rad/s = 0.5/dt at 50 Hz; the stick spring at ω_max/2, critically damped.
        /// </summary>
        public static ContactLaws Default => new ContactLaws(2.0e6, 0.5, 1.0e6, 0.5, 0.6, 25.0, 12.5, 1.0);

        /// <summary>Penalty stiffness of a hull rim point, N/m.</summary>
        public double HullStiffness { get; }

        /// <summary>Damping ratio of a hull rim point (c = 2ζ√(k·m_eff)).</summary>
        public double HullDampingRatio { get; }

        /// <summary>A leg's bump stop at the end of its stroke, N/m.</summary>
        public double BumpStopStiffness { get; }

        /// <summary>Damping ratio of the bump stop.</summary>
        public double BumpStopDampingRatio { get; }

        /// <summary>Coulomb friction coefficient μ of every ground contact (one home: the brief gives one value for regolith and pads).</summary>
        public double Friction { get; }

        /// <summary>
        /// The natural frequency of a sticking point's tangential spring on its apparent mass, rad/s (k_t = m_app·ω_s²; see
        /// <see cref="ContactForces.Friction"/>).
        /// </summary>
        public double StickFrequency { get; }

        /// <summary>Damping ratio of the stick spring.</summary>
        public double StickDampingRatio { get; }

        /// <summary>The highest contact natural frequency allowed, rad/s (stiffness cap k ≤ m_eff·ω²).</summary>
        public double MaxContactFrequency { get; }
    }
}

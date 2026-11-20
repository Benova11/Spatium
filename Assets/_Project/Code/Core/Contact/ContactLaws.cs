using System;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The contact force laws' tunables (M4 brief §D, §H), one home; the leg's own spring and damper are leg data.
    /// <para><b>Stability at the fixed step</b> (brief §H): the force is held over the step (explicit), which feeds in ≈ ½k v² dt²
    /// per step against c v² dt removed — dissipative while ζ ≥ ω·dt/4. Every element is therefore built on an effective mass
    /// m_eff = M/n (the vehicle's mass shared over its n loaded points) with k ≤ m_eff·<see cref="MaxContactFrequency"/>²
    /// (rule 1, ω·dt ≤ 0.5 at 50 Hz) and c ≤ m_eff/dt (an explicit damper never reverses the velocity it acts on). Neither cap
    /// touches the reference lander (28.9 t: legs ω·dt 0.074, hull 0.17); both keep a light part on a stiff rim stable.</para>
    /// </summary>
    public sealed class ContactLaws
    {
        public ContactLaws(
            double hullStiffness,
            double hullDampingRatio,
            double bumpStopStiffness,
            double bumpStopDampingRatio,
            double friction,
            double maxContactFrequency)
        {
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
        /// (regolith on aluminium pads, uncertain); ω_max 25 rad/s = 0.5/dt at 50 Hz.
        /// </summary>
        public static ContactLaws Default => new ContactLaws(2.0e6, 0.5, 1.0e6, 0.5, 0.6, 25.0);

        /// <summary>Penalty stiffness of a hull rim point, N/m.</summary>
        public double HullStiffness { get; }

        /// <summary>Damping ratio of a hull rim point (c = 2ζ√(k·m_eff)).</summary>
        public double HullDampingRatio { get; }

        /// <summary>A leg's bump stop at the end of its stroke, N/m.</summary>
        public double BumpStopStiffness { get; }

        /// <summary>Damping ratio of the bump stop.</summary>
        public double BumpStopDampingRatio { get; }

        /// <summary>
        /// Coulomb friction coefficient μ of every ground contact (one home: the brief gives one value for regolith and pads).
        /// Velocity-clamped: F_t = −min(μF_n, m_eff|v_t|/dt)·v̂_t, so it never reverses the slip within a step.
        /// </summary>
        public double Friction { get; }

        /// <summary>The highest contact natural frequency allowed, rad/s (stiffness cap k ≤ m_eff·ω²).</summary>
        public double MaxContactFrequency { get; }
    }
}

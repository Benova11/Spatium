using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// What the force-producing phases add up during one step, consumed and cleared by the Integration phase (not saved).
    /// </summary>
    public sealed class ForceAccumulator
    {
        /// <summary>Net non-gravitational force through the centre of mass, N, inertial (BCI) axes. Held over the step.</summary>
        public Vector3d Force { get; set; }

        /// <summary>Net torque about the centre of mass, N·m, vehicle frame. Held over the step.</summary>
        public Vector3d Torque { get; set; }

        /// <summary>Gravitational acceleration at the step's start, m/s², BCI (written by the Gravity phase).</summary>
        public Vector3d GravityAcceleration { get; set; }

        /// <summary>Mass expelled this step, kg (written by propulsion before integration; for the step's mean mass).</summary>
        public double MassExpelled { get; set; }

        /// <summary>
        /// The same forces part by part (thrust per engine, aerodynamic force per part; vehicle frame) for the structural
        /// model. Kept past <see cref="Clear"/>: the records clear themselves when the next step adds its first one.
        /// </summary>
        public PartForceRecords Parts { get; } = new PartForceRecords();

        /// <summary>Clears the per-step sums (gravity is overwritten each step; <see cref="Parts"/> renews itself).</summary>
        public void Clear()
        {
            Force = Vector3d.Zero;
            Torque = Vector3d.Zero;
            MassExpelled = 0;
        }
    }
}

using System;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Attitude-control thrusters on a stage (immutable; SI): <see cref="Blocks"/> blocks spaced evenly round a ring of
    /// <see cref="Radius"/> at <see cref="Height"/> on the part's axis (part frame; the first block on the part's +X), each block a
    /// pair firing ± along the part's axis and a pair firing ± across it, round the vehicle's roll axis, every nozzle
    /// <see cref="Thrust"/>. A single block (an RCS quad on its own part) is one block of radius 0 at the part's origin.
    /// <para>Torque from geometry, about the vehicle's centre of mass c: block k at r_k (from c) gives the columns
    /// b_axial = r_k × â·F and b_across = r_k × t̂_k·F (t̂_k across the roll axis, perpendicular to r_k's lateral part); the
    /// largest torque about each vehicle axis is Σ|b·e_i|. A ring of N ≥ 4 blocks of radius R at an axial distance L from c thus
    /// gives roll N·F·R and pitch or yaw F·(R·Σ|sin φ_k| + L·Σ|cos φ_k|) (2F(R + L) for four).</para>
    /// <para>Stated simplifications: the pairs fire as pure couples (the net force of the across-firing pairs and translation are
    /// not modelled), and each axis's limit is independent of the others.</para>
    /// <para>Propellant (M6 brief §5, <see cref="Propulsion"/>): a torque τ about axis i takes thrust |τ|·(Nᵢ·F/τ_max,i) — Nᵢ the nozzles
    /// whose columns reach that axis (<see cref="ThrustAbout"/>) — at the steady I_sp, from the host's tanks.</para>
    /// </summary>
    public sealed class AttitudeThrusterModuleDefinition : IControlTorqueModule
    {
        public AttitudeThrusterModuleDefinition(int blocks, double thrust, double radius, double height, RcsPropulsion propulsion = null)
        {
            Propulsion = propulsion ?? RcsPropulsion.Free;
            if (blocks < 1) throw new ArgumentOutOfRangeException(nameof(blocks));
            if (!(thrust >= 0)) throw new ArgumentOutOfRangeException(nameof(thrust));
            if (!(radius >= 0)) throw new ArgumentOutOfRangeException(nameof(radius));
            if (double.IsNaN(height) || double.IsInfinity(height)) throw new ArgumentOutOfRangeException(nameof(height));
            Blocks = blocks;
            Thrust = thrust;
            Radius = radius;
            Height = height;
        }

        /// <summary>Thruster blocks round the ring.</summary>
        public int Blocks { get; }

        /// <summary>Thrust of each nozzle, N.</summary>
        public double Thrust { get; }

        /// <summary>The ring's radius about the part's axis, m.</summary>
        public double Radius { get; }

        /// <summary>The ring's position along the part's axis (part frame Z), m.</summary>
        public double Height { get; }

        public bool HasControlTorque => Thrust > 0;

        /// <summary>What the thrusters burn and from which host order (<see cref="RcsPropulsion.Free"/>: nothing).</summary>
        public RcsPropulsion Propulsion { get; }

        public Vector3d TorqueAbout(Vector3d partPosition, QuaternionD partRotation, Vector3d centreOfMass)
        {
            Vector3d axial = partRotation.Rotate(Vector3d.UnitZ);
            Vector3d sum = Vector3d.Zero;
            for (int k = 0; k < Blocks; k++)
            {
                double angle = 2 * System.Math.PI * k / Blocks;
                Vector3d local = new Vector3d(Radius * System.Math.Cos(angle), Radius * System.Math.Sin(angle), Height);
                Vector3d r = partPosition + partRotation.Rotate(local) - centreOfMass;
                sum += Abs(Vector3d.Cross(r, axial) * Thrust);

                // Across: perpendicular to the roll axis (vehicle Z) and to the block's offset from it.
                var lateral = new Vector3d(r.X, r.Y, 0);
                double offset = lateral.Magnitude;
                if (offset > 1e-9)
                {
                    Vector3d across = Vector3d.Cross(Vector3d.UnitZ, lateral) / offset;
                    sum += Abs(Vector3d.Cross(r, across) * Thrust);
                }
            }

            return sum;
        }

        /// <summary>
        /// Per vehicle axis, Nᵢ·F: the summed thrust of every nozzle whose torque column reaches that axis (so a torque τ about it takes
        /// thrust |τ|·Nᵢ·F/τ_max,i), N.
        /// </summary>
        public Vector3d ThrustAbout(Vector3d partPosition, QuaternionD partRotation, Vector3d centreOfMass)
        {
            Vector3d axial = partRotation.Rotate(Vector3d.UnitZ);
            Vector3d sum = Vector3d.Zero;
            for (int k = 0; k < Blocks; k++)
            {
                double angle = 2 * System.Math.PI * k / Blocks;
                Vector3d local = new Vector3d(Radius * System.Math.Cos(angle), Radius * System.Math.Sin(angle), Height);
                Vector3d r = partPosition + partRotation.Rotate(local) - centreOfMass;
                sum += Reach(Vector3d.Cross(r, axial));
                var lateral = new Vector3d(r.X, r.Y, 0);
                double offset = lateral.Magnitude;
                if (offset > 1e-9)
                {
                    sum += Reach(Vector3d.Cross(r, Vector3d.Cross(Vector3d.UnitZ, lateral) / offset));
                }
            }

            return sum;
        }

        Vector3d Reach(Vector3d arm) => new Vector3d(System.Math.Abs(arm.X) > 1e-9 ? Thrust : 0, System.Math.Abs(arm.Y) > 1e-9 ? Thrust : 0,
            System.Math.Abs(arm.Z) > 1e-9 ? Thrust : 0);

        public IPartModuleState CreateState() => PassiveModuleState.Instance;

        static Vector3d Abs(Vector3d v) => new Vector3d(System.Math.Abs(v.X), System.Math.Abs(v.Y), System.Math.Abs(v.Z));
    }
}

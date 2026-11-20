using System;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// Connection loads of a rigid vehicle by free-body cuts (ADR-0018). Everything is in the vehicle frame, about the
    /// vehicle's centre of mass O; ρ is a position relative to O.
    /// <para><b>Motion.</b> The vehicle moves as one rigid body with angular velocity ω and, gravity left out of both sides
    /// (it acts on every element in proportion to its mass, so it loads nothing in free flight), the <i>proper</i>
    /// acceleration a = F/M of its centre of mass and α = J⁻¹(τ − ω × Jω), F and τ the step's non-gravitational force and
    /// torque about O (<see cref="ForceAccumulator"/>). An element at ρ accelerates by a + α × ρ + ω × (ω × ρ). A held vehicle
    /// (<see cref="IVehicleHold"/>: clamped on the pad, landed) does not accelerate with gravity: a = −g (the support's
    /// proper acceleration), α = 0, and the support reaction R = M·a − F, with the moment Jα + ω × Jω − τ, is an external
    /// load on the <i>support parts</i> (<see cref="IVehicleSupport"/>: the clamping parts, else the parts at the vehicle's
    /// lowest point) — shared in proportion to their mass, R acting at each one's centre of mass (a stack standing on its bottom part carries its whole weight
    /// down to it; a stack lying on its side is supported along its length).</para>
    /// <para><b>Cut.</b> For the sub-tree S on the child side of a connection, with the connection point c (ρ_c) from
    /// <see cref="ConnectionGeometry"/>: the force the parent side applies to S is F_c = Ṗ_S − F_S and the moment about c is
    /// M_c = (Ḣ_S − N_S) − ρ_c × F_c, where Ṗ_S = m_S·a + α × s_S + ω × (ω × s_S) and Ḣ_S = s_S × a + J_S·α + ω × (J_S·ω)
    /// are the rate of change of S's momentum and of its angular momentum about O (s_S = Σmρ its first moment, J_S its
    /// inertia about O — each element's own inertia plus the parallel-axis term), and F_S, N_S the external force on S and
    /// its moment about O. External loads are the per-part records (thrust, aerodynamics; <see cref="PartForceRecords"/>)
    /// on their parts; what the totals hold beyond the records (reaction-wheel torque) acts on the root part, which no cut
    /// isolates. The sums are accumulated in one pass from the leaves up (children follow their parents in the part list):
    /// O(parts), allocation-free once warm. Propellant counts where the mass model puts it (settled aft in its tank).</para>
    /// <para><b>Components</b> at c, with n the unit axis from the parent side into the child: axial F_c·n, <b>positive in
    /// compression</b> (the parent pushes the child away from itself); shear |F_c − (F_c·n)n|; torsion |M_c·n|; bending
    /// |M_c − (M_c·n)n|. Each is checked against both parts' <see cref="StructuralLimits"/>, each part's own pressure preload
    /// (<see cref="StructuralLimits.PressurePreload"/>, a pressurised tank's wall tension) taken off the axial load its wall
    /// passes; compression and bending share the shell's buckling allowance by the linear interaction
    /// (N − P)/N_c + M/M_b ≤ 1 (both load the compression side of the wall, and a pressurised wall's tension relieves both;
    /// the larger share is reported as the governing component, with the limit the other leaves it). The largest load-over-limit on either side governs. The reported components
    /// (axial, shear, bending, torsion) are the joint's (preload excluded): they obey Newton's third law, the same whichever
    /// side is the parent. The governing load is the governing side's wall load (<see cref="ConnectionLoad.Load"/>: N − P in
    /// compression, P − N in tension), reported with that preload (<see cref="ConnectionLoad.PressurePreload"/>).</para>
    /// Ground contact forces are per-part records too (<see cref="PartForceSource.Contact"/>, from the Contact phase, which runs
    /// before this): touchdown loads reach the leg joints and the stack above them.
    /// </summary>
    public sealed class RigidStructuralModel : IStructuralModel
    {
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IPartMassDistribution _distribution;
        readonly IVehicleTopology _topology;
        readonly IVehicleHold _hold;
        readonly IVehicleSupport _supportRule;

        // Scratch, per part: sub-tree mass, first moment and inertia about O; external force and moment about O; support share.
        double[] _m = new double[16];
        Vector3d[] _s = new Vector3d[16];
        Matrix3d[] _j = new Matrix3d[16];
        Vector3d[] _f = new Vector3d[16];
        Vector3d[] _n = new Vector3d[16];
        double[] _support = new double[16];
        bool[] _supported = new bool[16];
        ConnectionLoad[] _loads = new ConnectionLoad[16];

        public RigidStructuralModel(
            IPartCatalog parts,
            IMassProperties mass,
            IPartMassDistribution distribution,
            IVehicleTopology topology,
            IVehicleHold hold,
            IVehicleSupport support)
        {
            _parts = parts;
            _mass = mass;
            _distribution = distribution;
            _topology = topology;
            _hold = hold;
            _supportRule = support;
        }

        public void Evaluate(VehicleState vehicle, in StepContext context, StructuralLoads into)
        {
            int n = vehicle.Parts.Count;
            if (n < 2)
            {
                into.Clear();
                return;
            }

            Ensure(n);
            int[] parent = _topology.Get(vehicle).ParentIndex;
            MassProperties whole = _mass.Get(vehicle);
            Vector3d com = whole.CentreOfMass;
            QuaternionD toVehicle = vehicle.Attitude.Inverse;

            for (int i = 0; i < n; i++)
            {
                PartMass part = _distribution.PartMass(vehicle, i);
                Vector3d d = part.CentreOfMass - com;
                _m[i] = part.Mass;
                _s[i] = d * part.Mass;
                _j[i] = part.Inertia + Matrix3d.ParallelAxis(part.Mass, d);
                _f[i] = Vector3d.Zero;
                _n[i] = Vector3d.Zero;
            }

            Vector3d recordedForce = Vector3d.Zero, recordedMoment = Vector3d.Zero;
            PartForceRecords records = vehicle.Forces.Parts;
            if (records.StepIndex == context.StepIndex)
            {
                for (int k = 0; k < records.Count; k++)
                {
                    PartForceRecord record = records[k];
                    int i = PartIndex(vehicle, record);
                    if (i < 0)
                    {
                        continue;
                    }

                    Vector3d moment = Vector3d.Cross(record.Point - com, record.Force);
                    _f[i] += record.Force;
                    _n[i] += moment;
                    recordedForce += record.Force;
                    recordedMoment += moment;
                }
            }

            Vector3d force = toVehicle.Rotate(vehicle.Forces.Force);
            Vector3d torque = vehicle.Forces.Torque;
            int root = Array.IndexOf(parent, -1, 0, n);
            _f[root] += force - recordedForce;
            _n[root] += torque - recordedMoment;

            Vector3d omega = vehicle.AngularVelocity;
            Vector3d gyroscopic = Vector3d.Cross(omega, whole.Inertia * omega);
            Vector3d a, alpha;
            if (_hold.IsHeld(vehicle))
            {
                Vector3d gravity = toVehicle.Rotate(vehicle.Forces.GravityAcceleration);
                a = -gravity;
                alpha = Vector3d.Zero;
                Support(vehicle, n, a * whole.Mass - force, gyroscopic - torque, root);
            }
            else
            {
                a = force / whole.Mass;
                alpha = whole.Inertia.Inverse * (torque - gyroscopic);
            }

            // Leaves up: when part i is reached every descendant has been folded into it, so its sums are its sub-tree's.
            for (int i = n - 1; i >= 0; i--)
            {
                int p = parent[i];
                if (p < 0)
                {
                    continue;
                }

                _loads[i] = Cut(vehicle.Parts[i], vehicle.Parts[p], i, com, a, alpha, omega);
                _m[p] += _m[i];
                _s[p] += _s[i];
                _j[p] = _j[p] + _j[i];
                _f[p] += _f[i];
                _n[p] += _n[i];
            }

            into.Begin();
            for (int i = 0; i < n; i++)
            {
                if (parent[i] >= 0)
                {
                    into.Add(in _loads[i]);
                }
            }
        }

        /// <summary>The load the parent side transmits into sub-tree <paramref name="i"/> (its sums complete), decomposed at the connection.</summary>
        ConnectionLoad Cut(PartState child, PartState parentPart, int i, Vector3d com, Vector3d a, Vector3d alpha, Vector3d omega)
        {
            double m = _m[i];
            Vector3d s = _s[i];
            Matrix3d j = _j[i];
            Vector3d momentumRate = a * m + Vector3d.Cross(alpha, s) + Vector3d.Cross(omega, Vector3d.Cross(omega, s));
            Vector3d angularMomentumRate = Vector3d.Cross(s, a) + j * alpha + Vector3d.Cross(omega, j * omega);
            Vector3d force = momentumRate - _f[i];

            PartDefinition childDefinition = _parts.Get(child.DefinitionId);
            PartDefinition parentDefinition = _parts.Get(parentPart.DefinitionId);
            ConnectionGeometry.Of(child, childDefinition, parentPart, out Vector3d point, out Vector3d axis);
            Vector3d moment = angularMomentumRate - _n[i] - Vector3d.Cross(point - com, force);

            double axial = Vector3d.Dot(force, axis);
            double shear = (force - axis * axial).Magnitude;
            double twist = Vector3d.Dot(moment, axis);
            double bending = (moment - axis * twist).Magnitude;
            double torsion = System.Math.Abs(twist);

            var governing = new Governing();
            Check(childDefinition.Structure, axial, shear, bending, torsion, ref governing);
            Check(parentDefinition.Structure, axial, shear, bending, torsion, ref governing);

            return new ConnectionLoad(parentPart.InstanceId, parentDefinition.Name, child.InstanceId, childDefinition.Name,
                axial, shear, bending, torsion, governing.Component, governing.Load, governing.Limit, governing.Preload);
        }

        /// <summary>
        /// Checks the joint load against one side's limits, with that part's own pressure preload P in its wall: the axial
        /// load the wall passes is N − P (positive in compression). Compression and bending both load the shell's
        /// compression side, so they share one buckling allowance (linear interaction): R = (N − P)/N_c + M/M_b — a
        /// pressurised wall's surplus tension relieves bending as it does compression — credited to the larger share, whose
        /// limit is what the other leaves of it. Net tension P − N is checked against N_t on its own. The reported load is
        /// the wall's (<see cref="ConnectionLoad.Load"/>), with the preload that entered it.
        /// </summary>
        static void Check(StructuralLimits side, double axial, double shear, double bending, double torsion, ref Governing governing)
        {
            double preload = side.PressurePreload;
            double wall = axial - preload;
            double compressionShare = wall / side.MaxCompression;
            double bendingShare = bending / side.MaxBending;
            double buckling = compressionShare + bendingShare;
            if (buckling > 0)
            {
                bool bendingLeads = bendingShare > compressionShare;
                double lead = bendingLeads ? bending : wall;
                governing.Consider(bendingLeads ? LoadComponent.Bending : LoadComponent.Compression, lead, lead / buckling, preload);
            }

            governing.Consider(LoadComponent.Tension, System.Math.Max(-wall, 0), side.MaxTension, preload);
            governing.Consider(LoadComponent.Shear, shear, side.MaxShear, 0);
            governing.Consider(LoadComponent.Torsion, torsion, side.MaxTorsion, 0);
        }

        /// <summary>The worst load-over-limit found so far at one connection, with what it was.</summary>
        struct Governing
        {
            public LoadComponent Component;
            public double Load, Limit, Preload, Worst;

            public void Consider(LoadComponent component, double value, double max, double preload)
            {
                double utilisation = value / max;
                if (utilisation > Worst)
                {
                    Worst = utilisation;
                    Component = component;
                    Load = value;
                    Limit = max;
                    Preload = preload;
                }
            }
        }

        /// <summary>
        /// Adds a held vehicle's support (reaction <paramref name="reaction"/>, moment <paramref name="moment"/> about O) to
        /// the support parts, shared by mass: each share acts at the part's centre of mass, and the moment those forces do
        /// not supply is shared as a couple.
        /// </summary>
        void Support(VehicleState vehicle, int n, Vector3d reaction, Vector3d moment, int root)
        {
            _supportRule.MarkSupported(vehicle, _supported);
            double total = 0;
            for (int i = 0; i < n; i++)
            {
                _support[i] = _supported[i] ? _m[i] : 0;
                total += _support[i];
            }

            if (!(total > 0))
            {
                _support[root] = total = 1;
            }

            Vector3d supplied = Vector3d.Zero;
            for (int i = 0; i < n; i++)
            {
                _support[i] /= total;
                if (_support[i] > 0)
                {
                    supplied += Vector3d.Cross(_s[i] / _m[i], reaction * _support[i]);
                }
            }

            Vector3d couple = moment - supplied;
            for (int i = 0; i < n; i++)
            {
                double share = _support[i];
                if (share > 0)
                {
                    _f[i] += reaction * share;
                    _n[i] += Vector3d.Cross(_s[i] / _m[i], reaction * share) + couple * share;
                }
            }
        }

        /// <summary>The record's part index in the current part list (the index it was recorded with, checked by instance id).</summary>
        static int PartIndex(VehicleState vehicle, in PartForceRecord record)
        {
            int i = record.PartIndex;
            return i >= 0 && i < vehicle.Parts.Count && vehicle.Parts[i].InstanceId == record.PartInstanceId ? i : vehicle.IndexOfPart(record.PartInstanceId);
        }

        void Ensure(int n)
        {
            if (_m.Length >= n)
            {
                return;
            }

            int size = System.Math.Max(n, _m.Length * 2);
            Array.Resize(ref _m, size);
            Array.Resize(ref _s, size);
            Array.Resize(ref _j, size);
            Array.Resize(ref _f, size);
            Array.Resize(ref _n, size);
            Array.Resize(ref _support, size);
            Array.Resize(ref _supported, size);
            Array.Resize(ref _loads, size);
        }
    }
}

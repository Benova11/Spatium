using System;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// Aerodynamic forces for one step (after Propulsion, before Gravity): the per-part reference-area model of design §8,
    /// with no CFD and no lifting surfaces. For each free vehicle in air (<see cref="IFlightConditions"/>; nothing at all in
    /// vacuum, so above the atmosphere's height the force is exactly zero), in the vehicle frame with v the air-relative
    /// velocity (the air co-rotates with the body), ρ the density, M the Mach number:
    /// <list type="bullet">
    /// <item><b>Axial force</b> along the vehicle axis, against the axial flow, with the axial dynamic pressure
    /// q_a = ½ρ·v_z² (= q·cos²α): per part q_a·(C_d,face(M)·A_windward + C_d,base(M)·A_leeward + C_f(M)·2πr·L_exposed), the
    /// areas from <see cref="IStackShadowing"/>. The windward face is the upper one flying nose-first (v_z &gt; 0), the
    /// lower one tail-first; its data is the part's <see cref="AeroCoefficients.Top"/> or <see cref="AeroCoefficients.Bottom"/>
    /// end by which way the part faces. Base drag is off on a part whose base a plume fills: an engine part firing with the
    /// flow (its exhaust streams leeward) and the part it hangs from — not the rest of the vehicle. Applied at the part's
    /// centre.</item>
    /// <item><b>Cross-flow normal force</b> per part: −½ρ·C_n·2r·|v⊥|·v⊥ per unit of exposed length, v⊥ the local cross-flow
    /// velocity (v + ω × (point − centre of mass), axial component removed) — the q·C_n·A·sin α·|sin α| of cross-flow
    /// theory with rotation damping — integrated along the exposed side by 3-point Gauss–Legendre, so a long part near the
    /// centre of mass damps pitch as its two ends move opposite ways. (The exposed side is taken as one interval of its
    /// length about its centre.)</item>
    /// <item><b>Slender-body normal force</b> (Munk; Allen &amp; Perkins' potential term): wherever the stack's cross-section
    /// grows by ΔA in the flow direction — the exposed windward end face of each part, from the same shadowing (a nose
    /// disc, the annulus of a diameter step or a conical transition) — N = q·(C_Nα/2)·sin 2α·ΔA with C_Nα = 2 per radian
    /// (<see cref="AeroCoefficients.NormalForceSlope"/>) against the cross-flow, i.e. −(C_Nα/2)·ρ·|v_z|·ΔA·v⊥ with the local
    /// velocity at its station (so it damps rotation too). The station is the windward face for a flat face, and the nose's
    /// centre of pressure — <see cref="AeroEnd.NoseCentreOfPressure"/> of its length from the tip, by shape (cone 2/3,
    /// tangent ogive 0.466, a frustum's Barrowman x̄) — for a nose. Where the section shrinks (a leeward step, the base)
    /// every part here ends bluntly and the flow separates: no negative lift is counted. The two normal-force terms add, as
    /// in Allen &amp; Perkins: the potential term carries small α, the cross-flow term ∝ sin²α large α. It puts the centre of
    /// pressure near the nose: a bare rocket is aerodynamically unstable and flies on its gimbals.</item>
    /// <item><b>Heat shield</b> (a windward end with <see cref="AeroEnd.ShieldSphereDepth"/>): besides its axial force, the
    /// spherical segment's Newtonian normal force −½ρ·C_A(M)·(I₂/I₁)·A·|v_z|·v⊥ through the sphere's centre, on the axis
    /// behind the shield — so a capsule flies statically stable shield-first and the tilted axial force gives
    /// L/D ≈ tan α.</item>
    /// <item><b>Heat-shield wake</b> (<see cref="IHeatShieldWake"/>): a part in a windward shield's wake (the capsule behind its
    /// shield up to 40° total angle of attack) meets no flow on its windward face or side — no face drag, slender-body,
    /// cross-flow or friction term; its base drag stays.</item>
    /// </list>
    /// Every force does negative work on the local air-relative velocity at its point (the model is dissipative). The sum
    /// goes into <see cref="ForceAccumulator.Force"/> (BCI) and <see cref="ForceAccumulator.Torque"/> (vehicle frame); every
    /// part's share into <see cref="ForceAccumulator.Parts"/> (vehicle frame). Also keeps the vehicle's max-Q
    /// (<see cref="VehicleState.MaxDynamicPressure"/>). Allocation-free once warm.
    /// </summary>
    public sealed class AerodynamicsPhase : ISimulationPhase
    {
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IStackShadowing _shadowing;
        readonly IFlightConditions _conditions;
        readonly IHeatShieldWake _wake;
        bool[] _plume = new bool[32];
        bool[] _inWake = new bool[32];

        public AerodynamicsPhase(IPartCatalog parts, IMassProperties mass, IStackShadowing shadowing, IFlightConditions conditions, IHeatShieldWake wake)
        {
            _wake = wake;
            _parts = parts;
            _mass = mass;
            _shadowing = shadowing;
            _conditions = conditions;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int v = 0; v < universe.Vehicles.Count; v++)
            {
                VehicleState vehicle = universe.Vehicles[v];
                if (vehicle.Situation != Situation.Destroyed && vehicle.Situation != Situation.Coasting)
                {
                    StepVehicle(vehicle, in context);
                }
            }
        }

        void StepVehicle(VehicleState vehicle, in StepContext context)
        {
            FlightConditions flight = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            if (!flight.Air.HasAir || !(flight.AirSpeed > 0))
            {
                return;
            }

            if (flight.DynamicPressure > vehicle.MaxDynamicPressure.DynamicPressure)
            {
                vehicle.MaxDynamicPressure = new DynamicPressurePeak(flight.DynamicPressure, context.Time, flight.Altitude);
            }

            int n = vehicle.Parts.Count;
            PartExposure[] exposures = Exposure(vehicle);

            QuaternionD attitude = vehicle.Attitude;
            Vector3d air = attitude.Inverse.Rotate(flight.AirVelocity);
            Vector3d omega = vehicle.AngularVelocity;
            Vector3d centreOfMass = _mass.Get(vehicle).CentreOfMass;
            double density = flight.Air.Density;
            double mach = flight.Mach;
            bool noseFirst = air.Z >= 0;
            double axialPressure = 0.5 * density * air.Z * air.Z;
            double axialSign = noseFirst ? -1.0 : 1.0;
            MarkPlumeFilledBases(vehicle, air, in context);
            if (_inWake.Length < n)
            {
                _inWake = new bool[System.Math.Max(n, _inWake.Length * 2)];
            }

            _wake.Compute(vehicle, exposures, air, _inWake);

            Vector3d force = Vector3d.Zero;
            Vector3d torque = Vector3d.Zero;
            for (int i = 0; i < n; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                AeroCoefficients aero = definition.Aero;
                PartExposure exposure = exposures[i];
                bool partFacesUp = part.Rotation.Rotate(Vector3d.UnitZ).Z >= 0;
                AeroEnd end = noseFirst == partFacesUp ? aero.Top : aero.Bottom;
                double half = HalfExtent(part, definition);

                bool wake = _inWake[i];
                double windward = wake ? 0 : noseFirst ? exposure.UpperArea : exposure.LowerArea;
                double leeward = noseFirst ? exposure.LowerArea : exposure.UpperArea;
                double sideLength = wake ? 0 : exposure.SideLength;
                double axialArea = end.FaceDrag.At(mach) * windward
                                   + (_plume[i] ? 0 : aero.BaseDrag.At(mach) * leeward)
                                   + aero.SkinFrictionAt(mach) * 2 * System.Math.PI * definition.Radius * sideLength;
                if (axialArea > 0 && axialPressure > 0)
                {
                    var axial = new Vector3d(0, 0, axialSign * axialPressure * axialArea);
                    Add(vehicle, i, part, axial, part.Position, centreOfMass, ref force, ref torque, in context);
                }

                if (windward > 0 && aero.NormalForceSlope > 0)
                {
                    double nose = end.NoseLength * 2 * definition.Radius;
                    double depth = System.Math.Min(end.NoseCentreOfPressure * nose, 2 * half);
                    AddCrossFlowDamping(vehicle, i, part, Station(part, half, depth, noseFirst), 0.5 * aero.NormalForceSlope * density * windward,
                        air, omega, centreOfMass, ref force, ref torque, in context);
                }

                if (windward > 0 && end.ShieldSphereDepth > 0)
                {
                    // The spherical segment's Newtonian normal force, through the sphere's centre behind the shield.
                    double depth = end.ShieldSphereDepth * 2 * definition.Radius;
                    double scale = 0.5 * density * end.FaceDrag.At(mach) * end.ShieldNormalRatio * windward;
                    AddCrossFlowDamping(vehicle, i, part, Station(part, half, depth, noseFirst), scale, air, omega, centreOfMass,
                        ref force, ref torque, in context);
                }

                double side = 2 * definition.Radius * sideLength;
                if (side > 0 && aero.NormalForce > 0)
                {
                    // Cross-flow: −½ρ·C_n·2r·|v⊥|·v⊥ per unit length, integrated over the exposed side by 3-point Gauss–Legendre
                    // (the local cross-flow varies along it as the vehicle rotates), each node's share applied at the node.
                    double halfLength = 0.5 * exposure.SideLength;
                    for (int k = 0; k < 3; k++)
                    {
                        var point = new Vector3d(part.Position.X, part.Position.Y, exposure.SideCentre + GaussNode[k] * halfLength);
                        Vector3d local = air + Vector3d.Cross(omega, point - centreOfMass);
                        var crossFlow = new Vector3d(local.X, local.Y, 0);
                        double length = GaussWeight[k] * halfLength;
                        Vector3d normal = crossFlow * (-0.5 * density * aero.NormalForce * 2 * definition.Radius * length * crossFlow.Magnitude);
                        if (normal.SqrMagnitude > 0)
                        {
                            Add(vehicle, i, part, normal, point, centreOfMass, ref force, ref torque, in context);
                        }
                    }
                }
            }

            ForceAccumulator forces = vehicle.Forces;
            forces.Force += attitude.Rotate(force);
            forces.Torque += torque;
        }

        /// <summary>The vehicle's stack exposure, computed once per part set (<see cref="VehicleState.Exposure"/>).</summary>
        PartExposure[] Exposure(VehicleState vehicle)
        {
            StackExposureCache cache = vehicle.Exposure;
            int n = vehicle.Parts.Count;
            if (cache.Valid && cache.Parts.Length >= n)
            {
                return cache.Parts;
            }

            if (cache.Parts.Length < n)
            {
                cache.Parts = new PartExposure[n];
            }

            _shadowing.Compute(vehicle, cache.Parts);
            cache.Valid = true;
            return cache.Parts;
        }

        /// <summary>3-point Gauss–Legendre nodes on [−1, 1].</summary>
        static readonly double[] GaussNode = { -0.7745966692414834, 0.0, 0.7745966692414834 };

        /// <summary>Their weights (sum 2).</summary>
        static readonly double[] GaussWeight = { 5.0 / 9.0, 8.0 / 9.0, 5.0 / 9.0 };

        /// <summary>
        /// A normal force −<paramref name="scale"/>·|v_z|·v⊥ at <paramref name="station"/> (the local velocity there: it damps
        /// rotation too) — the slender-body term's q·C_Nα/2·sin 2α·A and the heat shield's Newtonian q·C_A·(I₂/I₁)·sin α cos α·A.
        /// </summary>
        void AddCrossFlowDamping(VehicleState vehicle, int index, PartState part, Vector3d station, double scale, Vector3d air, Vector3d omega,
            Vector3d centreOfMass, ref Vector3d force, ref Vector3d torque, in StepContext context)
        {
            Vector3d local = air + Vector3d.Cross(omega, station - centreOfMass);
            var crossFlow = new Vector3d(local.X, local.Y, 0);
            Vector3d normal = crossFlow * (-scale * System.Math.Abs(local.Z));
            if (normal.SqrMagnitude > 0)
            {
                Add(vehicle, index, part, normal, station, centreOfMass, ref force, ref torque, in context);
            }
        }

        static void Add(VehicleState vehicle, int index, PartState part, Vector3d force, Vector3d point, Vector3d centreOfMass,
            ref Vector3d total, ref Vector3d torque, in StepContext context)
        {
            total += force;
            torque += Vector3d.Cross(point - centreOfMass, force);
            vehicle.Forces.Parts.Add(context.StepIndex, new PartForceRecord(index, part.InstanceId, PartForceSource.Aerodynamic, force, point));
        }

        /// <summary>Half the part's extent along the vehicle axis (its bounding cylinder, however it is turned), m.</summary>
        static double HalfExtent(PartState part, PartDefinition definition)
        {
            double axialZ = System.Math.Abs(part.Rotation.Rotate(Vector3d.UnitZ).Z);
            return axialZ * 0.5 * definition.Length + System.Math.Sqrt(System.Math.Max(0, 1 - axialZ * axialZ)) * definition.Radius;
        }

        /// <summary>The point on the part's axis line <paramref name="depth"/> behind its windward face (vehicle frame).</summary>
        static Vector3d Station(PartState part, double half, double depth, bool noseFirst) =>
            new Vector3d(part.Position.X, part.Position.Y, noseFirst ? part.Position.Z + half - depth : part.Position.Z - half + depth);

        /// <summary>
        /// Marks the parts whose base a plume fills this step: every engine part whose thrust (already recorded by
        /// Propulsion) pushes with the flow, so its exhaust streams leeward, and the part it hangs from.
        /// </summary>
        void MarkPlumeFilledBases(VehicleState vehicle, Vector3d air, in StepContext context)
        {
            int n = vehicle.Parts.Count;
            if (_plume.Length < n)
            {
                Array.Resize(ref _plume, System.Math.Max(n, _plume.Length * 2));
            }

            Array.Clear(_plume, 0, n);
            PartForceRecords records = vehicle.Forces.Parts;
            if (records.StepIndex != context.StepIndex)
            {
                return;
            }

            for (int k = 0; k < records.Count; k++)
            {
                PartForceRecord record = records[k];
                int i = record.PartIndex;
                if (record.Source != PartForceSource.Thrust || i < 0 || i >= n || !(Vector3d.Dot(record.Force, air) > 0))
                {
                    continue;
                }

                _plume[i] = true;
                int parent = vehicle.IndexOfPart(vehicle.Parts[i].ParentInstanceId);
                if (parent >= 0)
                {
                    _plume[parent] = true;
                }
            }
        }
    }
}

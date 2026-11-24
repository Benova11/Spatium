using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Structure;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One rigid vehicle (ADR-0018), plain data. <see cref="Position"/>/<see cref="Velocity"/> are the centre of mass in
    /// the reference body's BCI frame; the vehicle frame's origin is the blueprint's reference point (part placements are
    /// measured from it), so the centre of mass moves within the vehicle frame as propellant drains.
    /// <see cref="Forces"/>, <see cref="Topology"/>, <see cref="Exposure"/>, <see cref="Structure"/> and <see cref="GroundContact"/> are derived, per-step data (carried by checkpoints
    /// and saves like the rest). <see cref="MassCache"/> is the mass properties the state point was last built on, written only by the step
    /// (<see cref="IMassPropertiesRecorder"/>). Mass-derived figures (mass, centre of mass, inertia, reference position) come from
    /// <see cref="IMassProperties"/> (or, for read-only consumers, <see cref="VehicleReader"/>), which computes past a stale record without
    /// writing it — so a read never changes the state, and a state rebuilt from its saved fields alone reads correctly before any step.
    /// </summary>
    public sealed class VehicleState
    {
        public VehicleState()
        {
            Touchdown = new TouchdownState();
            GroundContact = new GroundContact(Touchdown);
        }

        public VehicleId Id { get; set; }
        public string Name { get; set; }
        public BodyId ReferenceBody { get; set; }
        public Vector3d Position { get; set; }
        public Vector3d Velocity { get; set; }
        public QuaternionD Attitude { get; set; } = QuaternionD.Identity;
        public Vector3d AngularVelocity { get; set; }
        public Situation Situation { get; set; }

        /// <summary>The parts, parents before children (the factory and separation keep this order).</summary>
        public List<PartState> Parts { get; set; } = new List<PartState>();

        /// <summary>The stage list: each entry the part instance ids one activation fires, first to fire at index 0.</summary>
        public List<int[]> Stages { get; set; } = new List<int[]>();

        public int CurrentStage { get; set; }

        /// <summary>
        /// The payload marker (saved; from the blueprint): the last activation index a flight program may fire on its own;
        /// <see cref="VehicleBlueprint.AllStages"/> when every stage is the ascent's. A structural break re-indexes it with the
        /// stage list (<see cref="ISeparationService.Break"/>).
        /// </summary>
        public int AscentStageLimit { get; set; } = VehicleBlueprint.AllStages;

        public VehicleCommands Commands { get; set; } = new VehicleCommands();

        /// <summary>
        /// The staging rules' memory (saved; <see cref="Flight.StagingRules"/>): lock-out, an armed confirm-to-drop, a pair's owed
        /// ignition. A piece split off starts fresh; a structural break forgets what is pending.
        /// </summary>
        public Flight.StagingState Staging { get; set; } = new Flight.StagingState();

        /// <summary>
        /// Each activation's authored role label (saved; parallel to <see cref="Stages"/>, from <see cref="BlueprintStage.Role"/>): null
        /// where the blueprint leaves it to the default (<see cref="IStageRoles"/> derives it from the parts). Kept in step with the
        /// stage list by a separation (copied) and a break (pruned with it).
        /// </summary>
        public List<string> StageRoles { get; set; } = new List<string>();

        /// <summary>Where the surface hold pins the vehicle while it is held (saved); <see cref="SurfaceAnchor.None"/> when free.</summary>
        public SurfaceAnchor SurfaceAnchor { get; set; }

        /// <summary>Max-Q so far: the highest dynamic pressure flown through (saved; written by the aerodynamics phase).</summary>
        public DynamicPressurePeak MaxDynamicPressure { get; set; }

        /// <summary>The highest structural utilisation flown through (saved; written by the structure phase).</summary>
        public StructuralPeak MaxStructuralLoad { get; set; }

        /// <summary>
        /// How many structural breaks have changed this vehicle's part set (<see cref="ISeparationService.Break"/>; a
        /// commanded stage separation does not count). The engaged ascent program compares it with the count it engaged on
        /// and disengages when it changes (<c>Flight.GuidancePhase</c>).
        /// </summary>
        public int StructuralBreaks { get; set; }

        /// <summary>The manoeuvre plan (saved; Sprint 4 T2): edited through <c>Planning.IFlightPlanEditor</c>. A split-off piece starts empty.</summary>
        public Planning.FlightPlan FlightPlan { get; set; } = Planning.FlightPlan.Empty;

        /// <summary>
        /// The flight computer (saved; Sprint 4 T4): the engaged program, its memory and the last run's outcome. A split-off piece
        /// starts with nothing engaged.
        /// </summary>
        public Flight.FlightProgramState Program { get; set; } = new Flight.FlightProgramState();

        /// <summary>The target (saved; Sprint 4 T2): set through <c>Planning.ITargetEditor</c>.</summary>
        public Planning.PlanTarget Target { get; set; }

        /// <summary>The parachutes' arm switch and pending deploy requests (saved; M5 T3). A split-off piece starts safe.</summary>
        public RecoveryState Recovery { get; set; } = new RecoveryState();

        /// <summary>The flight through the air so far: flux, heat load, peak g (saved; M5 T3, written by the thermal phase).</summary>
        public EntryRecord Entry { get; set; } = new EntryRecord();

        /// <summary>The bus, sunlight and link memory of the vehicle-system rules (saved; M6, <c>VehicleSystems.VehicleSystems</c>).</summary>
        public VehicleSystemsState Systems { get; set; } = new VehicleSystemsState();

        /// <summary>The crew's acceleration against its limit (saved; S5 T5, written by the thermal phase in air).</summary>
        public CrewLoadRecord CrewLoad { get; set; } = new CrewLoadRecord();

        public Vector3d PreviousReferencePosition { get; set; }
        public QuaternionD PreviousAttitude { get; set; } = QuaternionD.Identity;
        public Vector3d ProperAcceleration { get; set; }

        /// <summary>
        /// The sensed Δv (saved): ∫ non-gravitational force / mass dt since the vehicle was built, as an inertial vector, m/s
        /// — what the accelerometers of an inertial platform integrate. Written by the integration phase from the same proper
        /// acceleration it integrates (thrust, air, contact); unchanged on rails, while held, and through a reference-body
        /// change (the frames share axes). A separation's pieces both keep the count; powered guidance only uses differences.
        /// </summary>
        public Vector3d SensedDeltaV { get; set; }

        /// <summary>
        /// Where the current node burn began (saved; <see cref="Planning.NodeBurnRecord"/>): written by <see cref="Flight.NodeBurnRecorder"/>
        /// when thrust first starts inside a node's ignition window, or seeded by EXEC's ignition. A split-off piece starts without one.
        /// </summary>
        public Planning.NodeBurnRecord BurnRecord { get; set; }

        public ForceAccumulator Forces { get; } = new ForceAccumulator();

        /// <summary>Where the coasting conic is anchored (derived, not saved: a load re-anchors on the first coast).</summary>
        public CoastAnchor CoastAnchor { get; } = new CoastAnchor();
        public MassPropertiesCache MassCache { get; } = new MassPropertiesCache();
        public VehicleTopologyCache Topology { get; } = new VehicleTopologyCache();

        /// <summary>Which parts the air reaches (derived from the part placements; rebuilt when the part set changes).</summary>
        public StackExposureCache Exposure { get; } = new StackExposureCache();

        /// <summary>The connection loads of the last evaluated step (derived; see <see cref="IStructureReader"/>).</summary>
        public StructuralLoads Structure { get; } = new StructuralLoads();

        /// <summary>The touchdown in progress and the last touchdown report (saved).</summary>
        public TouchdownState Touchdown { get; }

        /// <summary>Ground contact points as the Contact phase last evaluated them (derived, not saved).</summary>
        public GroundContact GroundContact { get; }

        public StateVector State => new StateVector(Position, Velocity);

        public double Throttle => Commands.Throttle;
        public int StageCount => Stages.Count;
        public Vector3d GravityAcceleration => Forces.GravityAcceleration;

        /// <summary>The vehicle-frame origin's position for a given centre of mass (vehicle frame), m, BCI.</summary>
        public Vector3d ReferencePositionFor(in MassProperties massProperties) => Position - Attitude.Rotate(massProperties.CentreOfMass);

        /// <summary>Marks the mass properties stale (resource amounts changed).</summary>
        public void InvalidateMass()
        {
            MassCache.Valid = false;
        }

        /// <summary>Counts the changes of the part set (a staging, a part lost; saved): what was estimated on the old one restarts.</summary>
        public int PartSetRevision { get; private set; }

        /// <summary>Marks mass properties, topology and stack exposure stale (the part set changed).</summary>
        public void InvalidatePartSet()
        {
            PartSetRevision++;
            MassCache.Valid = false;
            Topology.Valid = false;
            Exposure.Valid = false;
        }

        /// <summary>Index of the part with this instance id in <see cref="Parts"/>, or −1.</summary>
        public int IndexOfPart(int instanceId)
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                if (Parts[i].InstanceId == instanceId)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One rigid vehicle (ADR-0018), plain data. <see cref="Position"/>/<see cref="Velocity"/> are the centre of mass in
    /// the reference body's BCI frame; the vehicle frame's origin is the blueprint's reference point (part placements are
    /// measured from it), so the centre of mass moves within the vehicle frame as propellant drains.
    /// <see cref="Forces"/>, <see cref="MassCache"/> and <see cref="Topology"/> are derived, per-step data the save
    /// mapper skips.
    /// </summary>
    public sealed class VehicleState : IVehicleReader
    {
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

        public VehicleCommands Commands { get; set; } = new VehicleCommands();

        /// <summary>Where the surface hold pins the vehicle while it is held (saved); <see cref="SurfaceAnchor.None"/> when free.</summary>
        public SurfaceAnchor SurfaceAnchor { get; set; }

        public Vector3d PreviousReferencePosition { get; set; }
        public QuaternionD PreviousAttitude { get; set; } = QuaternionD.Identity;
        public Vector3d ProperAcceleration { get; set; }

        public ForceAccumulator Forces { get; } = new ForceAccumulator();
        public MassPropertiesCache MassCache { get; } = new MassPropertiesCache();
        public VehicleTopologyCache Topology { get; } = new VehicleTopologyCache();

        public StateVector State => new StateVector(Position, Velocity);

        public Vector3d ReferencePosition => Position - Attitude.Rotate(MassCache.Value.CentreOfMass);

        public double Mass => MassCache.Value.Mass;
        public Vector3d CentreOfMass => MassCache.Value.CentreOfMass;
        public Matrix3d Inertia => MassCache.Value.Inertia;
        public double Throttle => Commands.Throttle;
        public int StageCount => Stages.Count;
        public Vector3d GravityAcceleration => Forces.GravityAcceleration;

        IReadOnlyList<IPartReader> IVehicleReader.Parts => Parts;

        /// <summary>Marks the mass properties stale (resource amounts changed).</summary>
        public void InvalidateMass()
        {
            MassCache.Valid = false;
        }

        /// <summary>Marks mass properties and topology stale (the part set changed).</summary>
        public void InvalidatePartSet()
        {
            MassCache.Valid = false;
            Topology.Valid = false;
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

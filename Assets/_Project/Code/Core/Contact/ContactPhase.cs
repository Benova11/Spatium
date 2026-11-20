using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// Ground contact v0 (ADR-0020), between Gravity and Integration. Deliberately not the leg/suspension model: the
    /// phase's seam (an <see cref="ISimulationPhase"/> over <see cref="ITerrainModel"/>, the vehicle's extents and the
    /// surface hold) stays, the internals are replaced by penalty springs, damping and friction later.
    /// <para>A free (<see cref="Situation.Flying"/>) vehicle whose lowest point (over every part's bounding cylinder, along
    /// the local vertical) is more than <see cref="ContactSettings.PenetrationTolerance"/> below the ground: if its speed
    /// relative to the rotating surface exceeds <see cref="ContactSettings.DestructionSpeed"/> it is
    /// <see cref="Situation.Destroyed"/> (<see cref="VehicleDestroyed"/>, cause Impact, with the speed); otherwise it stops
    /// inelastically — lifted back onto the ground, co-rotating — and becomes <see cref="Situation.Landed"/>
    /// (<see cref="TouchedDown"/> with the speed), held by the surface hold from this step's integration on.</para>
    /// <para>A landed vehicle lifts off (<see cref="Situation.Flying"/>) once this step's forces would accelerate it
    /// upward relative to the ground: (F/m + g − ω×(ω×r))·up &gt; 0.</para>
    /// </summary>
    public sealed class ContactPhase : ISimulationPhase
    {
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IVehicleExtents _extents;
        readonly IMassProperties _mass;
        readonly ISimulationEventSink _events;
        readonly ContactSettings _settings;

        public ContactPhase(
            IBodyFrames frames,
            ITerrainModel terrain,
            IVehicleExtents extents,
            IMassProperties mass,
            ISimulationEventSink events,
            ContactSettings settings)
        {
            _frames = frames;
            _terrain = terrain;
            _extents = extents;
            _mass = mass;
            _events = events;
            _settings = settings;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation == Situation.Flying)
                {
                    CheckImpact(vehicle, in context);
                }
                else if (vehicle.Situation == Situation.Landed || vehicle.Situation == Situation.Splashed)
                {
                    CheckLiftOff(vehicle, in context);
                }
            }
        }

        void CheckImpact(VehicleState vehicle, in StepContext context)
        {
            BodyId body = vehicle.ReferenceBody;
            Vector3d position = vehicle.Position;
            GeodeticCoordinate where = _frames.ToGeodetic(body, position, context.Time);
            double ground = _terrain.HeightAt(body, where);
            Vector3d up = position.Normalized;
            Vector3d upInVehicle = vehicle.Attitude.Inverse.Rotate(up);

            // The state is the centre of mass the vehicle was built on (the cache value, before this step's refresh).
            double bottom = where.Altitude - Vector3d.Dot(_mass.AsBuilt(vehicle).CentreOfMass, upInVehicle) + _extents.LowestPoint(vehicle.Parts, upInVehicle);
            double penetration = ground - bottom;
            if (!(penetration > _settings.PenetrationTolerance))
            {
                return;
            }

            double speed = (vehicle.Velocity - _frames.RotationVelocityAt(body, position)).Magnitude;
            double time = context.Time;
            if (speed > _settings.DestructionSpeed)
            {
                vehicle.Situation = Situation.Destroyed;
                vehicle.Forces.Clear();
                _events.Publish(new VehicleDestroyed(time, vehicle.Id, DestructionCause.Impact, speed));
                _events.Publish(new SituationChanged(time, vehicle.Id, Situation.Flying, Situation.Destroyed));
                return;
            }

            vehicle.Position = position + up * penetration;
            vehicle.Velocity = _frames.RotationVelocityAt(body, vehicle.Position);
            vehicle.AngularVelocity = vehicle.Attitude.Inverse.Rotate(_frames.AngularVelocity(body));
            vehicle.SurfaceAnchor = SurfaceAnchor.None;
            vehicle.Situation = Situation.Landed;
            _events.Publish(new TouchedDown(time, vehicle.Id, speed));
            _events.Publish(new SituationChanged(time, vehicle.Id, Situation.Flying, Situation.Landed));
        }

        void CheckLiftOff(VehicleState vehicle, in StepContext context)
        {
            BodyId body = vehicle.ReferenceBody;
            Vector3d position = vehicle.Position;
            Vector3d omega = _frames.AngularVelocity(body);
            Vector3d corotating = Vector3d.Cross(omega, Vector3d.Cross(omega, position));
            Vector3d net = vehicle.Forces.Force / _mass.Get(vehicle).Mass + vehicle.Forces.GravityAcceleration - corotating;
            if (Vector3d.Dot(net, position) <= 0)
            {
                return;
            }

            Situation from = vehicle.Situation;
            vehicle.Situation = Situation.Flying;
            _events.Publish(new SituationChanged(context.Time, vehicle.Id, from, Situation.Flying));
        }
    }
}

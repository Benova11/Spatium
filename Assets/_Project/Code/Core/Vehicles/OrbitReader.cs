using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The reference <see cref="IOrbitReader"/>: osculating elements by <see cref="IOrbitMath"/> about the reference body's
    /// μ, the local frame by <see cref="IBodyFrames.LocalFrameToInertial"/>, the air data by <see cref="IFlightConditions"/>, directions by <see cref="ManoeuvreBasis"/>.
    /// Allocation-free.
    /// </summary>
    public sealed class OrbitReader : IOrbitReader
    {
        readonly IUniverseReader _universe;
        readonly IBodyCatalog _catalog;
        readonly IBodyFrames _frames;
        readonly IOrbitMath _orbitMath;
        readonly IFlightConditions _conditions;

        public OrbitReader(IUniverseReader universe, IBodyCatalog catalog, IBodyFrames frames, IOrbitMath orbitMath, IFlightConditions conditions)
        {
            _conditions = conditions;
            _universe = universe;
            _catalog = catalog;
            _frames = frames;
            _orbitMath = orbitMath;
        }

        public bool TryGet(VehicleId id, out OrbitReadout readout)
        {
            if (!_universe.TryGetVehicle(id, out IVehicleReader vehicle))
            {
                readout = default;
                return false;
            }

            double time = _universe.Time;
            BodyId bodyId = vehicle.ReferenceBody;
            CelestialBodyDefinition body = _catalog.Get(bodyId);
            double mu = body.GravitationalParameter;
            StateVector state = vehicle.State;
            Vector3d r = state.Position;
            Vector3d v = state.Velocity;
            Vector3d surfaceVelocity = v - _frames.RotationVelocityAt(bodyId, r);

            readout = new OrbitReadout(
                bodyId,
                Shape(state, mu, body, time),
                Local(vehicle, bodyId, body.Radius, surfaceVelocity, time),
                Directions(vehicle.Attitude, state),
                Directions(vehicle.Attitude, new StateVector(r, surfaceVelocity)));
            return true;
        }

        OrbitShape Shape(StateVector state, double mu, CelestialBodyDefinition body, double time)
        {
            OrbitalElements elements = _orbitMath.ElementsFromState(state, mu, time);
            Vector3d h = Vector3d.Cross(state.Position, state.Velocity);
            double cosInclination = MathD.Clamp(Vector3d.Dot(h.Normalized, body.RotationAxis), -1, 1);
            return new OrbitShape(
                elements.SemiMajorAxis,
                elements.Eccentricity,
                System.Math.Acos(cosInclination),
                _orbitMath.ApoapsisRadius(elements) - body.Radius,
                _orbitMath.PeriapsisRadius(elements) - body.Radius,
                _orbitMath.TimeToApoapsis(state, mu),
                _orbitMath.TimeToPeriapsis(state, mu),
                _orbitMath.Period(elements, mu));
        }

        LocalFlightReadout Local(IVehicleReader vehicle, BodyId body, double radius, Vector3d surfaceVelocity, double time)
        {
            Vector3d r = vehicle.Position;
            QuaternionD local = _frames.LocalFrameToInertial(body, _frames.ToGeodetic(body, r, time), time);
            Vector3d east = local.Rotate(Vector3d.UnitX);
            Vector3d north = local.Rotate(Vector3d.UnitY);
            Vector3d up = local.Rotate(Vector3d.UnitZ);

            QuaternionD attitude = vehicle.Attitude;
            Vector3d nose = attitude.Rotate(Vector3d.UnitZ);
            Vector3d crewUp = attitude.Rotate(Vector3d.UnitY);
            double pitch = System.Math.Asin(MathD.Clamp(Vector3d.Dot(nose, up), -1, 1));
            double heading = MathD.WrapTwoPi(System.Math.Atan2(Vector3d.Dot(nose, east), Vector3d.Dot(nose, north)));

            Vector3d referenceUp = Vector3d.ProjectOnPlane(up, nose);
            if (referenceUp.SqrMagnitude < 1e-12)
            {
                referenceUp = Vector3d.ProjectOnPlane(north, nose);
            }

            referenceUp = referenceUp.Normalized;
            // The vehicle's right is nose × crew-up (−X: Core's +X is the left side; SceneSpace mirrors axes).
            Vector3d referenceRight = Vector3d.Cross(nose, referenceUp);
            double roll = System.Math.Atan2(Vector3d.Dot(crewUp, referenceRight), Vector3d.Dot(crewUp, referenceUp));

            return new LocalFlightReadout(
                r.Magnitude - radius,
                vehicle.Velocity.Magnitude,
                surfaceVelocity.Magnitude,
                Vector3d.Dot(vehicle.Velocity, r.Normalized),
                heading,
                pitch,
                roll,
                _conditions.For(body, r, vehicle.Velocity, attitude),
                vehicle.MaxDynamicPressure);
        }

        static VehicleFrameDirections Directions(QuaternionD attitude, StateVector state)
        {
            ManoeuvreBasis basis = ManoeuvreBasis.At(state);
            QuaternionD toVehicle = attitude.Inverse;
            return new VehicleFrameDirections(toVehicle.Rotate(basis.Prograde), toVehicle.Rotate(basis.Normal), toVehicle.Rotate(basis.Radial));
        }
    }
}

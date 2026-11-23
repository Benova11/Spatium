using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>The reference <see cref="IVehiclePaths"/>: one reused conic path and one reused surface path (allocation-free).</summary>
    public sealed class VehiclePaths : IVehiclePaths
    {
        readonly IVehicleHold _hold;
        readonly ConicPath _conic;
        readonly SurfacePath _surface;

        public VehiclePaths(IGravityModel gravity, IBodyFrames frames, IVehicleHold hold)
        {
            _hold = hold;
            _conic = new ConicPath(gravity);
            _surface = new SurfacePath(frames);
        }

        public IVehiclePath For(VehicleState vehicle, double time)
        {
            if (_hold.IsHeld(vehicle))
            {
                _surface.Set(vehicle, time);
                return _surface;
            }

            _conic.Set(vehicle, time);
            return _conic;
        }

        static double Step(Vector3d r, Vector3d v, int samples)
        {
            double speed = v.Magnitude;
            return speed > 0 ? 2 * System.Math.PI * r.Magnitude / speed / samples : double.PositiveInfinity;
        }

        sealed class ConicPath : IVehiclePath
        {
            readonly IGravityModel _gravity;
            StateVector _state;
            double _time;

            public ConicPath(IGravityModel gravity)
            {
                _gravity = gravity;
            }

            public BodyId Body { get; private set; }

            public void Set(VehicleState vehicle, double time)
            {
                Body = vehicle.ReferenceBody;
                _state = vehicle.State;
                _time = time;
            }

            public Vector3d PositionAt(double time) =>
                time == _time ? _state.Position : _gravity.Coast(Body, _state, _time, time - _time).Position;

            public double SampleStep(int samplesPerRevolution) => Step(_state.Position, _state.Velocity, samplesPerRevolution);
        }

        sealed class SurfacePath : IVehiclePath
        {
            readonly IBodyFrames _frames;
            Vector3d _fixed;
            Vector3d _position;
            Vector3d _velocity;

            public SurfacePath(IBodyFrames frames)
            {
                _frames = frames;
            }

            public BodyId Body { get; private set; }

            public void Set(VehicleState vehicle, double time)
            {
                Body = vehicle.ReferenceBody;
                _position = vehicle.Position;
                _velocity = _frames.RotationVelocityAt(Body, _position);
                _fixed = _frames.BodyFixedToInertial(Body, time).Inverse.Rotate(_position);
            }

            public Vector3d PositionAt(double time) => _frames.BodyFixedToInertial(Body, time).Rotate(_fixed);

            public double SampleStep(int samplesPerRevolution) => Step(_position, _velocity, samplesPerRevolution);
        }
    }
}

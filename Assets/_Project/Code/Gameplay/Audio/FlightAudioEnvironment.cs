using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Audio
{
    /// <inheritdoc cref="IFlightAudioEnvironment"/>
    public sealed class FlightAudioEnvironment : IFlightAudioEnvironment
    {
        readonly ICameraFocus _focus;
        readonly ICameraPose _camera;
        readonly IViewMode _viewMode;
        readonly ISimulationClock _clock;
        readonly IAirFractionSource _air;
        readonly SimulationSettings _simulation;

        public FlightAudioEnvironment(ICameraFocus focus, ICameraPose camera, IViewMode viewMode, ISimulationClock clock,
            IAirFractionSource air, SimulationSettings simulation)
        {
            _focus = focus;
            _camera = camera;
            _viewMode = viewMode;
            _clock = clock;
            _air = air;
            _simulation = simulation;
        }

        // The flight camera carries the AudioListener; the focus point is the vehicle's centre, both in scene space.
        public float ListenerDistance => Vector3.Distance(_camera.Position, _focus.FocusPoint);

        public bool MapOpen => _viewMode.MapOpen;

        public double WarpRate => _clock.WarpRate;

        public double MaxPhysicsWarpRate => _simulation.MaxPhysicsWarpRate;

        public float AirFraction(BodyId body, double radius) => _air.AirFraction(body, radius);
    }
}

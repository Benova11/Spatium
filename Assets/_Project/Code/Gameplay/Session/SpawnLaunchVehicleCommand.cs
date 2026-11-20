using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <summary>Session start: puts the launch vehicle into the universe.</summary>
    public sealed class SpawnLaunchVehicleCommand : IAsyncCommand
    {
        readonly IVehicleFactory _factory;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;
        readonly UniverseAsset _universe;
        readonly VehicleBlueprintAsset _blueprint;

        public SpawnLaunchVehicleCommand(IVehicleFactory factory, IBodyFrames frames, IBodyCatalog bodies, UniverseAsset universe, VehicleBlueprintAsset blueprint)
        {
            _factory = factory;
            _frames = frames;
            _bodies = bodies;
            _universe = universe;
            _blueprint = blueprint;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            // Interim placement until the pad hold lands (Sprint 1 T5): a 400 km circular orbit over the launch site.
            BodyId body = BodyDefinitionMapper.IdOf(_universe.LaunchBody);
            CelestialBodyDefinition definition = _bodies.Get(body);
            var where = new GeodeticCoordinate(
                _universe.LaunchLatitudeDegrees * MathD.DegreesToRadians,
                _universe.LaunchLongitudeDegrees * MathD.DegreesToRadians,
                400000.0);
            Vector3d position = _frames.SurfacePosition(body, where, _universe.StartTime);
            Vector3d up = position.Normalized;
            Vector3d east = Vector3d.Cross(definition.RotationAxis, up).Normalized;
            double speed = System.Math.Sqrt(definition.GravitationalParameter / position.Magnitude);
            QuaternionD attitude = QuaternionD.LookRotation(east, up);

            _factory.Create(VehicleDefinitionMapper.ToBlueprint(_blueprint),
                new VehiclePlacement(body, new StateVector(position, east * speed), attitude, Vector3d.Zero, Situation.Flying));
            return UniTask.CompletedTask;
        }
    }
}

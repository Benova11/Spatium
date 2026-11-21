using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// Draws loose rocks on the ground round the camera while terrain patches draw the body and the camera is near the ground
    /// (Sprint 4 T7b; visual only — the contact model does not know them, so none appears under the vehicle). The scatter
    /// (<see cref="IRockField"/>) is gathered again when the camera has moved a little; every frame the rocks are posed through
    /// the floating origin from their body-fixed places. Runs after the terrain presenter.
    /// </summary>
    public sealed class RockPresenter : IFramePresenter
    {
        readonly IFloatingOrigin _origin;
        readonly ICameraPose _camera;
        readonly IUniverseReader _universe;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;
        readonly ITerrainActivation _activation;
        readonly IRockField _field;
        readonly RockScene _scene;
        readonly List<RockInstance> _rocks = new List<RockInstance>();
        Vector3d _gatheredAt;
        BodyId _gatheredOn;

        public RockPresenter(IFloatingOrigin origin, ICameraPose camera, IUniverseReader universe, ISolarSystem solarSystem,
            ITerrainActivation activation, IRockField field, RockScene scene)
        {
            _origin = origin;
            _camera = camera;
            _universe = universe;
            _frames = solarSystem.Frames;
            _bodies = solarSystem.Bodies;
            _activation = activation;
            _field = field;
            _scene = scene;
        }

        /// <summary>How many rocks are drawn (diagnostics).</summary>
        public int DrawnCount => _rocks.Count;

        public void Present(float frameSeconds)
        {
            BodyId body = _origin.Body;
            double radius = _bodies.Get(body).Radius;
            SkyPlanetProfile look = _scene.Bodies.Get(body).SkyProfile;
            QuaternionD inertialFromBody = _frames.BodyFixedToInertial(body, _origin.Time);
            Vector3d camera = inertialFromBody.Inverse.Rotate(_origin.Position + SceneSpace.ToCore(_camera.Position));
            TerrainSettings settings = _scene.Settings;

            if (look.RockMeshes.Count == 0 || !_activation.IsActive(body, _origin.Position.Magnitude - radius, out BodyHeightField field)
                || !NearGround(field, radius, camera, settings))
            {
                _rocks.Clear();
                _scene.Views.HideFrom(0);
                // Gather afresh when rocks are wanted again, wherever the camera is then.
                _gatheredOn = BodyId.None;
                return;
            }

            if (body != _gatheredOn || (camera - _gatheredAt).SqrMagnitude > settings.RockRefresh * settings.RockRefresh)
            {
                Vector3d vehicle = camera;
                if (_universe.TryGetActiveVehicle(out IVehicleReader active) && active.ReferenceBody == body)
                {
                    vehicle = inertialFromBody.Inverse.Rotate(active.Position);
                }

                _field.Collect(field, radius, camera, vehicle, look.RockMeshes.Count, _rocks);
                _gatheredAt = camera;
                _gatheredOn = body;
            }

            Quaternion sceneRotation = SceneSpace.ToScene(inertialFromBody);
            for (int i = 0; i < _rocks.Count; i++)
            {
                RockInstance rock = _rocks[i];
                _scene.Views.Show(i, look.RockMeshes[rock.Mesh], look.RockMaterial, _origin.ToScene(body, inertialFromBody.Rotate(rock.Position)),
                    sceneRotation * rock.Rotation, rock.Scale);
            }

            _scene.Views.HideFrom(_rocks.Count);
        }

        /// <summary>True when the camera is within twice the scatter radius of the ground under it.</summary>
        static bool NearGround(BodyHeightField field, double radius, Vector3d camera, TerrainSettings settings)
        {
            HeightFieldPatchBuilder.ToLatLon(camera.Normalized, out double lat, out double lon);
            return camera.Magnitude - radius - field.Sample(lat, lon).Height < 2.0 * settings.RockRadius;
        }
    }
}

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
    /// (<see cref="IRockField"/>) is gathered again when the camera has moved a little or the rocks come back into view, and posed
    /// then, relative to the gather's anchor; every frame only the anchor is posed through the floating origin. Runs after the terrain presenter.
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
        readonly RockGather _gather = new RockGather();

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
                _gather.Hidden();
                return;
            }

            Quaternion sceneRotation = SceneSpace.ToScene(inertialFromBody);
            if (_gather.Due(body, camera, settings.RockRefresh))
            {
                Vector3d vehicle = camera;
                if (_universe.TryGetActiveVehicle(out IVehicleReader active) && active.ReferenceBody == body)
                {
                    vehicle = inertialFromBody.Inverse.Rotate(active.Position);
                }

                _field.Collect(field, radius, camera, vehicle, look.RockMeshes.Count, _rocks);
                _gather.Gathered(body, camera);
                // Posed once per gather, relative to the anchor (the camera's place then): metres, precise in a float.
                for (int i = 0; i < _rocks.Count; i++)
                {
                    RockInstance rock = _rocks[i];
                    _scene.Views.Show(i, look.RockMeshes[rock.Mesh], look.RockMaterial, SceneSpace.ToScene(rock.Position - camera), rock.Rotation, rock.Scale);
                }

                _scene.Views.HideFrom(_rocks.Count);
            }

            // Every frame only the root moves: the anchor through the floating origin, turned with the body.
            _scene.Views.SetRoot(_origin.ToScene(body, inertialFromBody.Rotate(_gather.Anchor)), sceneRotation);
        }

        /// <summary>True when the camera is within twice the scatter radius of the ground under it.</summary>
        static bool NearGround(BodyHeightField field, double radius, Vector3d camera, TerrainSettings settings)
        {
            HeightFieldPatchBuilder.ToLatLon(camera.Normalized, out double lat, out double lon);
            return camera.Magnitude - radius - field.Sample(lat, lon).Height < 2.0 * settings.RockRadius;
        }
    }
}

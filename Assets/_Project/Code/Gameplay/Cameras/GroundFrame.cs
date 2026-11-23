using Spatium.Core.Math;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The external views' frame near the ground (planning UX §7.7; shared by CHASE and DOWN): the local vertical, the bearing's
    /// reference — local north, or below the ground height on an airless body the surface velocity's heading, eased so the chase
    /// swings round smoothly — and the terrain clearance. Ticked once a frame by the camera presenter, whichever view is active.
    /// </summary>
    public sealed class GroundFrame
    {
        readonly ICameraFocus _focus;
        readonly CameraRigSettings _settings;
        readonly GroundCameraSources _ground;
        readonly Spatium.Gameplay.Cockpit.IViewPreferences _preferences;
        Vector3 _reference;

        public GroundFrame(ICameraFocus focus, CameraRigSettings settings, GroundCameraSources ground, Spatium.Gameplay.Cockpit.IViewPreferences preferences)
        {
            _preferences = preferences;
            _focus = focus;
            _settings = settings;
            _ground = ground;
        }

        /// <summary>Below the ground height on an airless body (the ground-relative chase and the DOWN look apply).</summary>
        public bool NearGround => _ground.Landing.SurfaceColumn && _ground.Landing.RadarAltitude < _settings.GroundRelativeBelow;

        /// <summary><see cref="NearGround"/> as of this frame's <see cref="Tick"/>.</summary>
        public bool Near { get; private set; }

        /// <summary>The local vertical, scene space (unit), as of this frame's <see cref="Tick"/>.</summary>
        public Vector3 Up { get; private set; } = Vector3.up;

        /// <summary>The bearing's reference (unit, horizontal), as of this frame's <see cref="Tick"/>.</summary>
        public Vector3 Reference => _reference;

        public void Tick(float frameSeconds)
        {
            Near = NearGround;
            Up = _focus.LocalUp;
            Vector3 target = _focus.LocalNorth;
            Vector3d heading = _ground.Landing.SurfaceHeading;
            if (Near && heading.SqrMagnitude > 0)
            {
                Vector3 scene = SceneSpace.ToScene(heading);
                target = (scene - Up * Vector3.Dot(scene, Up)).normalized;
            }

            if (_reference.sqrMagnitude < 0.5f)
            {
                _reference = target;
            }

            // Reduce motion (UX §12): the swing is a cut.
            float blend = _preferences.ReduceMotion ? 1f : 1f - Mathf.Exp(-frameSeconds / Mathf.Max(1e-3f, _settings.GroundRelativeEaseSeconds));
            Vector3 eased = Vector3.Slerp(_reference, target, blend);
            eased -= Up * Vector3.Dot(eased, Up);
            _reference = eased.sqrMagnitude > 1e-6f ? eased.normalized : target;
        }

        /// <summary>Lifts a scene point to the rig's clearance above the terrain under it (Core's surface query at the origin's time).</summary>
        public Vector3 AboveTerrain(Vector3 scene)
        {
            IFloatingOrigin origin = _ground.Origin;
            Vector3d bci = origin.Position + SceneSpace.ToCore(scene);
            double height = _ground.Surface.AltitudeAboveGround(origin.Body, bci, origin.Time);
            return double.IsNaN(height) || height >= _settings.TerrainClearance ? scene : scene + Up * (float)(_settings.TerrainClearance - height);
        }
    }
}

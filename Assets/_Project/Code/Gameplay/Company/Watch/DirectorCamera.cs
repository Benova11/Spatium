using System;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>The director's shots, in the order the manual override cycles them (UX §5.3).</summary>
    public enum DirectorShotKind
    {
        /// <summary>The pad, wide, from the ground.</summary>
        PadWide = 0,

        /// <summary>A long lens tracking from the ground.</summary>
        Tracking = 1,

        /// <summary>A chase from behind and to one side.</summary>
        Chase = 2,

        /// <summary>Onboard, looking down the stack.</summary>
        Onboard = 3,

        /// <summary>From ahead, on the nose.</summary>
        Nose = 4,

        /// <summary>The upper stage with the Earth below and its limb.</summary>
        Limb = 5,

        /// <summary>Close on the payload as it goes.</summary>
        Release = 6,
    }

    /// <summary>What a shot frames, in scene space, this frame.</summary>
    public readonly struct DirectorFrame
    {
        public DirectorFrame(Vector3 focus, Vector3 up, Vector3 nose, Vector3 side, float extent, Vector3 pad, Vector3 padEast, Vector3 padNorth, Vector3 padUp)
        {
            Focus = focus;
            Up = up;
            Nose = nose;
            Side = side;
            Extent = extent;
            Pad = pad;
            PadEast = padEast;
            PadNorth = padNorth;
            PadUp = padUp;
        }

        /// <summary>The vehicle's centre of mass.</summary>
        public Vector3 Focus { get; }

        /// <summary>The local vertical at the vehicle.</summary>
        public Vector3 Up { get; }

        /// <summary>The way the vehicle's nose points.</summary>
        public Vector3 Nose { get; }

        /// <summary>A horizontal direction across the vehicle's axis (the pad's east when the vehicle stands upright).</summary>
        public Vector3 Side { get; }

        /// <summary>The vehicle's reach from its centre of mass, m.</summary>
        public float Extent { get; }

        public Vector3 Pad { get; }
        public Vector3 PadEast { get; }
        public Vector3 PadNorth { get; }
        public Vector3 PadUp { get; }
    }

    /// <summary>One of the director's shots (a registered strategy: the camera never branches on which it holds).</summary>
    public interface IDirectorShot
    {
        DirectorShotKind Kind { get; }

        /// <summary>The pose and the vertical field of view, degrees.</summary>
        CameraShot Frame(in DirectorFrame frame, out float fieldOfView);
    }

    /// <summary>The shots' numbers (m, degrees; one home), written out with the shots below.</summary>
    static class Shots
    {
        public static Quaternion Look(Vector3 from, Vector3 at, Vector3 up)
        {
            Vector3 forward = at - from;
            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = Vector3.forward;
            }

            // An up along the view (looking straight down the stack) has no roll to give: any horizontal does.
            if (Vector3.Cross(forward.normalized, up).sqrMagnitude < 1e-4f)
            {
                up = Vector3.Cross(forward, Vector3.right).sqrMagnitude > 1e-4f ? Vector3.Cross(forward, Vector3.right) : Vector3.forward;
            }

            return Quaternion.LookRotation(forward, up);
        }

        /// <summary>The field of view that makes <paramref name="size"/> m fill the frame's height at <paramref name="distance"/> m, clamped.</summary>
        public static float Lens(float size, float distance, float min, float max) =>
            Mathf.Clamp(2f * Mathf.Atan2(size * 0.5f, Mathf.Max(1f, distance)) * Mathf.Rad2Deg, min, max);
    }

    /// <summary>The pad at dawn: from the east side, low, the whole rocket and its tower in frame.</summary>
    public sealed class PadWideShot : IDirectorShot
    {
        public DirectorShotKind Kind => DirectorShotKind.PadWide;

        public CameraShot Frame(in DirectorFrame f, out float fieldOfView)
        {
            float distance = Mathf.Max(150f, f.Extent * 5.5f);
            Vector3 position = f.Pad + f.PadEast * distance * 0.82f - f.PadNorth * distance * 0.57f + f.PadUp * 9f;
            Vector3 target = Vector3.Lerp(f.Pad + f.PadUp * f.Extent * 1.15f, f.Focus, 0.6f);
            fieldOfView = 34f;
            return new CameraShot(position, Shots.Look(position, target, f.PadUp));
        }
    }

    /// <summary>A long lens on the ground, two kilometres off, holding the rocket as it climbs.</summary>
    public sealed class TrackingShot : IDirectorShot
    {
        public DirectorShotKind Kind => DirectorShotKind.Tracking;

        public CameraShot Frame(in DirectorFrame f, out float fieldOfView)
        {
            Vector3 position = f.Pad + f.PadEast * 1500f + f.PadNorth * 1100f + f.PadUp * 20f;
            fieldOfView = Shots.Lens(f.Extent * 5f, (f.Focus - position).magnitude, 0.6f, 30f);
            return new CameraShot(position, Shots.Look(position, f.Focus, f.PadUp));
        }
    }

    /// <summary>From behind and to one side, the plume in frame.</summary>
    public sealed class ChaseShot : IDirectorShot
    {
        public DirectorShotKind Kind => DirectorShotKind.Chase;

        public CameraShot Frame(in DirectorFrame f, out float fieldOfView)
        {
            Vector3 position = f.Focus - f.Nose * f.Extent * 3.4f + f.Side * f.Extent * 2.6f + f.Up * f.Extent * 0.6f;
            fieldOfView = 36f;
            return new CameraShot(position, Shots.Look(position, f.Focus - f.Nose * f.Extent * 0.3f, f.Up));
        }
    }

    /// <summary>On the vehicle's skin near the top, looking back down the stack: the booster falls away in it.</summary>
    public sealed class OnboardShot : IDirectorShot
    {
        public DirectorShotKind Kind => DirectorShotKind.Onboard;

        public CameraShot Frame(in DirectorFrame f, out float fieldOfView)
        {
            Vector3 position = f.Focus + f.Nose * f.Extent * 0.55f + f.Side * (3.2f + f.Extent * 0.05f);
            Vector3 target = f.Focus - f.Nose * f.Extent * 1.2f + f.Side * 0.6f;
            fieldOfView = 62f;
            return new CameraShot(position, Shots.Look(position, target, f.Side));
        }
    }

    /// <summary>From ahead of the nose, to one side: the nose cover's halves come towards it.</summary>
    public sealed class NoseShot : IDirectorShot
    {
        public DirectorShotKind Kind => DirectorShotKind.Nose;

        public CameraShot Frame(in DirectorFrame f, out float fieldOfView)
        {
            Vector3 position = f.Focus + f.Nose * f.Extent * 2.0f + f.Side * f.Extent * 1.5f + f.Up * f.Extent * 0.5f;
            fieldOfView = 38f;
            return new CameraShot(position, Shots.Look(position, f.Focus + f.Nose * f.Extent * 0.6f, f.Up));
        }
    }

    /// <summary>The upper stage from above and behind, the Earth under it and its limb across the frame.</summary>
    public sealed class LimbShot : IDirectorShot
    {
        public DirectorShotKind Kind => DirectorShotKind.Limb;

        public CameraShot Frame(in DirectorFrame f, out float fieldOfView)
        {
            Vector3 position = f.Focus - f.Nose * f.Extent * 2.6f + f.Side * f.Extent * 2.2f + f.Up * f.Extent * 1.1f;
            fieldOfView = 48f;
            return new CameraShot(position, Shots.Look(position, f.Focus + f.Nose * f.Extent * 0.4f, f.Up));
        }
    }

    /// <summary>Close on the top of the stage as the payload goes.</summary>
    public sealed class ReleaseShot : IDirectorShot
    {
        public DirectorShotKind Kind => DirectorShotKind.Release;

        public CameraShot Frame(in DirectorFrame f, out float fieldOfView)
        {
            // From the side, level with the top of the stage: the payload drifts out along the nose, across the frame.
            Vector3 position = f.Focus + f.Nose * (f.Extent * 1.5f) + f.Side * (f.Extent * 2.4f + 12f) + f.Up * (f.Extent * 0.4f);
            fieldOfView = 42f;
            return new CameraShot(position, Shots.Look(position, f.Focus + f.Nose * (f.Extent * 1.4f), f.Up));
        }
    }

    /// <summary>The director's shots, one table (the manual override cycles it in this order).</summary>
    public sealed class DirectorShotTable
    {
        readonly IDirectorShot[] _shots;

        public DirectorShotTable(params IDirectorShot[] shots)
        {
            if (shots == null || shots.Length == 0) throw new ArgumentException("The director needs a shot.", nameof(shots));
            _shots = shots;
        }

        public int Count => _shots.Length;

        public IDirectorShot this[int index] => _shots[index];

        public int IndexOf(DirectorShotKind kind)
        {
            for (int i = 0; i < _shots.Length; i++)
            {
                if (_shots[i].Kind == kind)
                {
                    return i;
                }
            }

            return 0;
        }
    }

    /// <summary>The spectator's hand on the camera: the next shot, until the director's next cut.</summary>
    public interface IDirectorCameraCommands
    {
        void CycleShot();

        DirectorShotKind Shot { get; }

        /// <summary>True while the shot is the spectator's choice.</summary>
        bool Manual { get; }
    }

    /// <summary>
    /// The watched flight's camera (S8 T6; UX §5.3): an automatic sequence of shots cut on the flight's beats — the pad wide through
    /// ignition, the long lens once the tower is clear, the chase through max-q, onboard for the staging, the nose for its cover, the
    /// limb for the upper stage's burn and the release close — with a manual override that cycles the shots and lasts until the next
    /// cut. Poses are computed in the scene's own space from the focus and the launch site's frame (the floating origin moves under
    /// both). It stands where the Test Range's flight camera stands in the frame order and answers the same read-only roles.
    /// </summary>
    public sealed class DirectorCamera : IFramePresenter, ICameraPose, ICameraProjection, IDirectorCameraCommands
    {
        /// <summary>The cuts' timing, s: the pad shot holds this long after lift-off; the onboard and nose shots lead and trail their beats by these.</summary>
        const double PadHold = 8.0, StagingLead = 10.0, StagingTrail = 14.0, NoseLead = 6.0, NoseTrail = 10.0;

        /// <summary>The onboard shot holds the separation this long before a cut to the nose (a nose cover that goes right after the staging), s.</summary>
        const double SeparationHold = 0.4;

        readonly CameraView _view;
        readonly ICameraFocus _focus;
        readonly IWatchFlight _flight;
        readonly DirectorCameraSources _sources;
        readonly DirectorShotTable _shots;
        readonly CameraRigSettings _settings;
        int _auto, _manual = -1;
        bool _lensSet;

        public DirectorCamera(CameraView view, ICameraFocus focus, IWatchFlight flight, DirectorCameraSources sources, DirectorShotTable shots, CameraRigSettings settings)
        {
            _view = view;
            _focus = focus;
            _flight = flight;
            _sources = sources;
            _shots = shots;
            _settings = settings;
        }

        public Vector3 Position { get; private set; }

        public Vector3 Forward { get; private set; } = Vector3.forward;

        public Vector2 PixelSize => _view.PixelSize;

        public bool TryProject(Vector3 scene, out Vector2 pixels, out float pixelsPerMetre) => _view.TryProject(scene, out pixels, out pixelsPerMetre);

        public DirectorShotKind Shot => _shots[_manual >= 0 ? _manual : _auto].Kind;

        public bool Manual => _manual >= 0;

        public void CycleShot() => _manual = ((_manual >= 0 ? _manual : _auto) + 1) % _shots.Count;

        public void Present(float frameSeconds)
        {
            int auto = _shots.IndexOf(Scheduled());
            if (auto != _auto)
            {
                // A cut of the director's ends the spectator's override.
                _auto = auto;
                _manual = -1;
            }

            if (!_lensSet)
            {
                _lensSet = true;
                _view.SetClipPlanes(_settings.NearClip, _settings.FarClip);
            }

            _view.SetActive(true);
            DirectorFrame frame = _sources.Frame(_focus);
            CameraShot shot = _shots[_manual >= 0 ? _manual : _auto].Frame(in frame, out float fieldOfView);
            _view.SetFieldOfView(fieldOfView);
            Position = shot.Position;
            Forward = shot.Rotation * Vector3.forward;
            _view.SetPose(shot.Position, shot.Rotation);
        }

        /// <summary>The one table from where the flight stands to the director's shot.</summary>
        DirectorShotKind Scheduled()
        {
            switch (_flight.Phase)
            {
                case WatchPhase.Standby:
                case WatchPhase.Countdown:
                    return DirectorShotKind.PadWide;
                case WatchPhase.Orbit:
                    return DirectorShotKind.Limb;
                case WatchPhase.Released:
                    return DirectorShotKind.Release;
                case WatchPhase.Lost:
                case WatchPhase.Result:
                    // The camera holds on the moment (UX §5.4).
                    return _shots[_auto].Kind;
            }

            double time = _flight.MissionTime;
            double staging = BeatTime(WatchBeatKind.Staging), nose = BeatTime(WatchBeatKind.NoseCover), maxQ = BeatTime(WatchBeatKind.MaxQ);
            if (time < PadHold)
            {
                return DirectorShotKind.PadWide;
            }

            // The nose cover's shot never cuts into the separation itself: on a vehicle that drops its cover a second after staging, the
            // onboard view holds the separation and the cut to the nose comes right behind it (both events in one external view).
            double noseFrom = double.IsNaN(staging) ? nose - NoseLead : System.Math.Max(nose - NoseLead, System.Math.Min(nose, staging + SeparationHold));
            if (!double.IsNaN(nose) && time >= noseFrom && time < nose + NoseTrail)
            {
                return DirectorShotKind.Nose;
            }

            if (!double.IsNaN(staging) && time >= staging - StagingLead && time < staging + StagingTrail)
            {
                return DirectorShotKind.Onboard;
            }

            if (double.IsNaN(staging) || time < staging)
            {
                // The long lens until the air is thickest, then the chase to the staging.
                return double.IsNaN(maxQ) || time < maxQ - StagingLead ? DirectorShotKind.Tracking : DirectorShotKind.Chase;
            }

            return DirectorShotKind.Limb;
        }

        double BeatTime(WatchBeatKind kind)
        {
            for (int i = 0; i < _flight.Beats.Count; i++)
            {
                if (_flight.Beats[i].Kind == kind)
                {
                    return _flight.Beats[i].Time;
                }
            }

            return double.NaN;
        }
    }

    /// <summary>What the director's shots are framed from: the vehicle's axis and the launch site's frame, in scene space at the render time.</summary>
    public sealed class DirectorCameraSources
    {
        readonly IUniverseReader _universe;
        readonly ISimulationCoordinator _coordinator;
        readonly IFloatingOrigin _origin;
        readonly ILaunchSiteFrame _site;
        Vector3 _nose = Vector3.up, _side = Vector3.right;

        public DirectorCameraSources(IUniverseReader universe, ISimulationCoordinator coordinator, IFloatingOrigin origin, ILaunchSiteFrame site)
        {
            _universe = universe;
            _coordinator = coordinator;
            _origin = origin;
            _site = site;
        }

        public DirectorFrame Frame(ICameraFocus focus)
        {
            SurfaceSiteFrame site = _site.FrameAt(_coordinator.RenderTime);
            Vector3 pad = _origin.ToScene(_site.Body, site.Position);
            Vector3 east = SceneSpace.ToScene(site.East), north = SceneSpace.ToScene(site.North), padUp = SceneSpace.ToScene(site.Up);
            Vector3 up = focus.LocalUp;
            if (_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                QuaternionD attitude = QuaternionD.Slerp(vehicle.PreviousAttitude, vehicle.Attitude, _coordinator.InterpolationAlpha);
                _nose = SceneSpace.ToScene(attitude.Rotate(Vector3d.UnitZ)).normalized;
                // Across the axis and level: the pad's east while the vehicle stands upright (the nose along the vertical has no side of its own).
                Vector3 across = Vector3.Cross(up, _nose);
                _side = across.sqrMagnitude > 1e-3f ? across.normalized : east;
            }

            return new DirectorFrame(focus.FocusPoint, up, _nose, _side, Mathf.Max(2f, focus.Extent), pad, east, north, padUp);
        }
    }
}

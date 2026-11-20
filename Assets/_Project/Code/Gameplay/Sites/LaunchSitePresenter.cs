using Spatium.Core.Math;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>Places the launch facility in the scene: it rides the rotating body past the floating origin.</summary>
    public sealed class LaunchSitePresenter : IFramePresenter
    {
        readonly ILaunchSiteFrame _site;
        readonly IFloatingOrigin _origin;
        readonly LaunchSiteView _view;
        readonly ScenePresentationSettings _settings;

        public LaunchSitePresenter(ILaunchSiteFrame site, IFloatingOrigin origin, LaunchSiteView view, ScenePresentationSettings settings)
        {
            _site = site;
            _origin = origin;
            _view = view;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            SurfaceSiteFrame frame = _site.FrameAt(_origin.Time);
            Vector3d offset = _origin.OffsetTo(_site.Body, frame.Position);
            double range = _settings.LaunchSiteRange;
            bool visible = offset.SqrMagnitude < range * range;
            _view.SetVisible(visible);
            if (visible)
            {
                _view.SetPose(SceneSpace.ToScene(offset),
                    Quaternion.LookRotation(SceneSpace.ToScene(frame.North), SceneSpace.ToScene(frame.Up)));
            }
        }
    }
}

using Spatium.Core.Math;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>Places the launch facility in the scene: it rides the rotating body past the floating origin.</summary>
    public sealed class LaunchSitePresenter : IFramePresenter
    {
        /// <summary>Beyond this distance the facility is not drawn, metres.</summary>
        const double VisibleRange = 250000.0;

        readonly ILaunchSiteFrame _site;
        readonly IFloatingOrigin _origin;
        readonly LaunchSiteView _view;

        public LaunchSitePresenter(ILaunchSiteFrame site, IFloatingOrigin origin, LaunchSiteView view)
        {
            _site = site;
            _origin = origin;
            _view = view;
        }

        public void Present(float frameSeconds)
        {
            SurfaceSiteFrame frame = _site.FrameAt(_origin.Time);
            Vector3d offset = _origin.OffsetTo(_site.Body, frame.Position);
            bool visible = offset.SqrMagnitude < VisibleRange * VisibleRange;
            _view.SetVisible(visible);
            if (visible)
            {
                _view.SetPose(SceneSpace.ToScene(offset),
                    Quaternion.LookRotation(SceneSpace.ToScene(frame.North), SceneSpace.ToScene(frame.Up)));
            }
        }
    }
}

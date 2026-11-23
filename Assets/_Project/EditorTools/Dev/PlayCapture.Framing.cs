using Spatium.Gameplay.Cameras;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// UX gate N5's proof in every capture's log line: in the chase view, how tall the vehicle stands on the capture (its reach from the
    /// centre of mass over the camera's distance, <see cref="ChaseFraming.PixelHeight"/> — the rule keeps it ≥ 80 px) and where the limb
    /// lies relative to the view's centre (degrees, + above; the rule keeps it within ± band × fov/2 while the body is near).
    /// </summary>
    static partial class PlayCapture
    {
        static string FramingTelemetry(Context context)
        {
            var modes = context.Container.Resolve<ICameraModeReader>();
            if (!modes.IsShown(CameraMode.Chase))
            {
                return "chase off";
            }

            var focus = context.Container.Resolve<ICameraFocus>();
            var pose = context.Container.Resolve<ICameraPose>();
            float fov = context.Container.Resolve<CameraRigSettings>().FieldOfView;
            Vector3 toFocus = focus.FocusPoint - pose.Position;
            double pixels = ChaseFraming.PixelHeight(focus.Extent, Height, fov, toFocus.magnitude);
            // The view's pitch below the local horizontal, and the limb's offset from the view's centre (+ = above).
            float pitchDown = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(pose.Forward, focus.LocalUp), -1f, 1f)) * Mathf.Rad2Deg;
            string limb = float.IsNaN(focus.LimbDepressionDegrees) ? "none" : $"{pitchDown - focus.LimbDepressionDegrees:+0.0;-0.0}deg";
            return $"chase vehicle={pixels:F0}px (reach {focus.Extent:F1} m at {toFocus.magnitude:F0} m) limb={limb}";
        }
    }
}

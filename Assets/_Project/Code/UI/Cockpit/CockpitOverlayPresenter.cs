using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Session;
using Spatium.UI.Hud;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// The HUD over the cockpit (return UX §11.3): in the COCKPIT view the overlay is the setting's — minimal (clock and warp, alert,
    /// hint, PROGRAM block, stage prompt; the rest is on the displays), full, or none — as state classes on the HUD's root that its style
    /// sheet reads. <c>F2</c> still hides everything (the HUD's own toggle); the map (<c>M</c>) shows its own HUD and returns to the
    /// cockpit's on close.
    /// </summary>
    public sealed class CockpitOverlayPresenter : IFramePresenter
    {
        const string Minimal = "hud--cockpit-minimal";
        const string None = "hud--cockpit-none";

        readonly FlightHudView _hud;
        readonly ICameraModeReader _camera;
        readonly IViewPreferences _options;
        int _applied = -1;

        public CockpitOverlayPresenter(FlightHudView hud, ICameraModeReader camera, IViewPreferences options)
        {
            _hud = hud;
            _camera = camera;
            _options = options;
        }

        public void Present(float frameSeconds)
        {
            if (!_hud.TryBind())
            {
                return;
            }

            bool cockpit = _camera.IsShown(CameraMode.Cockpit);
            int overlay = cockpit ? (int)_options.CockpitOverlay : (int)CockpitOverlay.Full;
            if (overlay == _applied)
            {
                return;
            }

            _applied = overlay;
            _hud.SetRegionClass(HudRegion.Root, Minimal, overlay == (int)CockpitOverlay.Minimal);
            _hud.SetRegionClass(HudRegion.Root, None, overlay == (int)CockpitOverlay.None);
        }
    }
}

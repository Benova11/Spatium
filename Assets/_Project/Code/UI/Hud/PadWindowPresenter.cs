using System;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The pad's WINDOW block (UX return-and-entry §5.3; UX gate, the first 30 seconds) from <see cref="IPadWindowModel"/>: in place of the
    /// ORBIT dashes while the vehicle stands on the pad with a target — <c>WINDOW Moon</c>, <c>in 8d 10h 35m · 2031-03-26 01:15 UTC</c>,
    /// <c>plane 28.50 deg, due east - holds the Moon at arrival</c> and <c>[Warp to window ;]</c>, which engages the same <c>;</c> event
    /// (Core's launch-window event). Without a target the ORBIT block stays. Touches the view only when a shown value changes.
    /// </summary>
    public sealed class PadWindowPresenter : IFramePresenter, IDisposable
    {
        readonly LandingHudView _view;
        readonly IPadWindowModel _pad;
        readonly IUnitFormatter _format;
        readonly IWarpToEvent _warp;
        readonly FormattedValue _in = new FormattedValue(), _utc = new FormattedValue(), _plane = new FormattedValue();
        readonly System.Text.StringBuilder _compose = new System.Text.StringBuilder(64);
        bool _bound, _lastShown; // the UXML starts with the block hidden
        string _lastTarget;

        public PadWindowPresenter(LandingHudView view, IPadWindowModel pad, IUnitFormatter format, IWarpToEvent warp)
        {
            _view = view;
            _pad = pad;
            _format = format;
            _warp = warp;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_bound)
            {
                _bound = true;
                _view.PadWarpClicked += OnWarp;
            }

            bool shown = _pad.OnPad && _pad.HasWindow;
            bool changed = shown != _lastShown;
            if (changed)
            {
                _lastShown = shown;
                _view.SetRegionClass(LandingHudRegion.PadBlock, "pad-block--none", !shown);
                _view.SetRegionClass(LandingHudRegion.OrbitBlock, "orbit-block--pad", shown);
            }

            if (!shown)
            {
                return;
            }

            string target = _pad.TargetName;
            if (changed || !ReferenceEquals(target, _lastTarget))
            {
                _lastTarget = target;
                _view.SetText(LandingHudText.PadTarget, target);
            }

            var window = _pad.Window;
            if (_format.TimeTo(_pad.TimeToWindow, _in) | _format.Utc(window.LaunchTime, _utc) || changed)
            {
                // The countdown ticks every frame under warp: one string a change, composed in the reused buffer.
                _compose.Clear();
                PlanningText.AppendPadWhen(_compose, _in.Text, _utc.Text, _utc.Unit);
                _view.SetText(LandingHudText.PadWhen, _compose.ToString());
            }

            if (_format.Degrees(window.Inclination, _plane) || changed)
            {
                _compose.Clear();
                PlanningText.AppendPadPlane(_compose, _plane.Text, _plane.Unit, target);
                _view.SetText(LandingHudText.PadPlane, _compose.ToString());
            }
        }

        public void Dispose() => _view.PadWarpClicked -= OnWarp;

        void OnWarp() => _warp.Engage();
    }
}

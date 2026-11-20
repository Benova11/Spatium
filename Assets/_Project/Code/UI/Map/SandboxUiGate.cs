using Spatium.Gameplay.Ui;
using Spatium.UI.Elements;
using Spatium.UI.Hud;
using UnityEngine;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The sandbox's side of <see cref="IUiGate"/>: the HUD, the map overlay and the flight menu share one panel (one
    /// <c>PanelSettings</c>, sorted HUD over overlay, menu over both), so a screen point is over the UI when that panel picks an
    /// element there (the overlay's map layers are pick-through; the open menu's full-screen root picks everywhere); the keyboard
    /// is the UI's while a node component field has focus, and <see cref="IUiKeyboardRelease"/> reverts and blurs that field; the
    /// flight menu is modal. Reads the menu's view, not its presenter: the presenter reads the gated keys.
    /// </summary>
    public sealed class SandboxUiGate : IUiGate, IUiKeyboardRelease
    {
        readonly MapPlanningView _view;
        readonly FlightMenuView _menu;

        public SandboxUiGate(MapPlanningView view, FlightMenuView menu)
        {
            _view = view;
            _menu = menu;
        }

        public bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize) =>
            _view.IsBound && _view.IsOnPanel(PanelPoint.ToPanel(screenPosition, viewportSize, _view.PanelSize));

        public bool HasKeyboard => _view.IsBound && _view.HasTextFocus;

        public bool IsModal => _menu.IsOpen;

        public void ReleaseKeyboard()
        {
            if (_view.IsBound)
            {
                _view.RevertFocusedField();
            }
        }
    }
}

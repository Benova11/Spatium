using Spatium.Gameplay.Ui;
using Spatium.UI.Elements;
using Spatium.UI.Hud;
using Spatium.UI.Saves;
using Spatium.UI.Settings;
using UnityEngine;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The sandbox's side of <see cref="IUiGate"/>: the HUD, the map overlay, the flight menu and its pages (the save and settings screens)
    /// share one panel (one <c>PanelSettings</c>, sorted HUD over overlay, menu over both, pages over the menu), so a screen point is over the
    /// UI when that panel picks an element there (the overlay's map layers are pick-through; an open menu's or page's full-screen root picks
    /// everywhere); the keyboard is the UI's while a node component field or the save name has focus, and <see cref="IUiKeyboardRelease"/>
    /// takes it back; the flight menu and its pages are modal. Reads the views, not their presenters: the presenters read the gated keys.
    /// </summary>
    public sealed class SandboxUiGate : IUiGate, IUiKeyboardRelease
    {
        readonly MapPlanningView _view;
        readonly FlightMenuView _menu;
        readonly SaveScreenView _saves;
        readonly SettingsScreenView _settings;

        public SandboxUiGate(MapPlanningView view, FlightMenuView menu, SaveScreenView saves, SettingsScreenView settings)
        {
            _view = view;
            _menu = menu;
            _saves = saves;
            _settings = settings;
        }

        public bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize) =>
            _view.IsBound && _view.IsOnPanel(PanelPoint.ToPanel(screenPosition, viewportSize, _view.PanelSize));

        public bool HasKeyboard => (_view.IsBound && _view.HasTextFocus) || _saves.HasTextFocus;

        public bool IsModal => _menu.IsOpen || _saves.IsOpen || _settings.IsOpen;

        public void ReleaseKeyboard()
        {
            if (_view.IsBound)
            {
                _view.RevertFocusedField();
            }

            _saves.ReleaseName();
        }
    }
}

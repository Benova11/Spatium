using Spatium.Gameplay.Ui;
using Spatium.UI.Elements;
using Spatium.UI.Hud;
using UnityEngine;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The sandbox's side of <see cref="IUiGate"/>: the HUD and the map overlay share one panel, so a screen point is over the
    /// UI when that panel picks an element there (the overlay's map layers are pick-through); the keyboard is the UI's while a
    /// node component field has focus; the flight menu is modal.
    /// </summary>
    public sealed class SandboxUiGate : IUiGate
    {
        readonly MapPlanningView _view;
        readonly IFlightMenu _menu;

        public SandboxUiGate(MapPlanningView view, IFlightMenu menu)
        {
            _view = view;
            _menu = menu;
        }

        public bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize) =>
            _view.IsBound && _view.IsOnPanel(PanelPoint.ToPanel(screenPosition, viewportSize, _view.PanelSize));

        public bool HasKeyboard => _view.IsBound && _view.HasTextFocus;

        public bool IsModal => _menu.IsOpen;
    }
}

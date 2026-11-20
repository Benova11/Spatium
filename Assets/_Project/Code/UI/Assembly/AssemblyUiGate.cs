using Spatium.Gameplay.Assembly;
using UnityEngine;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The UI's side of <see cref="IAssemblyUiGate"/>: a screen point is over the UI when the screen's panel picks an element
    /// there (layers and the overlay are pick-through), the keyboard is the UI's while one of its text fields has focus, and the
    /// screen is modal while a menu, a sheet or the craft browser is up.
    /// </summary>
    public sealed class AssemblyUiGate : IAssemblyUiGate
    {
        readonly AssemblyScreenView _view;

        public AssemblyUiGate(AssemblyScreenView view)
        {
            _view = view;
        }

        public bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize) =>
            _view.IsBound && _view.IsOnPanel(ToPanel(screenPosition, viewportSize, _view.PanelSize));

        public bool HasKeyboard => _view.IsBound && _view.HasTextFocus;

        public bool IsModal => _view.IsBound && _view.IsModalOpen;

        /// <summary>A screen point (pixels from the bottom-left of a viewport) in panel pixels (from the top-left).</summary>
        public static Vector2 ToPanel(Vector2 screen, Vector2 viewport, Vector2 panel)
        {
            if (viewport.x < 1f || viewport.y < 1f)
            {
                return screen;
            }

            return new Vector2(screen.x * panel.x / viewport.x, (viewport.y - screen.y) * panel.y / viewport.y);
        }
    }
}

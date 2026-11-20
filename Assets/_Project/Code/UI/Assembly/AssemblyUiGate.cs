using Spatium.Gameplay.Ui;
using Spatium.UI.Elements;
using UnityEngine;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The assembly screen's side of <see cref="IUiGate"/>: a screen point is over the UI when the screen's panel picks an element
    /// there (layers and the overlay are pick-through), the keyboard is the UI's while one of its text fields has focus, and the
    /// screen is modal while a menu, a sheet or the craft browser is up.
    /// </summary>
    public sealed class AssemblyUiGate : IUiGate
    {
        readonly AssemblyScreenView _view;

        public AssemblyUiGate(AssemblyScreenView view)
        {
            _view = view;
        }

        public bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize) =>
            _view.IsBound && _view.IsOnPanel(PanelPoint.ToPanel(screenPosition, viewportSize, _view.PanelSize));

        public bool HasKeyboard => _view.IsBound && _view.HasTextFocus;

        public bool IsModal => _view.IsBound && _view.IsModalOpen;
    }
}

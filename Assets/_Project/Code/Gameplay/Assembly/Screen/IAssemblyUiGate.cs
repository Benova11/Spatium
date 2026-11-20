using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// What the hall's 3D input must leave to the screen's UI (implemented by the UI layer, read by the hall's pointer and
    /// camera presenters): a pointer over a UI panel neither picks, places nor orbits, and keys typed into a text field are
    /// not hall commands.
    /// </summary>
    public interface IAssemblyUiGate
    {
        /// <summary>
        /// True when the pointer at <paramref name="screenPosition"/> (pixels from the bottom-left of a viewport of
        /// <paramref name="viewportSize"/> pixels) is over a UI panel.
        /// </summary>
        bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize);

        /// <summary>True while a UI text field has the keyboard (the hall's keys are ignored).</summary>
        bool HasKeyboard { get; }
    }
}

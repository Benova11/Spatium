using UnityEngine;

namespace Spatium.Gameplay.Ui
{
    /// <summary>
    /// What a scene's 3D input must leave to its UI (implemented by the UI layer per scene — the assembly hall's screen, the
    /// sandbox's HUD and map overlay — and read by the pointer and camera presenters): a pointer over a UI panel neither picks,
    /// places, plans nor orbits, keys typed into a text field are not scene commands, and while a modal layer is up no scene key
    /// acts (its <c>Esc</c> answers the layer, not the scene).
    /// </summary>
    public interface IUiGate
    {
        /// <summary>
        /// True when the pointer at <paramref name="screenPosition"/> (pixels from the bottom-left of a viewport of
        /// <paramref name="viewportSize"/> pixels) is over a UI panel.
        /// </summary>
        bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize);

        /// <summary>True while a UI text field has the keyboard (the scene's keys are ignored).</summary>
        bool HasKeyboard { get; }

        /// <summary>
        /// True while a modal layer is up — a confirm sheet, the craft browser or a menu: the scene ignores its keys. The scene's input
        /// runs before the UI's keys in the frame order, so the <c>Esc</c> that closes a layer is not also read by the scene.
        /// </summary>
        bool IsModal { get; }
    }
}

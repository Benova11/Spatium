namespace Spatium.Gameplay.Ui
{
    /// <summary>
    /// The UI's side of <c>Esc</c> while a text field holds the keyboard (planning UX §3.2 numeric entry: <c>Esc</c> reverts): the
    /// field's entry is abandoned (its value rewritten) and the field gives the keyboard back. A no-op when no field has it.
    /// </summary>
    public interface IUiKeyboardRelease
    {
        /// <summary>Reverts and blurs the focused text field, if any.</summary>
        void ReleaseKeyboard();
    }
}

using Spatium.Core.Assembly;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall's placement commands (UX §4, §5), for the UI's catalogue and buttons and for scripted runs: everything the
    /// pointer and keys do, without a mouse. Edits go to Core's <c>IVehicleDesignEditor</c>; a refused edit is reported in
    /// <see cref="IAssemblyInteraction.LastEdit"/> and changes nothing.
    /// </summary>
    public interface IAssemblyCommands
    {
        /// <summary>Puts a new part from the catalogue on the cursor as a ghost (UX §4.1 step 1). Replaces whatever was held.</summary>
        void BeginPlace(string partId);

        /// <summary>Lifts a placed part with everything on its far side from the root onto the cursor (as a left-drag does).</summary>
        void LiftPart(int instanceId);

        /// <summary>Snaps the held ghost to a parent's node as the pointer would; it stays there until the pointer moves.</summary>
        void SnapHeldTo(int parentInstanceId, string parentNodeId);

        /// <summary>
        /// Commits what is held (a click): snapped, it attaches (an engine on a mount fills the ring unless <c>Alt</c>); not
        /// snapped, a new part lies loose on the floor (the first part becomes the root on the stand) and a lifted sub-assembly is
        /// detached to the floor.
        /// </summary>
        void PlaceHeld();

        /// <summary>
        /// <see cref="PlaceHeld()"/> with modifiers, as a click with keys held: <c>Shift</c> keeps a new part's ghost for another
        /// copy; <c>Alt</c> puts an engine on one engine position instead of filling the ring.
        /// </summary>
        void PlaceHeld(AssemblyModifiers modifiers);

        /// <summary>Drops the ghost; nothing changes (right click / <c>Esc</c>).</summary>
        void CancelHeld();

        /// <summary>Selects a placed part; −1 clears the selection.</summary>
        void Select(int instanceId);

        /// <summary>Deletes the selected part's sub-assembly and its symmetry siblings' (<c>Del</c>).</summary>
        void DeleteSelected();

        /// <summary>Deletes the selected sub-assembly with <paramref name="scope"/> (<c>Alt</c>+<c>Del</c>: this part only).</summary>
        void DeleteSelected(EditScope scope);

        /// <summary>Copies the selected sub-assembly and puts the copy on the cursor (<c>Ctrl+D</c>).</summary>
        void DuplicateSelected();

        void Undo();

        void Redo();

        /// <summary>Symmetry ×1 → 2 → 3 → 4 → 6 → 8 (<c>Y</c>).</summary>
        void SymmetryNext();

        /// <summary>Symmetry back one step (<c>Shift+Y</c>).</summary>
        void SymmetryPrevious();

        /// <summary>Turns the ghost (or, with nothing held, rolls the selected part) by <paramref name="steps"/> rotation steps.</summary>
        void Rotate(GhostAxis axis, int steps);

        /// <summary>The ghost back to its unturned orientation (<c>Ctrl+Backspace</c>).</summary>
        void ResetRotation();

        /// <summary>Toggles the radial angle snap (<c>C</c>).</summary>
        void ToggleAngleSnap();

        /// <summary>Toggles the free-node markers when nothing is held (<c>F6</c>).</summary>
        void ToggleNodesOverlay();
    }
}

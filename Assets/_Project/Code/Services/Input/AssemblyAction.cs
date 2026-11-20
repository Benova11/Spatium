using System;

namespace Spatium.Services.Input
{
    /// <summary>
    /// The assembly hall's discrete key actions (vehicle-assembly UX spec §5), one bit each, as pressed this frame. Chords
    /// (<c>Ctrl</c> = <c>Cmd</c> on macOS) are resolved by the input wrapper, so a consumer sees one action, never a key.
    /// </summary>
    [Flags]
    public enum AssemblyAction : long
    {
        None = 0,

        /// <summary><c>W</c>: ghost pitch −90° (15° with fine control).</summary>
        PitchDown = 1L << 0,

        /// <summary><c>S</c>: ghost pitch +90°.</summary>
        PitchUp = 1L << 1,

        /// <summary><c>A</c>: ghost yaw −90°.</summary>
        YawLeft = 1L << 2,

        /// <summary><c>D</c>: ghost yaw +90°.</summary>
        YawRight = 1L << 3,

        /// <summary><c>Q</c>: ghost roll −90°.</summary>
        RollLeft = 1L << 4,

        /// <summary><c>E</c>: ghost roll +90°.</summary>
        RollRight = 1L << 5,

        /// <summary><c>Ctrl+Backspace</c>: reset the ghost's rotation.</summary>
        ResetRotation = 1L << 6,

        /// <summary><c>Y</c>: symmetry ×1 → 2 → 3 → 4 → 6 → 8.</summary>
        SymmetryNext = 1L << 7,

        /// <summary><c>Shift+Y</c>: symmetry back one step.</summary>
        SymmetryPrevious = 1L << 8,

        /// <summary><c>U</c>: mirror the ghost.</summary>
        Mirror = 1L << 9,

        /// <summary><c>C</c>: toggle the radial angle snap.</summary>
        AngleSnap = 1L << 10,

        /// <summary><c>Esc</c>: layered cancel — ghost, then selection, then the menu.</summary>
        Cancel = 1L << 11,

        /// <summary><c>Ctrl+D</c>: duplicate the selected sub-assembly onto the cursor.</summary>
        Duplicate = 1L << 12,

        /// <summary><c>Del</c>: delete the selected sub-assembly and its symmetry siblings.</summary>
        Delete = 1L << 13,

        /// <summary><c>Ctrl+Z</c>.</summary>
        Undo = 1L << 14,

        /// <summary><c>Ctrl+Shift+Z</c> or <c>Ctrl+Y</c>.</summary>
        Redo = 1L << 15,

        /// <summary><c>F</c>: frame the selection.</summary>
        FrameSelection = 1L << 16,

        /// <summary><c>Home</c>: frame the vehicle.</summary>
        FrameAll = 1L << 17,

        /// <summary><c>Backspace</c>: reset the camera.</summary>
        CameraReset = 1L << 18,

        /// <summary><c>Ctrl+Enter</c>: launch.</summary>
        Launch = 1L << 19,

        /// <summary><c>F2</c>: hide the UI.</summary>
        HideUi = 1L << 20,

        /// <summary><c>F3</c>: centres overlay (CoM, CoT, CoP).</summary>
        OverlayCentres = 1L << 21,

        /// <summary><c>F4</c>: loads overlay.</summary>
        OverlayLoads = 1L << 22,

        /// <summary><c>F6</c>: nodes overlay.</summary>
        OverlayNodes = 1L << 23,

        /// <summary><c>F7</c>: symmetry overlay.</summary>
        OverlaySymmetry = 1L << 24,

        /// <summary><c>Ctrl+N</c>.</summary>
        NewCraft = 1L << 25,

        /// <summary><c>Ctrl+O</c>.</summary>
        OpenCraft = 1L << 26,

        /// <summary><c>Ctrl+S</c>.</summary>
        SaveCraft = 1L << 27,

        /// <summary><c>Ctrl+Shift+S</c>.</summary>
        SaveCraftAs = 1L << 28,

        /// <summary><c>Ctrl+F</c>: catalogue search.</summary>
        Search = 1L << 29,
    }
}

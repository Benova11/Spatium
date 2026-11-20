using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The pointer- and key-level moves behind <see cref="IAssemblyCommands"/>, for the hall's input presenter only: follow the
    /// pointer, lift by dragging, commit with the modifiers held, turn by an angle, delete by scope.
    /// </summary>
    public interface IAssemblyPointerControl : IAssemblyCommands, IAssemblyInteraction
    {
        /// <summary>True while what is held drops on the left button's release (it was lifted by a drag).</summary>
        bool CommitsOnRelease { get; }

        /// <summary>The pointer moved to <paramref name="screenPosition"/>: the ghost follows it and snaps.</summary>
        void PointAt(Vector2 screenPosition);

        /// <summary>A left-drag started on a placed part: it is lifted, and drops on release.</summary>
        void DragLift(int instanceId);

        /// <summary>Commits what is held with these modifiers (<c>Shift</c> keeps the ghost, <c>Alt</c> one engine position only).</summary>
        void Commit(AssemblyModifiers modifiers);

        /// <summary>
        /// The modifiers held this frame (read every frame while holding): the snapped ghost's placement preview is the one a
        /// click with them would commit (<c>Alt</c> narrows an engine ring to one position), so preview and commit always match.
        /// </summary>
        void HoldModifiers(AssemblyModifiers modifiers);

        /// <summary>Turns the ghost (or rolls the selected part) by <paramref name="degrees"/>.</summary>
        void RotateBy(GhostAxis axis, float degrees);
    }
}

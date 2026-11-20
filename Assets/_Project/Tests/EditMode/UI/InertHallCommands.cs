using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Services.Input;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>The hall's commands with nothing held or selected: the craft file session only cancels and deselects.</summary>
    public sealed class InertHallCommands : IAssemblyCommands
    {
        public void BeginPlace(string partId) { }
        public void LiftPart(int instanceId) { }
        public void SnapHeldTo(int parentInstanceId, string parentNodeId) { }
        public void PlaceHeld() { }
        public void PlaceHeld(AssemblyModifiers modifiers) { }
        public void CancelHeld() { }
        public void Select(int instanceId) { }
        public void DeleteSelected() { }
        public void DeleteSelected(EditScope scope) { }
        public void DuplicateSelected() { }
        public void Undo() { }
        public void Redo() { }
        public void SymmetryNext() { }
        public void SymmetryPrevious() { }
        public void Rotate(GhostAxis axis, int steps) { }
        public void ResetRotation() { }
        public void ToggleAngleSnap() { }
        public void ToggleNodesOverlay() { }
    }
}

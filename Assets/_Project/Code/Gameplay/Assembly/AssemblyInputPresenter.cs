using Spatium.Core.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall's pointer and keys (UX §5) turned into placement moves: hover picking (only when the pointer moves), click to
    /// select, left-drag to lift a sub-assembly (dropped on release), click to place a held part (<c>Shift</c> keeps it),
    /// right-click / <c>Esc</c> to cancel (then deselect), and the edit keys. Camera input is the camera presenter's.
    /// </summary>
    public sealed class AssemblyInputPresenter : IFramePresenter
    {
        readonly IAssemblyInput _input;
        readonly IAssemblyCameraPose _camera;
        readonly IPartPicker _picker;
        readonly IAssemblySelectionControl _selection;
        readonly IAssemblyPointerControl _control;
        readonly AssemblyInteractionSettings _settings;

        Vector2 _lastPointer;
        bool _pointerKnown, _pressing;
        int _pressedOn = -1;
        Vector2 _pressedAt;

        public AssemblyInputPresenter(IAssemblyInput input, IAssemblyCameraPose camera, IPartPicker picker, IAssemblySelectionControl selection,
            IAssemblyPointerControl control, AssemblyInteractionSettings settings)
        {
            _input = input;
            _camera = camera;
            _picker = picker;
            _selection = selection;
            _control = control;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            AssemblyInputFrame frame = _input.Read();
            HandleKeys(frame);
            HandlePointer(frame.Pointer, frame.Modifiers);
        }

        void HandleKeys(AssemblyInputFrame frame)
        {
            bool alt = (frame.Modifiers & AssemblyModifiers.Alt) != 0;
            float step = (frame.Modifiers & AssemblyModifiers.Fine) != 0 ? _settings.FineRotationStepDegrees : _settings.RotationStepDegrees;
            if (frame.WasPressed(AssemblyAction.Cancel))
            {
                if (_control.IsHolding)
                {
                    _control.CancelHeld();
                }
                else
                {
                    _control.Select(-1);
                }
            }

            if (frame.WasPressed(AssemblyAction.Delete)) _control.DeleteSelected(alt ? EditScope.ThisPart : EditScope.SymmetrySet);
            if (frame.WasPressed(AssemblyAction.Duplicate)) _control.DuplicateSelected();
            if (frame.WasPressed(AssemblyAction.Undo)) _control.Undo();
            if (frame.WasPressed(AssemblyAction.Redo)) _control.Redo();
            if (frame.WasPressed(AssemblyAction.SymmetryNext)) _control.SymmetryNext();
            if (frame.WasPressed(AssemblyAction.SymmetryPrevious)) _control.SymmetryPrevious();
            if (frame.WasPressed(AssemblyAction.AngleSnap)) _control.ToggleAngleSnap();
            if (frame.WasPressed(AssemblyAction.OverlayNodes)) _control.ToggleNodesOverlay();
            if (frame.WasPressed(AssemblyAction.ResetRotation)) _control.ResetRotation();
            if (frame.WasPressed(AssemblyAction.PitchDown)) _control.RotateBy(GhostAxis.Pitch, -step);
            if (frame.WasPressed(AssemblyAction.PitchUp)) _control.RotateBy(GhostAxis.Pitch, step);
            if (frame.WasPressed(AssemblyAction.YawLeft)) _control.RotateBy(GhostAxis.Yaw, -step);
            if (frame.WasPressed(AssemblyAction.YawRight)) _control.RotateBy(GhostAxis.Yaw, step);
            if (frame.WasPressed(AssemblyAction.RollLeft)) _control.RotateBy(GhostAxis.Roll, -step);
            if (frame.WasPressed(AssemblyAction.RollRight)) _control.RotateBy(GhostAxis.Roll, step);
        }

        void HandlePointer(AssemblyPointerFrame pointer, AssemblyModifiers modifiers)
        {
            bool moved = !_pointerKnown || pointer.Position != _lastPointer;
            _lastPointer = pointer.Position;
            _pointerKnown = true;

            if (_control.IsHolding)
            {
                if (moved)
                {
                    _control.PointAt(pointer.Position);
                }

                if (pointer.SecondaryClicked)
                {
                    _control.CancelHeld();
                }
                else if (_control.CommitsOnRelease ? pointer.PrimaryReleased : pointer.PrimaryPressed)
                {
                    _control.Commit(modifiers);
                }

                _pressing = false;
                return;
            }

            if (moved)
            {
                _control.PointAt(pointer.Position);
                _selection.SetHovered(_picker.TryPick(_camera.PointerRay(pointer.Position), out int hovered) ? hovered : -1);
            }

            if (pointer.PrimaryPressed)
            {
                _pressing = true;
                _pressedOn = _selection.Hovered;
                _pressedAt = pointer.Position;
            }

            if (_pressing && pointer.PrimaryHeld && _pressedOn >= 0 && (pointer.Position - _pressedAt).magnitude > _settings.DragThresholdPixels)
            {
                // A left-drag lifts the part with everything on its far side from the root; it drops on release.
                _pressing = false;
                _control.DragLift(_pressedOn);
            }
            else if (_pressing && pointer.PrimaryReleased)
            {
                _pressing = false;
                _control.Select(_pressedOn);
            }
        }
    }
}

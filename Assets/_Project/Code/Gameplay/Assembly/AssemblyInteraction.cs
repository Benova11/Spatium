using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall's placement substrate (UX §4): holds a catalogue part or a lifted sub-assembly as a ghost, snaps it to the
    /// nearest compatible free node (<see cref="INodeTargets"/>), shows Core's placement preview, and commits through
    /// <c>IVehicleDesignEditor</c> — attach (an engine on a mount fills its ring), loose on the floor, the first part as the
    /// root, detach. Also select, delete, duplicate, undo/redo, rotation, symmetry. The pointer and keys reach it through
    /// <see cref="AssemblyInputPresenter"/>; the UI and scripted runs through <see cref="IAssemblyCommands"/>. Per frame it
    /// only refreshes node fits when needed and moves the ghost, without allocating.
    /// </summary>
    public sealed class AssemblyInteraction : IFramePresenter, IAssemblyPointerControl
    {
        static readonly int[] SymmetrySteps = { 1, 2, 3, 4, 6, 8 };

        readonly IAssemblyCameraPose _camera;
        readonly IDesignLayout _layout;
        readonly IAssemblyModel _model;
        readonly IAssemblySelectionControl _selection;
        readonly INodeTargets _targets;
        readonly AssemblyInteractionSettings _settings;

        readonly List<HeldPart> _held = new List<HeldPart>();
        string _heldPartId;
        int _heldInstance = -1;
        int _symmetryIndex;
        int _rollSteps;
        AssemblyModifiers _modifiers;
        Quaternion _freeRotation = Quaternion.identity;
        Vector3 _snapPosition;
        Quaternion _snapRotation = Quaternion.identity;
        Vector2 _pointer;
        bool _pointed;
        int _pendingLift = -1;

        public AssemblyInteraction(IAssemblyCameraPose camera, IDesignLayout layout, IAssemblyModel model, IAssemblySelectionControl selection,
            INodeTargets targets, AssemblyInteractionSettings settings)
        {
            _camera = camera;
            _layout = layout;
            _model = model;
            _selection = selection;
            _targets = targets;
            _settings = settings;
        }

        public bool IsHolding => _heldPartId != null;
        public string HeldPartId => _heldPartId;
        public int HeldInstanceId => _heldInstance;
        public IReadOnlyList<HeldPart> HeldParts => _held;
        public Vector3 GhostPosition { get; private set; }
        public Quaternion GhostRotation { get; private set; } = Quaternion.identity;
        public bool IsSnapped { get; private set; }
        public int TargetNode { get; private set; } = -1;
        public AttachCheck TargetCheck { get; private set; }
        public bool HasPreview { get; private set; }
        public PlacementPreview Preview { get; private set; }
        public int Symmetry => SymmetrySteps[_symmetryIndex];
        public bool AngleSnap { get; private set; } = true;
        public bool NodesOverlay { get; private set; }
        public IReadOnlyList<NodeCandidate> Nodes => _targets.Nodes;
        public EditResult LastEdit { get; private set; }
        public int Revision { get; private set; }
        public bool CommitsOnRelease { get; private set; }

        public void Present(float frameSeconds)
        {
            DropStaleSelection();
            if (_pendingLift >= 0 && _layout.Design.Contains(_pendingLift))
            {
                int lift = _pendingLift;
                _pendingLift = -1;
                Lift(lift, false);
            }

            RefreshTargets();
            if (IsHolding)
            {
                UpdateGhostPose();
            }
        }

        // ------------------------------------------------------------------ commands

        public void BeginPlace(string partId)
        {
            EndHold();
            _held.Add(new HeldPart(partId, -1, Vector3.zero, Quaternion.identity));
            _heldPartId = partId;
            _heldInstance = -1;
            _freeRotation = Quaternion.identity;
            StartHold(false);
        }

        public void LiftPart(int instanceId) => Lift(instanceId, false);

        public void DragLift(int instanceId) => Lift(instanceId, true);

        public void SnapHeldTo(int parentInstanceId, string parentNodeId)
        {
            RefreshTargets();
            int index = _targets.IndexOf(parentInstanceId, parentNodeId);
            if (index < 0 || !IsHolding)
            {
                return;
            }

            // Scripted: the ghost stays at the node until the pointer moves.
            _pointed = false;
            bool fits = _targets.Nodes[index].IsCompatible;
            SetTarget(fits ? index : -1, fits ? -1 : index);
            UpdateGhostPose();
        }

        public void PointAt(Vector2 screenPosition)
        {
            _pointer = screenPosition;
            _pointed = true;
            if (IsHolding)
            {
                SnapChoice choice = _targets.Choose(screenPosition);
                SetTarget(choice.Snapped, choice.Incompatible);
            }
        }

        public void HoldModifiers(AssemblyModifiers modifiers)
        {
            bool narrowed = (modifiers & AssemblyModifiers.Alt) != (_modifiers & AssemblyModifiers.Alt);
            _modifiers = modifiers;
            if (narrowed && IsSnapped && _heldInstance < 0)
            {
                // The placement the click would commit changed (one engine position or the whole ring): preview it again.
                PlaceSnappedGhost();
                Revision++;
            }
        }

        public void PlaceHeld() => Commit(AssemblyModifiers.None);

        public void PlaceHeld(AssemblyModifiers modifiers) => Commit(modifiers);

        public void CancelHeld() => EndHold();

        public void Select(int instanceId)
        {
            _selection.SetSelected(instanceId >= 0 && _model.Editor.Design.Contains(instanceId) ? instanceId : -1);
            Revision++;
        }

        public void DeleteSelected() => DeleteSelected(EditScope.SymmetrySet);

        public void DeleteSelected(EditScope scope)
        {
            int selected = _selection.Selected;
            if (selected < 0 || IsHolding)
            {
                return;
            }

            if (Record(_model.Editor.DeleteSubAssembly(selected, scope)).IsApplied)
            {
                _selection.SetSelected(-1);
            }
        }

        public void DuplicateSelected()
        {
            int selected = _selection.Selected;
            if (selected < 0)
            {
                return;
            }

            EditResult result = Record(_model.Editor.Duplicate(selected));
            if (result.IsApplied && result.AffectedInstanceIds.Count > 0)
            {
                // The copy is lifted onto the cursor once the layout has placed it on the floor (next frame).
                _pendingLift = result.AffectedInstanceIds[0];
            }
        }

        public void Undo()
        {
            EndHold();
            Record(_model.Undo.Undo());
        }

        public void Redo()
        {
            EndHold();
            Record(_model.Undo.Redo());
        }

        public void SymmetryNext() => SetSymmetry(System.Math.Min(_symmetryIndex + 1, SymmetrySteps.Length - 1));

        public void SymmetryPrevious() => SetSymmetry(System.Math.Max(_symmetryIndex - 1, 0));

        public void Rotate(GhostAxis axis, int steps) => RotateBy(axis, steps * _settings.RotationStepDegrees);

        public void RotateBy(GhostAxis axis, float degrees)
        {
            if (!IsHolding)
            {
                int selected = _selection.Selected;
                if (axis == GhostAxis.Roll && selected >= 0)
                {
                    Record(_model.Editor.Rotate(selected, RollSteps(degrees), EditScope.SymmetrySet));
                }

                return;
            }

            if (axis == GhostAxis.Roll)
            {
                _rollSteps += RollSteps(degrees);
            }

            Vector3 local = axis == GhostAxis.Pitch ? Vector3.right : axis == GhostAxis.Yaw ? Vector3.forward : Vector3.up;
            _freeRotation *= Quaternion.AngleAxis(degrees, local);
            Replace();
        }

        public void ResetRotation()
        {
            if (!IsHolding)
            {
                return;
            }

            _rollSteps = 0;
            _freeRotation = Quaternion.identity;
            Replace();
        }

        public void ToggleAngleSnap()
        {
            AngleSnap = !AngleSnap;
            Revision++;
        }

        public void ToggleNodesOverlay()
        {
            NodesOverlay = !NodesOverlay;
            Revision++;
        }

        public void Commit(AssemblyModifiers modifiers)
        {
            if (!IsHolding)
            {
                return;
            }

            _modifiers = modifiers;
            VehicleDesign design = _model.Editor.Design;
            IVehicleDesignEditor editor = _model.Editor;
            if (_heldInstance < 0 || IsSnapped)
            {
                string partId = _heldPartId;
                bool isNew = _heldInstance < 0;
                // One placement value, the one the ghost previewed: part, ring of engines or sub-assembly, rolled as shown.
                EditResult result = Record(editor.Place(HeldPlacement(design, modifiers)));
                // Shift+click keeps the ghost for another copy (UX §4.1 step 5).
                if (isNew && (modifiers & AssemblyModifiers.Shift) != 0 && result.IsApplied)
                {
                    BeginPlace(partId);
                    return;
                }
            }
            else if (design.IsConnected(_heldInstance) && _heldInstance != design.RootInstanceId)
            {
                Record(editor.Detach(_heldInstance, EditScope.ThisPart));
            }

            EndHold();
        }

        /// <summary>
        /// What the click would commit with <paramref name="modifiers"/> held: a catalogue part is the root of an empty hall,
        /// loose when not snapped, else attached at the node (an engine on an engine node fills its ring unless <c>Alt</c>); a
        /// snapped lifted sub-assembly re-attaches. Every attachment carries the ghost's symmetry and roll.
        /// </summary>
        DesignPlacement HeldPlacement(VehicleDesign design, AssemblyModifiers modifiers)
        {
            if (_heldInstance < 0 && design.RootInstanceId < 0)
            {
                return DesignPlacement.Root(_heldPartId);
            }

            if (!IsSnapped)
            {
                return DesignPlacement.Loose(_heldPartId);
            }

            NodeCandidate node = _targets.Nodes[TargetNode];
            if (_heldInstance >= 0)
            {
                return DesignPlacement.SubAssembly(_heldInstance, node.OwnNodeId, Target(node), Symmetry, _rollSteps);
            }

            return node.Node.Kind == NodeKind.Engine && (modifiers & AssemblyModifiers.Alt) == 0
                ? DesignPlacement.EngineCluster(_heldPartId, Target(node), _rollSteps)
                : DesignPlacement.Part(_heldPartId, node.OwnNodeId, Target(node), Symmetry, _rollSteps);
        }

        // ------------------------------------------------------------------ holding

        void Lift(int instanceId, bool commitOnRelease)
        {
            VehicleDesign design = _layout.Design;
            if (!design.TryGetPart(instanceId, out DesignPart top) || !_layout.TryGetPartPose(instanceId, out Vector3 topPosition, out Quaternion topRotation))
            {
                return;
            }

            EndHold();
            Quaternion inverse = Quaternion.Inverse(topRotation);
            IReadOnlyList<int> subAssembly = design.SubAssembly(instanceId);
            for (int i = 0; i < subAssembly.Count; i++)
            {
                if (design.TryGetPart(subAssembly[i], out DesignPart part) && _layout.TryGetPartPose(subAssembly[i], out Vector3 position, out Quaternion rotation))
                {
                    _held.Add(new HeldPart(part.PartId, part.InstanceId, inverse * (position - topPosition), inverse * rotation));
                }
            }

            _heldPartId = top.PartId;
            _heldInstance = instanceId;
            _freeRotation = topRotation;
            GhostPosition = topPosition;
            GhostRotation = topRotation;
            _selection.SetLifted(instanceId);
            StartHold(commitOnRelease);
        }

        void StartHold(bool commitOnRelease)
        {
            CommitsOnRelease = commitOnRelease;
            _rollSteps = 0;
            ClearTarget();
            RefreshTargets();
            if (_pointed)
            {
                PointAt(_pointer);
            }

            Revision++;
        }

        void EndHold()
        {
            if (!IsHolding)
            {
                return;
            }

            _held.Clear();
            _heldPartId = null;
            _heldInstance = -1;
            CommitsOnRelease = false;
            _selection.SetLifted(-1);
            ClearTarget();
            RefreshTargets();
            Revision++;
        }

        void RefreshTargets()
        {
            if (_targets.Refresh(_heldPartId, _heldInstance))
            {
                // The node list changed under the target index: find it again where the pointer is.
                ClearTarget();
                if (IsHolding && _pointed)
                {
                    SnapChoice choice = _targets.Choose(_pointer);
                    SetTarget(choice.Snapped, choice.Incompatible);
                }

                Revision++;
            }
        }

        void ClearTarget()
        {
            TargetNode = -1;
            IsSnapped = false;
            HasPreview = false;
            TargetCheck = default;
        }

        void SetTarget(int snapped, int incompatible)
        {
            int target = snapped >= 0 ? snapped : incompatible;
            bool isSnapped = snapped >= 0;
            if (target == TargetNode && isSnapped == IsSnapped)
            {
                return;
            }

            TargetNode = target;
            IsSnapped = isSnapped;
            TargetCheck = target >= 0 ? _targets.Nodes[target].Check : default;
            HasPreview = false;
            if (isSnapped)
            {
                PlaceSnappedGhost();
            }

            Revision++;
        }

        /// <summary>The ghost's pose at the snapped node from Core, and — for a catalogue part — Core's placement preview.</summary>
        void PlaceSnappedGhost()
        {
            _targets.PlaceGhost(TargetNode, _heldPartId, _rollSteps, out _snapPosition, out _snapRotation);
            if (_heldInstance < 0)
            {
                // The placement a click with the modifiers held now would commit: the same value Commit hands the editor.
                Preview = _model.Preview.Preview(_layout.Design, HeldPlacement(_layout.Design, _modifiers));
                HasPreview = true;
            }
        }

        /// <summary>Re-poses a snapped ghost after a rotation or symmetry change.</summary>
        void Replace()
        {
            if (IsSnapped)
            {
                PlaceSnappedGhost();
            }

            Revision++;
        }

        void UpdateGhostPose()
        {
            if (IsSnapped)
            {
                GhostPosition = _snapPosition;
                GhostRotation = _snapRotation;
                return;
            }

            GhostRotation = _freeRotation;
            if (!_pointed)
            {
                return;
            }

            // Unsnapped, the ghost floats on the vertical plane through the stack axis that faces the camera.
            Ray ray = _camera.PointerRay(_pointer);
            Vector3 forward = _camera.Rotation * Vector3.forward;
            var normal = new Vector3(forward.x, 0f, forward.z);
            float denominator = Vector3.Dot(normal, ray.direction);
            float distance = normal.sqrMagnitude > 1e-6f && Mathf.Abs(denominator) > 1e-4f ? -Vector3.Dot(normal, ray.origin) / denominator : -1f;
            GhostPosition = ray.GetPoint(distance > 0f ? distance : _camera.Distance * _settings.FreeGhostDepth);
        }

        void SetSymmetry(int index)
        {
            if (index != _symmetryIndex)
            {
                _symmetryIndex = index;
                Replace();
            }
        }

        int RollSteps(float degrees) => Mathf.RoundToInt(degrees * Mathf.Deg2Rad / (float)_model.Settings.RollStep);

        EditResult Record(EditResult result)
        {
            LastEdit = result;
            Revision++;
            return result;
        }

        void DropStaleSelection()
        {
            VehicleDesign design = _model.Editor.Design;
            if (_selection.Selected >= 0 && !design.Contains(_selection.Selected))
            {
                _selection.SetSelected(-1);
            }

            if (_selection.Hovered >= 0 && !design.Contains(_selection.Hovered))
            {
                _selection.SetHovered(-1);
            }
        }

        static AttachTarget Target(NodeCandidate node) => new AttachTarget(node.Node.InstanceId, node.Node.NodeId);
    }
}

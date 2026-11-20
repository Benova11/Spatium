using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall's 3D interaction (UX §4, §5) — pointer and keys, and the same moves as <see cref="IAssemblyCommands"/>: hover
    /// and pick parts (bounding-cylinder colliders), hold a catalogue part or a lifted sub-assembly as a ghost, snap it to the
    /// nearest compatible free node within the screen radius (<see cref="NodeSnapper"/> over Core's attachment rules), show
    /// Core's placement preview, commit through <c>IVehicleDesignEditor</c>, cancel, rotate, symmetry, delete, duplicate,
    /// undo/redo. Node fits are recomputed only when the layout or the held content changes; per frame it projects the
    /// candidates and moves the ghost without allocating.
    /// </summary>
    public sealed class AssemblyInteraction : IFramePresenter, IAssemblyInteraction, IAssemblyCommands
    {
        static readonly int[] SymmetrySteps = { 1, 2, 3, 4, 6, 8 };

        readonly IAssemblyInput _input;
        readonly IAssemblyCameraPose _camera;
        readonly IPartPicker _picker;
        readonly IDesignLayout _layout;
        readonly IAssemblyModel _model;
        readonly IAssemblySelectionControl _selection;
        readonly AssemblyInteractionSettings _settings;

        readonly List<HeldPart> _held = new List<HeldPart>();
        readonly List<NodeCandidate> _nodes = new List<NodeCandidate>();
        readonly List<SnapCandidate> _snap = new List<SnapCandidate>();
        readonly Dictionary<int, int> _treeOf = new Dictionary<int, int>();
        readonly HashSet<int> _lifted = new HashSet<int>();

        string _heldPartId;
        int _heldInstance = -1;
        bool _commitOnRelease;
        int _heldVersion, _nodesHeldVersion = -1, _nodesLayoutRevision = -1;
        int _symmetryIndex;
        int _rollSteps;
        Quaternion _freeRotation = Quaternion.identity;
        Vector3 _snapPosition;
        Quaternion _snapRotation = Quaternion.identity;
        bool _scriptedSnap;
        int _pendingLift = -1;

        Vector2 _lastPointer;
        bool _pointerKnown, _pressing;
        int _pressedOn = -1;
        Vector2 _pressedAt;

        public AssemblyInteraction(IAssemblyInput input, IAssemblyCameraPose camera, IPartPicker picker, IDesignLayout layout,
            IAssemblyModel model, IAssemblySelectionControl selection, AssemblyInteractionSettings settings)
        {
            _input = input;
            _camera = camera;
            _picker = picker;
            _layout = layout;
            _model = model;
            _selection = selection;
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
        public IReadOnlyList<NodeCandidate> Nodes => _nodes;
        public EditResult LastEdit { get; private set; }
        public int Revision { get; private set; }

        public void Present(float frameSeconds)
        {
            AssemblyInputFrame frame = _input.Read();
            DropStaleSelection();
            if (_pendingLift >= 0 && _layout.Design.Contains(_pendingLift))
            {
                int lift = _pendingLift;
                _pendingLift = -1;
                Lift(lift, false);
            }

            RefreshNodes();
            HandleKeys(frame);
            HandlePointer(frame.Pointer, frame.Modifiers);
            if (IsHolding)
            {
                UpdateGhostPose(frame.Pointer.Position);
            }
        }

        // ------------------------------------------------------------------ commands

        public void BeginPlace(string partId)
        {
            EndHold();
            _held.Add(new HeldPart(partId, -1, Vector3.zero, Quaternion.identity));
            _heldPartId = partId;
            _heldInstance = -1;
            _commitOnRelease = false;
            _freeRotation = Quaternion.identity;
            StartHold();
        }

        public void LiftPart(int instanceId) => Lift(instanceId, false);

        public void SnapHeldTo(int parentInstanceId, string parentNodeId)
        {
            RefreshNodes();
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].Node.InstanceId == parentInstanceId && _nodes[i].Node.NodeId == parentNodeId)
                {
                    _scriptedSnap = true;
                    SetTarget(_nodes[i].IsCompatible ? i : -1, _nodes[i].IsCompatible ? -1 : i);
                    UpdateGhostPose(_lastPointer);
                    return;
                }
            }
        }

        public void PlaceHeld() => Commit(AssemblyModifiers.None);

        public void CancelHeld() => EndHold();

        public void Select(int instanceId)
        {
            _selection.SetSelected(instanceId >= 0 && _model.Editor.Design.Contains(instanceId) ? instanceId : -1);
            Revision++;
        }

        public void DeleteSelected() => Delete(EditScope.SymmetrySet);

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
                // The copy is lifted onto the cursor once the layout has placed it (next frame).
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

        // ------------------------------------------------------------------ input

        void HandleKeys(AssemblyInputFrame frame)
        {
            bool alt = (frame.Modifiers & AssemblyModifiers.Alt) != 0;
            float step = (frame.Modifiers & AssemblyModifiers.Fine) != 0 ? _settings.FineRotationStepDegrees : _settings.RotationStepDegrees;
            if (frame.WasPressed(AssemblyAction.Cancel))
            {
                if (IsHolding)
                {
                    EndHold();
                }
                else
                {
                    Select(-1);
                }
            }

            if (frame.WasPressed(AssemblyAction.Delete)) Delete(alt ? EditScope.ThisPart : EditScope.SymmetrySet);
            if (frame.WasPressed(AssemblyAction.Duplicate)) DuplicateSelected();
            if (frame.WasPressed(AssemblyAction.Undo)) Undo();
            if (frame.WasPressed(AssemblyAction.Redo)) Redo();
            if (frame.WasPressed(AssemblyAction.SymmetryNext)) SymmetryNext();
            if (frame.WasPressed(AssemblyAction.SymmetryPrevious)) SymmetryPrevious();
            if (frame.WasPressed(AssemblyAction.AngleSnap)) ToggleAngleSnap();
            if (frame.WasPressed(AssemblyAction.OverlayNodes)) ToggleNodesOverlay();
            if (frame.WasPressed(AssemblyAction.ResetRotation)) ResetRotation();
            if (frame.WasPressed(AssemblyAction.PitchDown)) RotateBy(GhostAxis.Pitch, -step);
            if (frame.WasPressed(AssemblyAction.PitchUp)) RotateBy(GhostAxis.Pitch, step);
            if (frame.WasPressed(AssemblyAction.YawLeft)) RotateBy(GhostAxis.Yaw, -step);
            if (frame.WasPressed(AssemblyAction.YawRight)) RotateBy(GhostAxis.Yaw, step);
            if (frame.WasPressed(AssemblyAction.RollLeft)) RotateBy(GhostAxis.Roll, -step);
            if (frame.WasPressed(AssemblyAction.RollRight)) RotateBy(GhostAxis.Roll, step);
        }

        void HandlePointer(AssemblyPointerFrame pointer, AssemblyModifiers modifiers)
        {
            bool moved = !_pointerKnown || pointer.Position != _lastPointer;
            _lastPointer = pointer.Position;
            _pointerKnown = true;

            if (IsHolding)
            {
                if (moved)
                {
                    _scriptedSnap = false;
                    Track(pointer.Position);
                }

                if (pointer.SecondaryClicked)
                {
                    EndHold();
                }
                else if (_commitOnRelease ? pointer.PrimaryReleased : pointer.PrimaryPressed)
                {
                    Commit(modifiers);
                }

                return;
            }

            if (moved)
            {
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
                Lift(_pressedOn, true);
                Track(pointer.Position);
            }
            else if (_pressing && pointer.PrimaryReleased)
            {
                _pressing = false;
                Select(_pressedOn);
            }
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
            _commitOnRelease = commitOnRelease;
            _freeRotation = topRotation;
            GhostPosition = topPosition;
            _selection.SetLifted(instanceId);
            StartHold();
        }

        void StartHold()
        {
            _rollSteps = 0;
            _scriptedSnap = false;
            _heldVersion++;
            TargetNode = -1;
            IsSnapped = false;
            HasPreview = false;
            Revision++;
        }

        void EndHold()
        {
            bool wasHolding = IsHolding;
            _held.Clear();
            _heldPartId = null;
            _heldInstance = -1;
            _commitOnRelease = false;
            _scriptedSnap = false;
            _selection.SetLifted(-1);
            if (wasHolding)
            {
                _heldVersion++;
                TargetNode = -1;
                IsSnapped = false;
                HasPreview = false;
                Revision++;
            }
        }

        void Commit(AssemblyModifiers modifiers)
        {
            if (!IsHolding)
            {
                return;
            }

            VehicleDesign design = _model.Editor.Design;
            IVehicleDesignEditor editor = _model.Editor;
            bool alt = (modifiers & AssemblyModifiers.Alt) != 0;
            EditResult result;
            if (_heldInstance < 0)
            {
                string partId = _heldPartId;
                if (design.RootInstanceId < 0)
                {
                    result = editor.AddRoot(partId);
                }
                else if (IsSnapped)
                {
                    NodeCandidate node = _nodes[TargetNode];
                    result = node.Node.Kind == NodeKind.Engine && !alt
                        ? editor.FillEngineCluster(partId, node.Node.InstanceId, node.Node.NodeId)
                        : editor.AddPart(partId, node.OwnNodeId, Target(node), Symmetry);
                    if (result.IsApplied && _rollSteps != 0 && result.AffectedInstanceIds.Count > 0)
                    {
                        result = editor.Rotate(result.AffectedInstanceIds[0], _rollSteps, EditScope.SymmetrySet);
                    }
                }
                else
                {
                    result = editor.AddLoose(partId);
                }

                Record(result);
                // Shift+click keeps the ghost for another copy (UX §4.1 step 5).
                if ((modifiers & AssemblyModifiers.Shift) != 0 && result.IsApplied)
                {
                    BeginPlace(partId);
                    return;
                }
            }
            else if (IsSnapped)
            {
                NodeCandidate node = _nodes[TargetNode];
                Record(editor.Attach(_heldInstance, node.OwnNodeId, Target(node), Symmetry));
            }
            else if (design.IsConnected(_heldInstance) && _heldInstance != design.RootInstanceId)
            {
                Record(editor.Detach(_heldInstance, EditScope.ThisPart));
            }

            EndHold();
        }

        void Delete(EditScope scope)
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

        void RotateBy(GhostAxis axis, float degrees)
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
            if (IsSnapped)
            {
                PlaceSnappedGhost();
            }

            Revision++;
        }

        void ResetRotation()
        {
            if (!IsHolding)
            {
                return;
            }

            _rollSteps = 0;
            _freeRotation = Quaternion.identity;
            if (IsSnapped)
            {
                PlaceSnappedGhost();
            }

            Revision++;
        }

        int RollSteps(float degrees) => Mathf.RoundToInt(degrees * Mathf.Deg2Rad / (float)_model.Settings.RollStep);

        void SetSymmetry(int index)
        {
            if (index == _symmetryIndex)
            {
                return;
            }

            _symmetryIndex = index;
            if (IsSnapped)
            {
                PlaceSnappedGhost();
            }

            Revision++;
        }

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

        // ------------------------------------------------------------------ nodes and the snap

        /// <summary>Every free node with its fit for what is held; recomputed only when the layout or the held content changed.</summary>
        void RefreshNodes()
        {
            DesignGeometry geometry = _layout.Geometry;
            if (geometry == null || (_layout.Revision == _nodesLayoutRevision && _heldVersion == _nodesHeldVersion))
            {
                return;
            }

            _nodesLayoutRevision = _layout.Revision;
            _nodesHeldVersion = _heldVersion;
            VehicleDesign design = _layout.Design;
            _nodes.Clear();
            _treeOf.Clear();
            _lifted.Clear();
            for (int i = 0; i < geometry.Placements.Count; i++)
            {
                _treeOf[geometry.Placements[i].InstanceId] = geometry.Placements[i].TreeRoot;
            }

            if (_heldInstance >= 0)
            {
                IReadOnlyList<int> lifted = design.SubAssembly(_heldInstance);
                for (int i = 0; i < lifted.Count; i++)
                {
                    _lifted.Add(lifted[i]);
                }
            }

            for (int i = 0; i < geometry.Nodes.Count; i++)
            {
                DesignNode node = geometry.Nodes[i];
                if (!node.IsFree || _lifted.Contains(node.InstanceId) || !_treeOf.TryGetValue(node.InstanceId, out int tree))
                {
                    continue;
                }

                AttachCheck check = default;
                string own = null;
                if (IsHolding)
                {
                    var target = new AttachTarget(node.InstanceId, node.NodeId);
                    if (_heldInstance < 0)
                    {
                        own = _model.Rules.TryFindOwnNode(design, _heldPartId, target, out string found, out check) ? found : null;
                    }
                    else
                    {
                        own = OwnNodeOfLifted(design, geometry, target, out check);
                    }
                }

                _nodes.Add(new NodeCandidate(node, _layout.ToScene(tree, node.Position), _layout.DirectionToScene(node.Direction), check, own));
            }

            TargetNode = -1;
            IsSnapped = false;
            HasPreview = false;
            Revision++;
        }

        /// <summary>The lifted top part's first node (its parent link or a free one) that can carry the sub-assembly at <paramref name="target"/>.</summary>
        string OwnNodeOfLifted(VehicleDesign design, DesignGeometry geometry, AttachTarget target, out AttachCheck check)
        {
            check = default;
            bool first = true;
            for (int i = 0; i < geometry.Nodes.Count; i++)
            {
                DesignNode own = geometry.Nodes[i];
                if (own.InstanceId != _heldInstance || !(own.IsFree || own.OwnAttachmentOf >= 0))
                {
                    continue;
                }

                AttachCheck candidate = _model.Rules.CheckSubAssembly(design, _heldInstance, own.NodeId, target);
                if (candidate.IsOk)
                {
                    check = candidate;
                    return own.NodeId;
                }

                if (first)
                {
                    check = candidate;
                    first = false;
                }
            }

            return null;
        }

        /// <summary>Projects the free nodes and lets <see cref="NodeSnapper"/> choose for the pointer.</summary>
        void Track(Vector2 pointer)
        {
            _snap.Clear();
            for (int i = 0; i < _nodes.Count; i++)
            {
                bool inFront = _camera.TryProjectToScreen(_nodes[i].ScenePosition, out Vector2 screen);
                _snap.Add(new SnapCandidate(screen, inFront, _nodes[i].IsCompatible));
            }

            SnapChoice choice = NodeSnapper.Choose(_snap, pointer, _settings.SnapRadiusPixels);
            SetTarget(choice.Snapped, choice.Incompatible);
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
            TargetCheck = target >= 0 ? _nodes[target].Check : default;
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
            NodeCandidate node = _nodes[TargetNode];
            VehicleDesign design = _layout.Design;
            AttachTarget target = Target(node);
            _model.Geometry.PlaceGhost(design, _heldPartId, node.OwnNodeId, target, _rollSteps, out Core.Math.Vector3d position, out Core.Math.QuaternionD rotation);
            int tree = _treeOf.TryGetValue(node.Node.InstanceId, out int root) ? root : design.RootInstanceId;
            _snapPosition = _layout.ToScene(tree, position);
            _snapRotation = _layout.ToScene(rotation);
            if (_heldInstance < 0)
            {
                Preview = _model.Preview.Preview(design, _heldPartId, node.OwnNodeId, target, Symmetry);
                HasPreview = true;
            }
        }

        void UpdateGhostPose(Vector2 pointer)
        {
            if (IsSnapped)
            {
                GhostPosition = _snapPosition;
                GhostRotation = _snapRotation;
                return;
            }

            GhostRotation = _freeRotation;
            if (_scriptedSnap)
            {
                return;
            }

            // Unsnapped, the ghost floats on the vertical plane through the stack axis facing the camera.
            Ray ray = _camera.PointerRay(pointer);
            Vector3 forward = _camera.Rotation * Vector3.forward;
            var normal = new Vector3(forward.x, 0f, forward.z);
            float denominator = Vector3.Dot(normal, ray.direction);
            float distance = normal.sqrMagnitude > 1e-6f && Mathf.Abs(denominator) > 1e-4f ? -Vector3.Dot(normal, ray.origin) / denominator : -1f;
            if (distance <= 0f)
            {
                distance = _camera.Distance * _settings.FreeGhostDepth;
            }

            GhostPosition = ray.GetPoint(distance);
        }

        static AttachTarget Target(NodeCandidate node) => new AttachTarget(node.Node.InstanceId, node.Node.NodeId);
    }
}

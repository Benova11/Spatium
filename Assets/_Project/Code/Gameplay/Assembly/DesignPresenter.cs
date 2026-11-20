using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Shows the current design in the hall with the flight prefabs: the vehicle standing on the integration stand with its
    /// lowest point (the datum) on the stand plane, each loose sub-assembly on the floor in a row beside it. Rebuilds only
    /// when the design's revision changes, and then incrementally — a part keeps its view while its instance and definition
    /// stay; views come from and go back to the factory's pools. Highlights (UX §4.3): hover, selection, symmetry siblings,
    /// loose parts in caution; the lifted sub-assembly is hidden while its ghost is on the cursor. Nothing allocates per frame.
    /// </summary>
    public sealed class DesignPresenter : IFramePresenter, IDesignLayout, IDesignBounds
    {
        readonly IAssemblyModel _model;
        readonly IAssemblyViewFactory _factory;
        readonly IAssemblySelection _selection;
        readonly AssemblyHallSettings _hall;
        readonly AssemblyPresentationSettings _look;
        readonly IPartCatalog _parts;

        readonly Dictionary<int, AssemblyPartView> _views = new Dictionary<int, AssemblyPartView>();
        readonly Dictionary<int, Bounds> _partBounds = new Dictionary<int, Bounds>();
        readonly Dictionary<int, Vector3> _treeOrigins = new Dictionary<int, Vector3>();
        readonly Dictionary<int, TreeExtent> _treeExtents = new Dictionary<int, TreeExtent>();
        readonly List<int> _stale = new List<int>();
        readonly HashSet<int> _siblings = new HashSet<int>();
        readonly HashSet<int> _hidden = new HashSet<int>();

        int _designRevision = -1;
        int _selectionRevision = -1;
        Bounds _vehicle;

        struct TreeExtent
        {
            public double Lowest;
            public double Radius;
        }

        public DesignPresenter(IAssemblyModel model, IAssemblyViewFactory factory, IAssemblySelection selection, AssemblyHallSettings hall,
            AssemblyPresentationSettings look, IPartCatalog parts)
        {
            _model = model;
            _factory = factory;
            _selection = selection;
            _hall = hall;
            _look = look;
            _parts = parts;
            _vehicle = StandBounds();
        }

        public VehicleDesign Design { get; private set; } = VehicleDesign.Empty(string.Empty);

        public DesignGeometry Geometry { get; private set; }

        public int Revision { get; private set; }

        public bool IsEmpty => Design.RootInstanceId < 0;

        public Bounds Vehicle => _vehicle;

        public void Present(float frameSeconds)
        {
            bool rebuilt = false;
            if (_model.Editor.Revision != _designRevision || Geometry == null)
            {
                _designRevision = _model.Editor.Revision;
                Rebuild(_model.Editor.Design);
                rebuilt = true;
            }

            if (rebuilt || _selection.Revision != _selectionRevision)
            {
                _selectionRevision = _selection.Revision;
                ApplyHighlights();
            }
        }

        public bool TryGetSelection(out Bounds bounds)
        {
            bounds = default;
            int selected = _selection.Selected;
            if (selected < 0 || !_partBounds.TryGetValue(selected, out bounds))
            {
                return false;
            }

            IReadOnlyList<int> subAssembly = Design.SubAssembly(selected);
            for (int i = 0; i < subAssembly.Count; i++)
            {
                if (_partBounds.TryGetValue(subAssembly[i], out Bounds part))
                {
                    bounds.Encapsulate(part);
                }
            }

            return true;
        }

        public Vector3 ToScene(int treeRoot, Vector3d point)
        {
            Vector3 origin = _treeOrigins.TryGetValue(treeRoot, out Vector3 o) ? o : VehicleOrigin();
            return SceneSpace.ToScene(point) + origin;
        }

        public Quaternion ToScene(QuaternionD rotation) => SceneSpace.ToScene(rotation);

        public Vector3 DirectionToScene(Vector3d direction) => SceneSpace.ToScene(direction);

        public bool TryGetPartPose(int instanceId, out Vector3 position, out Quaternion rotation)
        {
            if (_views.TryGetValue(instanceId, out AssemblyPartView view))
            {
                Transform t = view.transform;
                position = t.position;
                rotation = t.rotation;
                return true;
            }

            position = default;
            rotation = Quaternion.identity;
            return false;
        }

        void Rebuild(VehicleDesign design)
        {
            Design = design;
            Geometry = _model.Geometry.Derive(design);

            foreach (KeyValuePair<int, AssemblyPartView> entry in _views)
            {
                if (!design.TryGetPart(entry.Key, out DesignPart part) || part.PartId != entry.Value.PartId)
                {
                    _stale.Add(entry.Key);
                }
            }

            for (int i = 0; i < _stale.Count; i++)
            {
                _factory.ReleasePart(_views[_stale[i]]);
                _views.Remove(_stale[i]);
            }

            _stale.Clear();
            LayOutTrees(design);

            _partBounds.Clear();
            bool any = false;
            Bounds vehicle = StandBounds();
            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart part = design.Parts[i];
                DerivedPlacement placement = Geometry.Placements[i];
                if (!_views.TryGetValue(part.InstanceId, out AssemblyPartView view))
                {
                    view = _factory.AcquirePart(part.PartId, part.InstanceId);
                    _views[part.InstanceId] = view;
                }

                Vector3 position = ToScene(placement.TreeRoot, placement.Position);
                Quaternion rotation = ToScene(placement.Rotation);
                view.SetLocalPose(position, rotation);

                (float radius, float length) = Size(part.PartId);
                var bounds = new Bounds(position, RotatedExtents(rotation, new Vector3(radius, length * 0.5f, radius)) * 2f);
                _partBounds[part.InstanceId] = bounds;
                if (placement.IsConnected)
                {
                    if (!any)
                    {
                        vehicle = bounds;
                        any = true;
                    }
                    else
                    {
                        vehicle.Encapsulate(bounds);
                    }
                }
            }

            _vehicle = vehicle;
            Revision++;
        }

        /// <summary>The vehicle's origin puts its datum on the stand plane; loose trees stand on the floor in a row in front of the stand.</summary>
        void LayOutTrees(VehicleDesign design)
        {
            _treeOrigins.Clear();
            _treeExtents.Clear();
            for (int i = 0; i < design.Parts.Count; i++)
            {
                DerivedPlacement placement = Geometry.Placements[i];
                if (placement.IsConnected)
                {
                    continue;
                }

                (float radius, float length) = Size(design.Parts[i].PartId);
                Vector3d axis = placement.Rotation.Rotate(Vector3d.UnitZ);
                double across = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - axis.Z * axis.Z));
                double lowest = placement.Position.Z - System.Math.Abs(axis.Z) * length * 0.5 - across * radius;
                double reach = System.Math.Sqrt(placement.Position.X * placement.Position.X + placement.Position.Y * placement.Position.Y)
                               + radius + across * length * 0.5;
                TreeExtent extent = _treeExtents.TryGetValue(placement.TreeRoot, out TreeExtent found)
                    ? found
                    : new TreeExtent { Lowest = double.MaxValue, Radius = 0 };
                extent.Lowest = System.Math.Min(extent.Lowest, lowest);
                extent.Radius = System.Math.Max(extent.Radius, reach);
                _treeExtents[placement.TreeRoot] = extent;
            }

            _treeOrigins[design.RootInstanceId] = VehicleOrigin();
            float x = -_hall.LooseRowDistance;
            IReadOnlyList<int> loose = design.LooseRoots;
            for (int i = 0; i < loose.Count; i++)
            {
                if (!_treeExtents.TryGetValue(loose[i], out TreeExtent extent))
                {
                    continue;
                }

                float radius = (float)extent.Radius;
                x += radius;
                _treeOrigins[loose[i]] = new Vector3(x, (float)-extent.Lowest, _hall.LooseRowDistance);
                x += radius + _hall.LooseSpacing;
            }
        }

        Vector3 VehicleOrigin()
        {
            double datum = Geometry != null ? Geometry.DatumZ : 0.0;
            return new Vector3(0f, _hall.StandPlaneHeight - (float)datum, 0f);
        }

        void ApplyHighlights()
        {
            _siblings.Clear();
            _hidden.Clear();
            int selected = _selection.Selected;
            if (selected >= 0 && Design.Contains(selected))
            {
                IReadOnlyList<int> set = Design.SymmetrySet(selected);
                for (int i = 0; i < set.Count; i++)
                {
                    _siblings.Add(set[i]);
                }
            }

            if (_selection.Lifted >= 0 && Design.Contains(_selection.Lifted))
            {
                IReadOnlyList<int> lifted = Design.SubAssembly(_selection.Lifted);
                for (int i = 0; i < lifted.Count; i++)
                {
                    _hidden.Add(lifted[i]);
                }
            }

            foreach (KeyValuePair<int, AssemblyPartView> entry in _views)
            {
                int id = entry.Key;
                Color tint = id == selected ? _look.SelectedTint
                    : _siblings.Contains(id) ? _look.SiblingTint
                    : id == _selection.Hovered ? _look.HoverTint
                    : !Design.IsConnected(id) ? _look.LooseTint
                    : Color.black;
                entry.Value.SetTint(tint);
                entry.Value.SetVisible(!_hidden.Contains(id));
            }
        }

        Bounds StandBounds() =>
            new Bounds(new Vector3(0f, _hall.StandPlaneHeight * 0.5f, 0f), new Vector3(_hall.StandRadius * 2f, _hall.StandPlaneHeight, _hall.StandRadius * 2f));

        (float radius, float length) Size(string partId) =>
            _parts.TryGet(partId, out PartDefinition definition) ? ((float)definition.Radius, (float)definition.Length) : (0.5f, 2f);

        /// <summary>Half-extents of a box with half-extents <paramref name="extents"/> turned by <paramref name="rotation"/>, axis-aligned.</summary>
        static Vector3 RotatedExtents(Quaternion rotation, Vector3 extents)
        {
            Vector3 x = rotation * new Vector3(extents.x, 0f, 0f);
            Vector3 y = rotation * new Vector3(0f, extents.y, 0f);
            Vector3 z = rotation * new Vector3(0f, 0f, extents.z);
            return new Vector3(
                Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }
    }
}

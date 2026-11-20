using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The work area (vehicle-assembly UX §2.1, §4, §7): the vector overlay with its labels (ruler heights, centre read-outs),
    /// the placement preview chip near the ghost, the tool strip (symmetry, angle snap, overlays), the legend and the empty
    /// hall's hint. Positions are panel pixels; labels are pooled. Passive.
    /// </summary>
    public sealed class OverlayView
    {
        const int MarkerLabels = 4;

        readonly VisualElement _layer, _chip, _catalogue;
        readonly OverlayElement _overlay;
        readonly List<Label> _rulerLabels = new List<Label>();
        readonly Label[] _markerLabels = new Label[MarkerLabels];
        readonly Label _hallLabel, _chipText, _chipReason, _legend, _emptyHint;
        readonly Button _adapters, _symmetry, _snap, _centres, _nodes, _ruler;

        public OverlayView(VisualElement root)
        {
            _layer = UiFactory.Require<VisualElement>(root, "overlay-layer");
            _catalogue = UiFactory.Require<VisualElement>(root, "catalogue");
            _overlay = new OverlayElement();
            _layer.Add(_overlay);
            for (int i = 0; i < MarkerLabels; i++)
            {
                _markerLabels[i] = UiFactory.Label("t-mono-caption overlay-label marker-label");
                _markerLabels[i].pickingMode = PickingMode.Ignore;
                _layer.Add(_markerLabels[i]);
            }

            _hallLabel = UiFactory.Label("t-caption overlay-label hall-label");
            _hallLabel.pickingMode = PickingMode.Ignore;
            _layer.Add(_hallLabel);

            _chip = UiFactory.Require<VisualElement>(root, "preview-chip");
            _chipText = UiFactory.Require<Label>(root, "preview-text");
            _chipReason = UiFactory.Require<Label>(root, "preview-reason");
            _adapters = UiFactory.Require<Button>(root, "btn-adapters");
            _adapters.clicked += () => ShowAdaptersClicked?.Invoke();
            _legend = UiFactory.Require<Label>(root, "legend-text");
            _emptyHint = UiFactory.Require<Label>(root, "empty-hint");
            _symmetry = UiFactory.Require<Button>(root, "btn-symmetry");
            _snap = UiFactory.Require<Button>(root, "btn-snap");
            _centres = UiFactory.Require<Button>(root, "btn-centres");
            _nodes = UiFactory.Require<Button>(root, "btn-nodes");
            _ruler = UiFactory.Require<Button>(root, "btn-ruler");
            _symmetry.clicked += () => SymmetryClicked?.Invoke();
            _snap.clicked += () => SnapClicked?.Invoke();
            _centres.clicked += () => CentresClicked?.Invoke();
            _nodes.clicked += () => NodesClicked?.Invoke();
            _ruler.clicked += () => RulerClicked?.Invoke();
        }

        public event Action SymmetryClicked;
        public event Action SnapClicked;
        public event Action CentresClicked;
        public event Action NodesClicked;
        public event Action RulerClicked;
        public event Action ShowAdaptersClicked;

        /// <summary>The overlay layer's size in panel pixels (screen positions map onto it).</summary>
        public Vector2 PanelSize => new Vector2(_layer.resolvedStyle.width, _layer.resolvedStyle.height);

        /// <summary>The work area's left edge in panel pixels (right of the catalogue), where the height ruler stands.</summary>
        public float WorkAreaLeft => _catalogue.worldBound.xMax - _layer.worldBound.xMin;

        /// <summary>The vector overlay, for the frame's geometry (Begin → Add… → Commit).</summary>
        public OverlayElement Overlay => _overlay;

        /// <summary>Shows <paramref name="count"/> ruler height labels (pooled).</summary>
        public void SetRulerLabelCount(int count)
        {
            while (_rulerLabels.Count < count)
            {
                Label label = UiFactory.Label("t-caption overlay-label ruler-label");
                label.pickingMode = PickingMode.Ignore;
                _layer.Add(label);
                _rulerLabels.Add(label);
            }

            for (int i = 0; i < _rulerLabels.Count; i++)
            {
                UiFactory.Show(_rulerLabels[i], i < count);
            }
        }

        public void SetRulerLabel(int index, string text, Vector2 at) => Place(_rulerLabels[index], text, at);

        public void SetHallLabel(bool visible, string text, Vector2 at)
        {
            UiFactory.Show(_hallLabel, visible);
            if (visible)
            {
                Place(_hallLabel, text, at);
            }
        }

        /// <summary>A centre's read-out next to its glyph (index 0 CoM wet, 1 CoM dry, 2 CoT, 3 CoP); null text hides it.</summary>
        public void SetMarkerLabel(int index, string text, Vector2 at)
        {
            UiFactory.Show(_markerLabels[index], text != null);
            if (text != null)
            {
                Place(_markerLabels[index], text, at);
            }
        }

        /// <summary>The preview chip: hidden, or at <paramref name="at"/> with its line and the refusal reason (caution).</summary>
        public void SetChip(bool visible, Vector2 at, string text, string reason, bool showAdapters)
        {
            UiFactory.Show(_chip, visible);
            if (!visible)
            {
                return;
            }

            _chip.style.left = at.x;
            _chip.style.top = at.y;
            UiFactory.SetText(_chipText, text);
            UiFactory.Show(_chipText, !string.IsNullOrEmpty(text));
            UiFactory.SetText(_chipReason, reason);
            UiFactory.Show(_chipReason, !string.IsNullOrEmpty(reason));
            UiFactory.Show(_adapters, showAdapters);
        }

        public void SetTools(string symmetry, bool snap, bool centres, bool nodes, bool ruler)
        {
            UiFactory.SetText(_symmetry, symmetry);
            _snap.EnableInClassList("chip--on", snap);
            _centres.EnableInClassList("chip--on", centres);
            _nodes.EnableInClassList("chip--on", nodes);
            _ruler.EnableInClassList("chip--on", ruler);
        }

        public void SetLegend(string text)
        {
            UiFactory.SetText(_legend, text);
            UiFactory.Show(_legend.parent, !string.IsNullOrEmpty(text));
        }

        public void SetEmptyHint(bool visible) => UiFactory.Show(_emptyHint, visible);

        static void Place(Label label, string text, Vector2 at)
        {
            UiFactory.SetText(label, text);
            label.style.left = at.x;
            label.style.top = at.y;
        }
    }
}

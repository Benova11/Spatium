using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The part panel (vehicle-assembly UX §10), also the catalogue's read-only hover card: title and tag, an identity line,
    /// key/value rows, one fill slider per resource, the thrust limiter and the part's actions. Rows and sliders are pooled.
    /// Passive: setters, and the player's intents as events.
    /// </summary>
    public sealed class PartPanelView
    {
        readonly VisualElement _root, _rows, _resources, _actions, _thrustRow;
        readonly Label _title, _tag, _identity, _thrustValue;
        readonly SliderView _thrust;
        readonly List<Row> _rowPool = new List<Row>();
        readonly List<ResourceRow> _resourcePool = new List<ResourceRow>();
        readonly Button _makeRoot;

        public PartPanelView(VisualElement root, bool editable)
        {
            _root = root;
            root.Clear();
            VisualElement header = UiFactory.Box("row part-panel-header");
            _title = UiFactory.Label("t-label part-panel-title");
            _tag = UiFactory.Label("t-caption tag");
            header.Add(_title);
            header.Add(UiFactory.Box("spacer"));
            header.Add(_tag);
            if (editable)
            {
                header.Add(UiFactory.Button("icon-button", "×", () => CloseClicked?.Invoke(), "Close (Esc)"));
            }

            root.Add(header);
            _identity = UiFactory.Label("t-caption part-panel-identity");
            root.Add(_identity);
            _rows = UiFactory.Box("part-panel-rows");
            root.Add(_rows);
            _resources = UiFactory.Box("part-panel-resources");
            root.Add(_resources);

            _thrustRow = UiFactory.Box("row slider-row");
            _thrustRow.Add(UiFactory.Label("t-caption slider-key", "THRUST LIMIT"));
            _thrust = new SliderView("thrust-slider");
            _thrust.Dragged += v => ThrustDragged?.Invoke(v);
            _thrust.Released += v => ThrustReleased?.Invoke(v);
            _thrust.Cancelled += () => SliderCancelled?.Invoke();
            _thrustRow.Add(_thrust.Root);
            _thrustValue = UiFactory.Label("t-mono-caption slider-value");
            _thrustRow.Add(_thrustValue);
            root.Add(_thrustRow);

            _actions = UiFactory.Box("row part-panel-actions");
            if (editable)
            {
                _actions.Add(UiFactory.Button("small-button", "DETACH", () => DetachClicked?.Invoke(), "Lift to the floor"));
                _actions.Add(UiFactory.Button("small-button", "DUPLICATE", () => DuplicateClicked?.Invoke(), "Duplicate (Ctrl+D)"));
                _actions.Add(UiFactory.Button("small-button", "DELETE", () => DeleteClicked?.Invoke(), "Delete (Del) - Ctrl+Z restores"));
                _makeRoot = UiFactory.Button("small-button", "MAKE ROOT", () => MakeRootClicked?.Invoke(), "Re-parent the tree here; nothing moves");
                _actions.Add(_makeRoot);
            }

            root.Add(_actions);
            UiFactory.Show(_actions, editable);
        }

        public event Action CloseClicked;
        public event Action DetachClicked;
        public event Action DuplicateClicked;
        public event Action DeleteClicked;
        public event Action MakeRootClicked;

        /// <summary>A resource's fill slider moved (resource row index, 0..1).</summary>
        public event Action<int, float> FillDragged;

        /// <summary>A resource's fill slider was released (resource row index, 0..1).</summary>
        public event Action<int, float> FillReleased;

        public event Action<float> ThrustDragged;
        public event Action<float> ThrustReleased;

        /// <summary>A slider lost its drag without a release (see <see cref="SliderView.Cancelled"/>).</summary>
        public event Action SliderCancelled;

        public VisualElement Root => _root;

        public void SetVisible(bool visible) => UiFactory.Show(_root, visible);

        public void SetHeader(string title, string tag, string identity)
        {
            UiFactory.SetText(_title, title);
            UiFactory.SetText(_tag, tag);
            UiFactory.Show(_tag, !string.IsNullOrEmpty(tag));
            UiFactory.SetText(_identity, identity);
        }

        public void SetMakeRootEnabled(bool enabled) => _makeRoot?.SetEnabled(enabled);

        /// <summary>Shows <paramref name="count"/> key/value rows (building more when needed).</summary>
        public void SetRowCount(int count)
        {
            while (_rowPool.Count < count)
            {
                var row = new Row();
                _rows.Add(row.Root);
                _rowPool.Add(row);
            }

            for (int i = 0; i < _rowPool.Count; i++)
            {
                UiFactory.Show(_rowPool[i].Root, i < count);
            }
        }

        public void SetRow(int index, string key, string value)
        {
            UiFactory.SetText(_rowPool[index].Key, key);
            UiFactory.SetText(_rowPool[index].Value, value);
        }

        /// <summary>Shows <paramref name="count"/> resource rows; <paramref name="editable"/> shows their sliders.</summary>
        public void SetResourceCount(int count, bool editable)
        {
            while (_resourcePool.Count < count)
            {
                int index = _resourcePool.Count;
                var row = new ResourceRow();
                row.Slider.Dragged += v => FillDragged?.Invoke(index, v);
                row.Slider.Released += v => FillReleased?.Invoke(index, v);
                row.Slider.Cancelled += () => SliderCancelled?.Invoke();
                _resources.Add(row.Root);
                _resourcePool.Add(row);
            }

            for (int i = 0; i < _resourcePool.Count; i++)
            {
                UiFactory.Show(_resourcePool[i].Root, i < count);
                UiFactory.Show(_resourcePool[i].Slider.Root, editable);
            }
        }

        public void SetResource(int index, string name, string amount, float fill, string percent)
        {
            ResourceRow row = _resourcePool[index];
            UiFactory.SetText(row.Name, name);
            UiFactory.SetText(row.Amount, amount);
            UiFactory.SetText(row.Percent, percent);
            row.Slider.SetValue(fill);
        }

        /// <summary>Updates a resource row's amount and percent while its slider is dragged.</summary>
        public void SetResourceReadout(int index, string amount, string percent)
        {
            UiFactory.SetText(_resourcePool[index].Amount, amount);
            UiFactory.SetText(_resourcePool[index].Percent, percent);
        }

        /// <summary>The thrust limiter: hidden for a part without an engine.</summary>
        public void SetThrust(bool visible, float limit, float minimum, string percent)
        {
            UiFactory.Show(_thrustRow, visible);
            _thrust.SetMinimum(minimum);
            _thrust.SetValue(limit);
            UiFactory.SetText(_thrustValue, percent);
        }

        public void SetThrustReadout(string percent) => UiFactory.SetText(_thrustValue, percent);

        sealed class Row
        {
            public Row()
            {
                Root = UiFactory.Box("row kv-row");
                Key = UiFactory.Label("t-caption kv-key");
                Value = UiFactory.Label("t-mono-caption kv-value");
                Root.Add(Key);
                Root.Add(UiFactory.Box("spacer"));
                Root.Add(Value);
            }

            public VisualElement Root { get; }
            public Label Key { get; }
            public Label Value { get; }
        }

        sealed class ResourceRow
        {
            public ResourceRow()
            {
                Root = UiFactory.Box("resource-row");
                VisualElement top = UiFactory.Box("row");
                Name = UiFactory.Label("t-caption kv-key");
                Amount = UiFactory.Label("t-mono-caption kv-value");
                top.Add(Name);
                top.Add(UiFactory.Box("spacer"));
                top.Add(Amount);
                Root.Add(top);
                VisualElement bottom = UiFactory.Box("row slider-row");
                bottom.Add(UiFactory.Label("t-caption slider-key", "FILL"));
                Slider = new SliderView("fill-slider");
                bottom.Add(Slider.Root);
                Percent = UiFactory.Label("t-mono-caption slider-value");
                bottom.Add(Percent);
                Root.Add(bottom);
            }

            public VisualElement Root { get; }
            public Label Name { get; }
            public Label Amount { get; }
            public Label Percent { get; }
            public SliderView Slider { get; }
        }
    }
}

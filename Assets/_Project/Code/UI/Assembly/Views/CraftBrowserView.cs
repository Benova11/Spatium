using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The craft browser (vehicle-assembly UX §11): a modal list of crafts — stock first, tagged <c>STOCK</c> — each with its
    /// figures and Open / Delete, a message line (errors, the missing-parts report) and, when saving, a name field with Save as.
    /// Rows are pooled. Passive: it reports rows by index and the typed name.
    /// </summary>
    public sealed class CraftBrowserView
    {
        readonly VisualElement _layer, _list, _saveRow;
        readonly Label _title, _message;
        readonly TextField _name;
        readonly List<Row> _rows = new List<Row>();

        public CraftBrowserView(VisualElement root)
        {
            _layer = UiFactory.Require<VisualElement>(root, "browser-layer");
            _list = UiFactory.Require<VisualElement>(root, "browser-list");
            _saveRow = UiFactory.Require<VisualElement>(root, "browser-save-row");
            _title = UiFactory.Require<Label>(root, "browser-title");
            _message = UiFactory.Require<Label>(root, "browser-message");
            _name = UiFactory.Require<TextField>(root, "browser-name");
            UiFactory.Require<Button>(root, "browser-save").clicked += () => SaveAsClicked?.Invoke(_name.value);
            UiFactory.Require<Button>(root, "browser-close").clicked += () => CloseClicked?.Invoke();
        }

        public event Action<int> OpenClicked;
        public event Action<int> DeleteClicked;
        public event Action<string> SaveAsClicked;
        public event Action CloseClicked;

        /// <summary>True while the name field has the keyboard.</summary>
        public bool NameHasFocus => _name.focusController?.focusedElement == _name;

        public void SetVisible(bool visible) => UiFactory.Show(_layer, visible);

        /// <summary>True while the browser is shown.</summary>
        public bool IsOpen => !_layer.ClassListContains("hidden");

        /// <summary>The title and whether the save row (name field, Save as) shows; <paramref name="name"/> prefills it.</summary>
        public void SetMode(string title, bool saving, string name)
        {
            UiFactory.SetText(_title, title);
            UiFactory.Show(_saveRow, saving);
            if (saving)
            {
                _name.SetValueWithoutNotify(name);
            }
        }

        /// <summary>The message line; <paramref name="caution"/> colours it.</summary>
        public void SetMessage(string text, bool caution)
        {
            UiFactory.SetText(_message, text);
            UiFactory.Show(_message, !string.IsNullOrEmpty(text));
            _message.EnableInClassList("c-caution", caution);
        }

        public void SetRowCount(int count)
        {
            while (_rows.Count < count)
            {
                int index = _rows.Count;
                var row = new Row();
                row.Open.clicked += () => OpenClicked?.Invoke(index);
                row.Delete.clicked += () => DeleteClicked?.Invoke(index);
                _list.Add(row.Root);
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                UiFactory.Show(_rows[i].Root, i < count);
            }
        }

        /// <summary>A row: name, tag (<c>STOCK</c> or empty), the figures line, the edited time, and whether it can be deleted.</summary>
        public void SetRow(int index, string name, string tag, string figures, string edited, bool deletable, string openLabel)
        {
            Row row = _rows[index];
            UiFactory.SetText(row.Name, name);
            UiFactory.SetText(row.Tag, tag);
            UiFactory.Show(row.Tag, !string.IsNullOrEmpty(tag));
            UiFactory.SetText(row.Figures, figures);
            UiFactory.SetText(row.Edited, edited);
            UiFactory.SetText(row.Open, openLabel);
            UiFactory.Show(row.Open, !string.IsNullOrEmpty(openLabel));
            UiFactory.Show(row.Delete, deletable);
        }

        sealed class Row
        {
            public Row()
            {
                Root = UiFactory.Box("row craft-row");
                VisualElement text = UiFactory.Box("craft-row-text");
                VisualElement top = UiFactory.Box("row");
                Name = UiFactory.Label("craft-row-name");
                Tag = UiFactory.Label("t-caption tag");
                top.Add(Name);
                top.Add(Tag);
                text.Add(top);
                Figures = UiFactory.Label("t-mono-caption craft-row-figures");
                text.Add(Figures);
                Edited = UiFactory.Label("t-caption craft-row-edited");
                text.Add(Edited);
                Root.Add(text);
                Root.Add(UiFactory.Box("spacer"));
                Open = UiFactory.Button("small-button", "OPEN", null);
                Delete = UiFactory.Button("small-button small-button--danger", "DELETE", null);
                Root.Add(Open);
                Root.Add(Delete);
            }

            public VisualElement Root { get; }
            public Label Name { get; }
            public Label Tag { get; }
            public Label Figures { get; }
            public Label Edited { get; }
            public Button Open { get; }
            public Button Delete { get; }
        }
    }
}

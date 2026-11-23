using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The launch checklist (vehicle-assembly UX §9): a header (<c>READY</c>, <c>READY - 2 cautions</c>, <c>2 BLOCKERS</c>) and
    /// one line per item — level glyph and word, the text, an optional action (<c>[Delete loose]</c>). Lines are pooled.
    /// A click on a line asks to frame its parts.
    /// </summary>
    public sealed class ChecklistView
    {
        static readonly string[] LevelClasses = { "check--advisory", "check--caution", "check--blocker" };

        readonly Label _header;
        readonly VisualElement _list, _block;
        readonly List<Line> _lines = new List<Line>();

        public ChecklistView(VisualElement root)
        {
            _block = UiFactory.Require<VisualElement>(root, "checklist-block");
            _header = UiFactory.Require<Label>(root, "checklist-header");
            _list = UiFactory.Require<VisualElement>(root, "checklist-list");
            _header.RegisterCallback<ClickEvent>(_ => HeaderClicked?.Invoke());
        }

        /// <summary>The header was clicked (shows or collapses the cautions and advisories).</summary>
        public event Action HeaderClicked;

        /// <summary>A line was clicked (its index).</summary>
        public event Action<int> LineClicked;

        /// <summary>A line's action was clicked (its index).</summary>
        public event Action<int> ActionClicked;

        /// <summary>The header: its words and state class (<c>checklist--ready</c>, <c>--caution</c>, <c>--blocked</c>).</summary>
        public void SetHeader(string text, string stateClass)
        {
            UiFactory.SetText(_header, text);
            _block.EnableInClassList("checklist--ready", stateClass == "checklist--ready");
            _block.EnableInClassList("checklist--caution", stateClass == "checklist--caution");
            _block.EnableInClassList("checklist--blocked", stateClass == "checklist--blocked");
        }

        public void SetLineCount(int count)
        {
            while (_lines.Count < count)
            {
                int index = _lines.Count;
                var line = new Line();
                line.Root.RegisterCallback<ClickEvent>(_ => LineClicked?.Invoke(index));
                line.Action.clicked += () => ActionClicked?.Invoke(index);
                _list.Add(line.Root);
                _lines.Add(line);
            }

            for (int i = 0; i < _lines.Count; i++)
            {
                UiFactory.Show(_lines[i].Root, i < count);
            }
        }

        /// <summary>A line: level (0 advisory, 1 caution, 2 blocker), its word, the text, and an action label (empty: none).</summary>
        public void SetLine(int index, int level, string word, string text, string action)
        {
            Line line = _lines[index];
            for (int i = 0; i < LevelClasses.Length; i++)
            {
                line.Root.EnableInClassList(LevelClasses[i], i == level);
            }

            UiFactory.SetText(line.Word, word);
            UiFactory.SetText(line.Text, text);
            UiFactory.SetText(line.Action, action);
            UiFactory.Show(line.Action, !string.IsNullOrEmpty(action));
        }

        sealed class Line
        {
            public Line()
            {
                Root = UiFactory.Box("row check-line");
                Root.Add(UiFactory.Box("check-glyph"));
                Word = UiFactory.Label("t-label check-word");
                Root.Add(Word);
                Text = UiFactory.Label("check-text");
                Root.Add(Text);
                Action = UiFactory.Button("small-button check-action", string.Empty, null);
                Root.Add(Action);
            }

            public VisualElement Root { get; }
            public Label Word { get; }
            public Label Text { get; }
            public Button Action { get; }
        }
    }
}

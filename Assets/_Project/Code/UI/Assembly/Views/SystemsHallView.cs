using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The engineering column's SYSTEMS section (UX living-vehicle §8.1): a header (title, verdict) that folds the section, and one mono line per row,
    /// each with its formula as the tooltip. Passive; lines are pooled.
    /// </summary>
    public sealed class SystemsHallView
    {
        readonly VisualElement _block, _rows;
        readonly Label _title, _verdict;
        readonly List<Label> _lines = new List<Label>();

        public SystemsHallView(VisualElement root)
        {
            _block = UiFactory.Require<VisualElement>(root, "systems-block");
            _rows = UiFactory.Require<VisualElement>(root, "systems-rows");
            _title = UiFactory.Require<Label>(root, "systems-title");
            _verdict = UiFactory.Require<Label>(root, "systems-verdict");
            UiFactory.Require<VisualElement>(root, "systems-header").RegisterCallback<ClickEvent>(_ => HeaderClicked?.Invoke());
        }

        /// <summary>The header was clicked (folds or unfolds the rows).</summary>
        public event Action HeaderClicked;

        public void SetVisible(bool visible) => UiFactory.Show(_block, visible);

        /// <summary>The header: its words, the verdict and whether the verdict is a caution.</summary>
        public void SetHeader(string title, string verdict, bool caution)
        {
            UiFactory.SetText(_title, title);
            UiFactory.SetText(_verdict, verdict);
            _verdict.EnableInClassList("c-caution", caution);
            _verdict.EnableInClassList("c-nominal", !caution);
        }

        public void SetFolded(bool folded) => UiFactory.Show(_rows, !folded);

        public void SetLineCount(int count)
        {
            while (_lines.Count < count)
            {
                Label line = UiFactory.Label("t-mono-caption systems-line");
                _rows.Add(line);
                _lines.Add(line);
            }

            for (int i = 0; i < _lines.Count; i++)
            {
                UiFactory.Show(_lines[i], i < count);
            }
        }

        /// <summary>A line's text and its tooltip (the row's formula in words; empty for none).</summary>
        public void SetLine(int index, string text, string tooltip)
        {
            UiFactory.SetText(_lines[index], text);
            _lines[index].tooltip = tooltip;
        }
    }
}

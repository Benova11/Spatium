using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// A drop-down list of choices anchored under a control (the target selector, the stage conditions): one at a time; a
    /// click outside closes it. Option labels are pooled. Passive: it reports the chosen index to whoever opened it.
    /// </summary>
    public sealed class ChoiceMenuView
    {
        readonly VisualElement _layer, _menu;
        readonly List<Label> _options = new List<Label>();
        Action<int> _chosen;

        public ChoiceMenuView(VisualElement root)
        {
            _layer = UiFactory.Require<VisualElement>(root, "menu-layer");
            _menu = UiFactory.Require<VisualElement>(root, "menu");
            _layer.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == _layer)
                {
                    Close();
                }
            });
        }

        public bool IsOpen => !_layer.ClassListContains("hidden");

        /// <summary>
        /// Opens under <paramref name="anchor"/> with <paramref name="labels"/> (<paramref name="selected"/> marked); the chosen index
        /// goes to <paramref name="chosen"/> — the menu's one owner until it closes.
        /// </summary>
        public void Open(VisualElement anchor, IReadOnlyList<string> labels, int selected, Action<int> chosen)
        {
            _chosen = chosen;
            while (_options.Count < labels.Count)
            {
                int index = _options.Count;
                Label option = UiFactory.Label("menu-option");
                option.RegisterCallback<ClickEvent>(_ =>
                {
                    Action<int> pending = _chosen;
                    Close();
                    pending?.Invoke(index);
                });
                _menu.Add(option);
                _options.Add(option);
            }

            for (int i = 0; i < _options.Count; i++)
            {
                bool shown = i < labels.Count;
                UiFactory.Show(_options[i], shown);
                if (shown)
                {
                    UiFactory.SetText(_options[i], labels[i]);
                    _options[i].EnableInClassList("menu-option--selected", i == selected);
                }
            }

            UnityEngine.Rect bounds = anchor.worldBound;
            UnityEngine.Rect layer = _layer.parent.worldBound;
            _menu.style.left = bounds.xMin - layer.xMin;
            _menu.style.top = bounds.yMax - layer.yMin + 2f;
            _menu.style.minWidth = bounds.width;
            UiFactory.Show(_layer, true);
        }

        public void Close()
        {
            _chosen = null;
            UiFactory.Show(_layer, false);
        }
    }
}

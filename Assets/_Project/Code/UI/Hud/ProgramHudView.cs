using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Hud
{
    /// <summary>Every text the flight computer's HUD shows, named once (the view's element table).</summary>
    public enum ProgramHudText
    {
        Name, State, Key, Status, Note,
    }

    /// <summary>
    /// The flight computer on the HUD (planning UX §6.1): the PROGRAM block (program, state, the phase row, the status line, a note)
    /// and the PROG chip's list, a passive view on the HUD's own document. Phase labels and list items are pooled: built when more are
    /// needed, then only shown, hidden and re-texted. Raises the chip and item clicks as intents.
    /// </summary>
    public sealed class ProgramHudView : MonoBehaviour
    {
        static readonly string[] TextNames = { "program-name", "program-state", "program-key", "program-status", "program-note" };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly List<Label> _phases = new List<Label>();
        readonly List<ListItem> _items = new List<ListItem>();
        VisualElement _block, _phaseRow, _list, _note;
        bool _bound;

        /// <summary>The PROG chip was clicked (open or close the list).</summary>
        public event Action ChipClicked;

        /// <summary>A program in the list was clicked (its index in the list).</summary>
        public event Action<int> ItemClicked;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null || root.Q("program-block") == null)
            {
                return false;
            }

            for (int i = 0; i < TextNames.Length; i++)
            {
                _texts[i] = root.Q<Label>(TextNames[i]) ?? throw new InvalidOperationException($"FlightHud.uxml has no label '{TextNames[i]}'.");
            }

            _block = root.Q("program-block");
            _phaseRow = root.Q("program-phases");
            _list = root.Q("prog-list");
            _note = root.Q("program-note");
            root.Q("ascent-chip").RegisterCallback<ClickEvent>(_ => ChipClicked?.Invoke());
            _bound = true;
            return true;
        }

        public void SetText(ProgramHudText id, string text) => _texts[(int)id].text = text;

        public void SetTextClass(ProgramHudText id, string className, bool on) => _texts[(int)id].EnableInClassList(className, on);

        public void SetBlockVisible(bool visible) => _block.EnableInClassList("program-block--none", !visible);

        /// <summary>The block shows its header only (program, state, key): its phases, status and note fold away (gate S6 blocker 4).</summary>
        public void SetBlockCollapsed(bool collapsed) => _block.EnableInClassList("program-block--collapsed", collapsed);

        public void SetNoteVisible(bool visible) => _note.EnableInClassList("program-note--none", !visible);

        public void SetListVisible(bool visible) => _list.EnableInClassList("prog-list--none", !visible);

        /// <summary>Shows <paramref name="count"/> phase words (building more labels when needed).</summary>
        public void SetPhaseCount(int count)
        {
            while (_phases.Count < count)
            {
                var label = new Label();
                label.AddToClassList("program-phase");
                _phaseRow.Add(label);
                _phases.Add(label);
            }

            for (int i = 0; i < _phases.Count; i++)
            {
                _phases[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>Phase <paramref name="index"/>: its text, and whether it is the current one (accent, underlined) or behind it.</summary>
        public void SetPhase(int index, string text, bool current, bool done)
        {
            Label label = _phases[index];
            label.text = text;
            label.EnableInClassList("program-phase--current", current);
            label.EnableInClassList("program-phase--done", done);
        }

        /// <summary>Shows <paramref name="count"/> list items (building more when needed).</summary>
        public void SetItemCount(int count)
        {
            while (_items.Count < count)
            {
                int index = _items.Count;
                var item = new ListItem();
                item.Root.RegisterCallback<ClickEvent>(_ => ItemClicked?.Invoke(index));
                _list.Add(item.Root);
                _items.Add(item);
            }

            for (int i = 0; i < _items.Count; i++)
            {
                _items[i].Root.style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>List item <paramref name="index"/>: the program's word, why it cannot engage (empty when it can), and its state classes.</summary>
        public void SetItem(int index, string word, string reason, bool selected, bool available)
        {
            ListItem item = _items[index];
            item.Word.text = word;
            item.Reason.text = reason;
            item.Root.EnableInClassList("prog-item--selected", selected);
            item.Root.EnableInClassList("prog-item--unavailable", !available);
        }

        /// <summary>One row of the PROG list.</summary>
        sealed class ListItem
        {
            public ListItem()
            {
                Root = new VisualElement();
                Root.AddToClassList("prog-item");
                Word = new Label();
                Word.AddToClassList("prog-item-word");
                Reason = new Label();
                Reason.AddToClassList("prog-item-reason");
                Root.Add(Word);
                Root.Add(Reason);
            }

            public VisualElement Root { get; }
            public Label Word { get; }
            public Label Reason { get; }
        }
    }
}

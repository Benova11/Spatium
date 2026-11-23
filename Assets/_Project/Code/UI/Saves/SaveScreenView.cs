using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Saves
{
    /// <summary>One list row's words (the presenter's, through the save words).</summary>
    public readonly struct SaveRowText
    {
        public SaveRowText(string kind, string name, string vehicle, string met, string situation, string saved, string tag, string tagHover, bool loadable)
        {
            Kind = kind;
            Name = name;
            Vehicle = vehicle;
            Met = met;
            Situation = situation;
            Saved = saved;
            Tag = tag;
            TagHover = tagHover;
            Loadable = loadable;
        }

        public string Kind { get; }
        public string Name { get; }
        public string Vehicle { get; }
        public string Met { get; }
        public string Situation { get; }
        public string Saved { get; }
        public string Tag { get; }
        public string TagHover { get; }
        public bool Loadable { get; }
    }

    /// <summary>
    /// The save / load screen (living-vehicle UX §11.3; S6 T6b), a passive view (rules §6) over <c>SaveScreen.uxml</c>: open or closed, its
    /// title and mode (the name row for SAVE), the filter, the rows (built here from their words), the selection, the empty line, the detail
    /// line, the message panel (a question or a load failure with up to two buttons), and the player's clicks and typing as events.
    /// </summary>
    public sealed class SaveScreenView : MonoBehaviour
    {
        [SerializeField] UIDocument _document;

        readonly List<VisualElement> _rows = new List<VisualElement>();
        VisualElement _root, _nameRow, _message, _filter;
        ScrollView _list;
        Label _title, _empty, _detail, _messageText, _messageDetail;
        Button _filterFlight, _filterAll, _messagePrimary, _messageSecondary, _load, _delete;
        TextField _name;
        bool _textFocus;

        public event Action<int> RowClicked;
        public event Action<int> RowChosen;
        public event Action<bool> FilterClicked;
        public event Action SaveClicked;
        public event Action LoadClicked;
        public event Action DeleteClicked;
        public event Action CloseClicked;
        public event Action MessagePrimaryClicked;
        public event Action MessageSecondaryClicked;

        public bool IsBound => _root != null;

        /// <summary>True while the screen is shown (the UI gate's modal layer).</summary>
        public bool IsOpen => _root != null && !_root.ClassListContains("menu-root--closed");

        /// <summary>True while the name field has the keyboard (the scene's keys are the field's).</summary>
        public bool HasTextFocus => _textFocus;

        /// <summary>The name typed.</summary>
        public string NameText => _name?.value ?? string.Empty;

        public bool TryBind()
        {
            if (_root != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement?.Q("save-root") : null;
            if (root == null)
            {
                return false;
            }

            _title = root.Q<Label>("save-title");
            _filter = root.Q("save-filter");
            _filterFlight = root.Q<Button>("save-filter-flight");
            _filterAll = root.Q<Button>("save-filter-all");
            _filterFlight.clicked += () => FilterClicked?.Invoke(false);
            _filterAll.clicked += () => FilterClicked?.Invoke(true);
            _nameRow = root.Q("save-name-row");
            _name = root.Q<TextField>("save-name");
            _name.RegisterCallback<FocusInEvent>(_ => _textFocus = true);
            _name.RegisterCallback<FocusOutEvent>(_ => _textFocus = false);
            _name.RegisterCallback<KeyDownEvent>(OnNameKey, TrickleDown.TrickleDown);
            root.Q<Button>("save-commit").clicked += () => SaveClicked?.Invoke();
            _list = root.Q<ScrollView>("save-list");
            _empty = root.Q<Label>("save-empty");
            _detail = root.Q<Label>("save-detail");
            _message = root.Q("save-message");
            _messageText = root.Q<Label>("save-message-text");
            _messageDetail = root.Q<Label>("save-message-detail");
            _messagePrimary = root.Q<Button>("save-message-primary");
            _messageSecondary = root.Q<Button>("save-message-secondary");
            _messagePrimary.clicked += () => MessagePrimaryClicked?.Invoke();
            _messageSecondary.clicked += () => MessageSecondaryClicked?.Invoke();
            _load = root.Q<Button>("save-load");
            _delete = root.Q<Button>("save-delete");
            _load.clicked += () => LoadClicked?.Invoke();
            _delete.clicked += () => DeleteClicked?.Invoke();
            root.Q<Button>("save-close").clicked += () => CloseClicked?.Invoke();
            KeyboardSafety.ButtonsNonFocusable(root);
            _root = root;
            return true;
        }

        public void SetOpen(bool open)
        {
            _root.EnableInClassList("menu-root--closed", !open);
            if (!open)
            {
                _name.Blur();
                _textFocus = false;
            }
        }

        /// <summary>The title (<c>SAVE</c>, <c>LOAD</c>); the name row shows for SAVE (<paramref name="naming"/>), with the load verb hidden.</summary>
        public void SetMode(string title, bool naming)
        {
            _title.text = title;
            _nameRow.EnableInClassList("save-name-row--hidden", !naming);
            _load.EnableInClassList("menu-button--hidden", naming);
        }

        /// <summary>The filter (hidden when <paramref name="shown"/> is false: the entry screen lists every flight), All or This flight lit.</summary>
        public void SetFilter(bool shown, bool all)
        {
            _filter.EnableInClassList("save-segment--hidden", !shown);
            _filterAll.EnableInClassList("save-segment--on", all);
            _filterFlight.EnableInClassList("save-segment--on", !all);
        }

        /// <summary>Rebuilds the rows (only when the list changed).</summary>
        public void SetRows(IReadOnlyList<SaveRowText> rows)
        {
            _list.Clear();
            _rows.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                int index = i;
                SaveRowText text = rows[i];
                var row = new VisualElement();
                row.AddToClassList("save-row");
                row.EnableInClassList("save-row--unloadable", !text.Loadable);
                row.Add(Cell(text.Kind, "save-cell--kind"));
                row.Add(Cell(text.Name, "save-cell--name"));
                row.Add(Cell(text.Vehicle, "save-cell--vehicle"));
                row.Add(Cell(text.Met, "save-cell--met"));
                row.Add(Cell(text.Situation, "save-cell--situation"));
                row.Add(Cell(text.Saved, "save-cell--saved"));
                Label tag = Cell(text.Tag, "save-cell--tag");
                tag.tooltip = text.TagHover;
                row.Add(tag);
                row.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.clickCount >= 2)
                    {
                        RowChosen?.Invoke(index);
                    }
                    else
                    {
                        RowClicked?.Invoke(index);
                    }
                });
                _list.Add(row);
                _rows.Add(row);
            }
        }

        public void SetSelected(int index)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].EnableInClassList("save-row--selected", i == index);
            }

            if (index >= 0 && index < _rows.Count)
            {
                _list.ScrollTo(_rows[index]);
            }
        }

        /// <summary>The empty-state line; null hides it.</summary>
        public void SetEmpty(string text)
        {
            _empty.EnableInClassList("save-empty--hidden", text == null);
            _empty.text = text ?? string.Empty;
        }

        public void SetDetail(string text) => _detail.text = text;

        /// <summary>Whether the verbs apply to the selection (greyed when not: nothing selected, a save that cannot load).</summary>
        public void SetVerbs(bool load, bool delete)
        {
            _load.EnableInClassList("menu-button--disabled", !load);
            _delete.EnableInClassList("menu-button--disabled", !delete);
        }

        /// <summary>
        /// The message panel: a question or a failure, a details line (hidden when empty), the primary button's word and the secondary's
        /// (hidden when null). A null <paramref name="text"/> closes it.
        /// </summary>
        public void SetMessage(string text, string detail, string primary, string secondary)
        {
            _message.EnableInClassList("menu-confirm--closed", text == null);
            if (text == null)
            {
                return;
            }

            _messageText.text = text;
            _messageDetail.text = detail ?? string.Empty;
            _messageDetail.EnableInClassList("save-message-detail--none", string.IsNullOrEmpty(detail));
            _messagePrimary.text = primary;
            _messageSecondary.EnableInClassList("menu-button--hidden", secondary == null);
            _messageSecondary.text = secondary ?? string.Empty;
        }

        public void SetName(string name) => _name.SetValueWithoutNotify(name ?? string.Empty);

        /// <summary>Gives the name field the keyboard (SAVE opened).</summary>
        public void FocusName() => _name.Focus();

        /// <summary>Takes the keyboard back from the name field (<c>Esc</c> while typing).</summary>
        public void ReleaseName()
        {
            _name?.Blur();
            _textFocus = false;
        }

        void OnNameKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                SaveClicked?.Invoke();
                e.StopPropagation();
            }
            else if (e.keyCode == KeyCode.Escape)
            {
                _name.Blur();
            }
        }

        static Label Cell(string text, string column)
        {
            var label = new Label(text ?? string.Empty);
            label.AddToClassList("save-cell");
            label.AddToClassList(column);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }
    }
}

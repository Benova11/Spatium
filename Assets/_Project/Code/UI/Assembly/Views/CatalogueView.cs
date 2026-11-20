using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The parts catalogue (vehicle-assembly UX §3): search, diameter chips, "fits selection", sort, collapsible group headers
    /// and part cards. Cards and headers are built once and kept (pooled by part id / group); a refill re-orders the kept
    /// elements. Passive: the presenter supplies every text and raises nothing but the player's intents.
    /// </summary>
    public sealed class CatalogueView
    {
        readonly TextField _search;
        readonly VisualElement _chips;
        readonly ScrollView _list;
        readonly Button _fits, _sort;
        readonly List<Label> _chipLabels = new List<Label>();
        readonly Dictionary<string, Card> _cards = new Dictionary<string, Card>();
        readonly Dictionary<int, Header> _headers = new Dictionary<int, Header>();

        public CatalogueView(VisualElement root)
        {
            _search = UiFactory.Require<TextField>(root, "cat-search");
            _chips = UiFactory.Require<VisualElement>(root, "cat-chips");
            _list = UiFactory.Require<ScrollView>(root, "cat-list");
            _sort = UiFactory.Require<Button>(root, "cat-sort");
            _sort.clicked += () => SortClicked?.Invoke();
            _search.RegisterValueChangedCallback(e => SearchChanged?.Invoke(e.newValue));
            _fits = UiFactory.Button("chip fits-chip", "FITS SEL.", () => FitsClicked?.Invoke(), "Only parts that fit a free node of the selected part");
        }

        public event Action<string> SearchChanged;
        public event Action<int> DiameterClicked;
        public event Action FitsClicked;
        public event Action SortClicked;
        public event Action<int> GroupClicked;

        /// <summary>A card was clicked: pick the part (its id).</summary>
        public event Action<string> CardClicked;

        /// <summary>The pointer entered a card (its id) or left it (null).</summary>
        public event Action<string> CardHovered;

        /// <summary>True while the search field has the keyboard.</summary>
        public bool SearchHasFocus => _search.focusController?.focusedElement == _search;

        /// <summary>Gives the search field the keyboard (<c>Ctrl+F</c>).</summary>
        public void FocusSearch() => _search.Focus();

        /// <summary>Builds the diameter chips once (labels in order).</summary>
        public void BuildChips(IReadOnlyList<string> labels)
        {
            _chips.Clear();
            _chipLabels.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                Label chip = UiFactory.Label("chip diameter-chip", labels[i]);
                chip.RegisterCallback<ClickEvent>(_ => DiameterClicked?.Invoke(index));
                _chips.Add(chip);
                _chipLabels.Add(chip);
            }

            _chips.Add(_fits);
        }

        public void SetChip(int index, bool on) => _chipLabels[index].EnableInClassList("chip--on", on);

        public void SetFits(bool on) => _fits.EnableInClassList("chip--on", on);

        public void SetSortLabel(string label) => UiFactory.SetText(_sort, label);

        /// <summary>True when a card for <paramref name="partId"/> exists.</summary>
        public bool HasCard(string partId) => _cards.ContainsKey(partId);

        /// <summary>Creates the card of a part once: name, diameter badge, two figures.</summary>
        public void CreateCard(string partId, string name, string badge, string figureA, string figureB)
        {
            var card = new Card(partId, name, badge, figureA, figureB);
            card.Root.RegisterCallback<ClickEvent>(_ => CardClicked?.Invoke(partId));
            card.Root.RegisterCallback<PointerEnterEvent>(_ => CardHovered?.Invoke(partId));
            card.Root.RegisterCallback<PointerLeaveEvent>(_ => CardHovered?.Invoke(null));
            _cards[partId] = card;
        }

        /// <summary>Empties the list (its kept elements stay for reuse).</summary>
        public void BeginList() => _list.Clear();

        /// <summary>Appends group <paramref name="group"/>'s header.</summary>
        public void AddHeader(int group, string title, string count, bool collapsed)
        {
            if (!_headers.TryGetValue(group, out Header header))
            {
                header = new Header();
                header.Root.RegisterCallback<ClickEvent>(_ => GroupClicked?.Invoke(group));
                _headers[group] = header;
            }

            UiFactory.SetText(header.Title, (collapsed ? "+ " : "− ") + title);
            UiFactory.SetText(header.Count, count);
            _list.Add(header.Root);
        }

        /// <summary>Appends the kept card of <paramref name="partId"/>.</summary>
        public void AddCard(string partId)
        {
            if (_cards.TryGetValue(partId, out Card card))
            {
                _list.Add(card.Root);
            }
        }

        /// <summary>Marks the card being placed (UX §4.1: it keeps an accent outline while its ghost is held).</summary>
        public void SetHeld(string partId)
        {
            foreach (KeyValuePair<string, Card> pair in _cards)
            {
                pair.Value.Root.EnableInClassList("part-card--held", pair.Key == partId);
            }
        }

        /// <summary>The card's element (to anchor the hover card); null when none.</summary>
        public VisualElement CardElement(string partId) => partId != null && _cards.TryGetValue(partId, out Card card) ? card.Root : null;

        sealed class Header
        {
            public Header()
            {
                Root = UiFactory.Box("cat-group");
                Title = UiFactory.Label("t-label cat-group-title");
                Count = UiFactory.Label("t-mono-caption cat-group-count");
                Root.Add(Title);
                Root.Add(UiFactory.Box("spacer"));
                Root.Add(Count);
            }

            public VisualElement Root { get; }
            public Label Title { get; }
            public Label Count { get; }
        }

        sealed class Card
        {
            public Card(string partId, string name, string badge, string figureA, string figureB)
            {
                Root = UiFactory.Box("part-card");
                Root.name = "card-" + partId;
                VisualElement glyph = UiFactory.Box("part-card-glyph");
                Root.Add(glyph);
                VisualElement text = UiFactory.Box("part-card-text");
                VisualElement top = UiFactory.Box("row");
                top.Add(UiFactory.Label("part-card-name", name));
                top.Add(UiFactory.Box("spacer"));
                top.Add(UiFactory.Label("t-mono-caption badge", badge));
                text.Add(top);
                VisualElement figures = UiFactory.Box("row");
                figures.Add(UiFactory.Label("t-mono-caption part-card-figure", figureA));
                figures.Add(UiFactory.Label("t-mono-caption part-card-figure", figureB));
                text.Add(figures);
                Root.Add(text);
            }

            public VisualElement Root { get; }
        }
    }
}

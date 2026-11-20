using System;
using System.Collections.Generic;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the parts catalogue (vehicle-assembly UX §3): builds each card once (name, diameter badge, the two figures its
    /// kind shows), refills the list when the catalogue's revision changes, shows the hover card (the read-only part panel,
    /// tagged <c>CATALOGUE</c>) and outlines the card whose ghost is held. A click picks the part (<c>BeginPlace</c>).
    /// </summary>
    public sealed class CataloguePresenter : IFramePresenter, IDisposable
    {
        static readonly string[] SortLabels = { "A–Z", "MASS", "SIZE" };

        readonly AssemblyScreenView _view;
        readonly ICatalogueModel _catalogue;
        readonly ICatalogueCommands _commands;
        readonly AssemblyHall _hall;
        readonly IPartDetailsQuery _details;
        readonly AssemblyPanelContext _context;
        readonly FormattedValue _a = new FormattedValue();
        readonly FormattedValue _b = new FormattedValue();

        CatalogueView _list;
        int _revision = -1, _uiRevision = -1, _interactionRevision = -1;

        public CataloguePresenter(AssemblyScreenView view, ICatalogueModel catalogue, ICatalogueCommands commands, AssemblyHall hall,
            IPartDetailsQuery details, AssemblyPanelContext context)
        {
            _view = view;
            _catalogue = catalogue;
            _commands = commands;
            _hall = hall;
            _details = details;
            _context = context;
        }

        public void Present(float frameSeconds)
        {
            if (_list == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                Bind();
            }

            if (_catalogue.Revision != _revision)
            {
                _revision = _catalogue.Revision;
                Refill();
            }

            if (_context.Ui.Revision != _uiRevision)
            {
                _uiRevision = _context.Ui.Revision;
                ShowHoverCard(_context.Ui.HoveredCard);
            }

            if (_hall.Interaction.Revision != _interactionRevision)
            {
                _interactionRevision = _hall.Interaction.Revision;
                IAssemblyInteraction held = _hall.Interaction;
                _list.SetHeld(held.IsHolding && held.HeldInstanceId < 0 ? held.HeldPartId : null);
            }
        }

        public void Dispose()
        {
            if (_list == null)
            {
                return;
            }

            _list.SearchChanged -= _commands.SetSearch;
            _list.DiameterClicked -= _commands.ToggleDiameter;
            _list.FitsClicked -= _commands.ToggleFitsSelection;
            _list.SortClicked -= OnSort;
            _list.GroupClicked -= OnGroup;
            _list.CardClicked -= OnCard;
            _list.CardHovered -= _context.UiCommands.HoverCard;
        }

        void Bind()
        {
            _list = _view.Catalogue;
            var chips = new List<string>(_catalogue.StandardDiameters.Count);
            for (int i = 0; i < _catalogue.StandardDiameters.Count; i++)
            {
                _context.Format.Diameter(_catalogue.StandardDiameters[i], _a);
                chips.Add(_a.Text);
            }

            _list.BuildChips(chips);
            _list.SearchChanged += _commands.SetSearch;
            _list.DiameterClicked += _commands.ToggleDiameter;
            _list.FitsClicked += _commands.ToggleFitsSelection;
            _list.SortClicked += OnSort;
            _list.GroupClicked += OnGroup;
            _list.CardClicked += OnCard;
            _list.CardHovered += _context.UiCommands.HoverCard;
            _view.HoverCard.SetVisible(false);
        }

        void Refill()
        {
            for (int i = 0; i < _catalogue.StandardDiameters.Count; i++)
            {
                _list.SetChip(i, _catalogue.IsDiameterOn(i));
            }

            _list.SetFits(_catalogue.FitsSelection);
            _list.SetSortLabel(SortLabels[(int)_catalogue.Sort]);
            _list.BeginList();
            IReadOnlyList<CatalogueEntry> visible = _catalogue.Visible;
            int group = -1;
            for (int i = 0; i < visible.Count; i++)
            {
                CatalogueEntry entry = visible[i];
                if ((int)entry.Group != group)
                {
                    group = (int)entry.Group;
                    _list.AddHeader(group, AssemblyText.Group(entry.Group), _catalogue.CountIn(entry.Group).ToString(System.Globalization.CultureInfo.InvariantCulture),
                        _catalogue.IsCollapsed(entry.Group));
                }

                if (_catalogue.IsCollapsed(entry.Group))
                {
                    continue;
                }

                if (!_list.HasCard(entry.PartId))
                {
                    CreateCard(entry);
                }

                _list.AddCard(entry.PartId);
            }
        }

        void CreateCard(CatalogueEntry entry)
        {
            string badge = entry.IsRadial ? "RADIAL" : Badge(entry);
            string a, b;
            switch (entry.Kind)
            {
                case CatalogueCardKind.Engine:
                    _context.Format.Thrust(entry.VacuumThrust, _a);
                    _context.Format.Isp(entry.VacuumIsp, _b);
                    a = WithUnit(_a) + " vac";
                    b = WithUnit(_b) + " vac";
                    break;
                case CatalogueCardKind.Tank:
                    _context.Format.Mass(entry.WetMass, _a);
                    _context.Format.Mass(entry.DryMass, _b);
                    a = WithUnit(_a) + " wet";
                    b = WithUnit(_b) + " dry";
                    break;
                case CatalogueCardKind.Decoupler:
                    _context.Format.Mass(entry.DryMass, _a);
                    _context.Format.Thrust(entry.AxialLimit, _b);
                    a = WithUnit(_a);
                    b = WithUnit(_b) + " axial";
                    break;
                case CatalogueCardKind.Command:
                    _context.Format.Mass(entry.DryMass, _a);
                    a = WithUnit(_a);
                    b = entry.Seats + (entry.Seats == 1 ? " seat" : " seats");
                    break;
                default:
                    _context.Format.Mass(entry.WetMass, _a);
                    a = WithUnit(_a);
                    b = string.Empty;
                    break;
            }

            _list.CreateCard(entry.PartId, entry.Name, badge, a, b);
        }

        string Badge(CatalogueEntry entry)
        {
            if (entry.Diameters.Count == 0)
            {
                return string.Empty;
            }

            _context.Format.Diameter(entry.Diameters[0], _a);
            if (!entry.IsAdapter)
            {
                return WithUnit(_a);
            }

            _context.Format.Diameter(entry.Diameters[entry.Diameters.Count - 1], _b);
            return _a.Text + " → " + WithUnit(_b);
        }

        void ShowHoverCard(string partId)
        {
            if (partId == null || !_details.TryDescribe(partId, out PartDetails details))
            {
                _view.HoverCard.SetVisible(false);
                return;
            }

            _context.Filler.Fill(_view.HoverCard, details, false);
            _view.HoverCard.SetVisible(true);
            UnityEngine.UIElements.VisualElement card = _list.CardElement(partId);
            if (card != null)
            {
                // Beside the catalogue, level with the hovered card (clamped to the panel by USS max-height).
                float top = card.worldBound.yMin - _view.HoverCard.Root.parent.worldBound.yMin;
                _view.HoverCard.Root.style.top = System.Math.Max(48f, top);
            }
        }

        void OnCard(string partId)
        {
            _context.UiCommands.HoverCard(null);
            _hall.Commands.BeginPlace(partId);
        }

        void OnSort() => _commands.SetSort((CatalogueSort)(((int)_catalogue.Sort + 1) % SortLabels.Length));

        void OnGroup(int group) => _commands.ToggleGroup((CatalogueGroup)group);

        static string WithUnit(FormattedValue value) => value.Unit.Length == 0 ? value.Text : value.Text + " " + value.Unit;
    }
}

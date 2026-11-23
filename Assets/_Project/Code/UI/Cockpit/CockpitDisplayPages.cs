using System;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.UI.Formatting;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// One page of a cockpit display (a registered strategy, rules §7: a new page — the entry pages — is a new class in the page table,
    /// not a branch). It binds to its element in its display's document and refreshes while shown, through the HUD's formatter and
    /// components (return UX §11.2: wording and numbers identical to the HUD's).
    /// </summary>
    public interface ICockpitDisplayPage
    {
        DisplayPageId Id { get; }

        /// <summary>The page's element name in its display's document (the display is <see cref="DisplayPageRule.SlotOf"/>).</summary>
        string ElementName { get; }

        /// <summary>Binds to the page's element (called once its document has built).</summary>
        void Bind(VisualElement page);

        /// <summary>Refreshes the page (only while it is shown).</summary>
        void Present();
    }

    /// <summary>What the display pages read, as one dependency (rules §1).</summary>
    public sealed class CockpitDisplaySources
    {
        public CockpitDisplaySources(IFlightHudModel flight, IUnitFormatter format, IPlanningReadModel planning, IUniverseReader universe, IBodyCatalog bodies,
            ISystemsReadModel systems, SystemsLevelRules systemsRules)
        {
            Systems = systems;
            SystemsRules = systemsRules;
            Flight = flight;
            Format = format;
            Planning = planning;
            Universe = universe;
            Bodies = bodies;
        }

        public IFlightHudModel Flight { get; }
        public IUnitFormatter Format { get; }
        public IPlanningReadModel Planning { get; }
        public IUniverseReader Universe { get; }
        public IBodyCatalog Bodies { get; }

        /// <summary>The living vehicle (UX living-vehicle §9: the SYSTEMS page, the lamps, dark on a dead bus).</summary>
        public ISystemsReadModel Systems { get; }
        public SystemsLevelRules SystemsRules { get; }
    }

    /// <summary>The registered display pages, one table (written out in the cockpit installer).</summary>
    public sealed class CockpitDisplayPageTable : IDisplayPageSet
    {
        readonly ICockpitDisplayPage[] _pages;

        public CockpitDisplayPageTable(params ICockpitDisplayPage[] pages) : this(null, pages)
        {
        }

        /// <summary>The table with the living vehicle's read model (a dead bus darkens the displays, UX living-vehicle §9).</summary>
        public CockpitDisplayPageTable(ISystemsReadModel systems, params ICockpitDisplayPage[] pages)
        {
            Systems = systems;
            _pages = pages ?? throw new ArgumentNullException(nameof(pages));
        }

        public int Count => _pages.Length;

        public ISystemsReadModel Systems { get; }

        public ICockpitDisplayPage this[int index] => _pages[index];

        public bool Has(DisplayPageId page) => IndexOf(page) >= 0;

        public int IndexOf(DisplayPageId page)
        {
            for (int i = 0; i < _pages.Length; i++)
            {
                if (_pages[i].Id == page)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>A page's read-out: its value and unit labels and the formatter's state for them.</summary>
    sealed class Readout
    {
        readonly Label _value;
        readonly Label _unit;

        public Readout(VisualElement page, string value, string unit = null)
        {
            _value = page.Q<Label>(value) ?? throw new InvalidOperationException($"Cockpit display page has no label '{value}'.");
            _unit = unit != null ? page.Q<Label>(unit) ?? throw new InvalidOperationException($"Cockpit display page has no label '{unit}'.") : null;
        }

        /// <summary>Fresh on every bind, so a rebuilt document is filled again.</summary>
        public FormattedValue Field { get; } = new FormattedValue();

        public void Show(bool changed)
        {
            if (!changed)
            {
                return;
            }

            _value.text = Field.Text;
            if (_unit != null)
            {
                _unit.text = Field.Unit;
            }
        }

        public void SetText(string text)
        {
            if (!string.Equals(_value.text, text, StringComparison.Ordinal))
            {
                _value.text = text;
            }
        }
    }
}

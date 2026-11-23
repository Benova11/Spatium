using System;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Hud
{
    /// <summary>Every text of the SYSTEMS block and its hold-row chips, named once (the view's element table).</summary>
    public enum SystemsHudText
    {
        Pwr, Life, Rcs, Link,
        PwrValue, SourceValue, CabinValue, Pools1, Pools2, Rcs1, Rcs2, Comms1, Comms2,
        DeadBandChip,
    }

    /// <summary>The SYSTEMS block's styled regions (for state classes).</summary>
    public enum SystemsHudRegion
    {
        Block, FieldPwr, FieldLife, FieldRcs, FieldLink,
        RowPower, RowSource, RowCabin, RowPools, RowRcs, RowComms,
        DeadBandChip, NoPowerChip, HoldChips,
    }

    /// <summary>
    /// The SYSTEMS block on the flight HUD (UX living-vehicle §2) and its hold-row chips (§4: the dead-band chip, <c>NO POWER</c>), a passive view
    /// on the HUD's document: cached elements, setters, the header's and the chip's clicks. No decisions.
    /// </summary>
    public sealed class SystemsHudView : MonoBehaviour
    {
        static readonly string[] TextNames =
        {
            "sys-pwr", "sys-life", "sys-rcs", "sys-link",
            "sys-pwr-value", "sys-src-value", "sys-cabin-value", "sys-pools-1", "sys-pools-2", "sys-rcs-1", "sys-rcs-2", "sys-comms-1", "sys-comms-2",
            "db-chip",
        };

        static readonly string[] RegionNames =
        {
            "systems-block", "sys-f-pwr", "sys-f-life", "sys-f-rcs", "sys-f-link",
            "sys-row-pwr", "sys-row-src", "sys-row-cabin", "sys-row-pools", "sys-row-rcs", "sys-row-comms",
            "db-chip", "nopower-chip", "hold-chips",
        };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly VisualElement[] _regions = new VisualElement[RegionNames.Length];
        SocBarElement _bar;
        bool _bound;

        /// <summary>The block's header was clicked (expand / collapse, as F6).</summary>
        public event Action HeaderClicked;

        /// <summary>The dead-band chip was clicked (as Alt+B).</summary>
        public event Action DeadBandClicked;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null || root.Q("systems-block") == null)
            {
                return false;
            }

            for (int i = 0; i < TextNames.Length; i++)
            {
                _texts[i] = root.Q<Label>(TextNames[i]) ?? throw new InvalidOperationException($"FlightHud.uxml has no label '{TextNames[i]}'.");
            }

            for (int i = 0; i < RegionNames.Length; i++)
            {
                _regions[i] = root.Q(RegionNames[i]) ?? throw new InvalidOperationException($"FlightHud.uxml has no element '{RegionNames[i]}'.");
            }

            _bar = new SocBarElement { name = "sys-bar" };
            _bar.style.flexGrow = 1;
            root.Q("sys-bar-host").Add(_bar);
            root.Q("sys-header").RegisterCallback<ClickEvent>(_ => HeaderClicked?.Invoke());
            _regions[(int)SystemsHudRegion.DeadBandChip].RegisterCallback<ClickEvent>(_ => DeadBandClicked?.Invoke());
            _bound = true;
            return true;
        }

        public void SetText(SystemsHudText id, string text) => _texts[(int)id].text = text;

        public void SetRegionClass(SystemsHudRegion region, string className, bool on) => _regions[(int)region].EnableInClassList(className, on);

        /// <summary>The state-of-charge bar: fill and the floor and restart ticks (0..1).</summary>
        public void SetBar(float fill, float floor, float restart) => _bar.SetValues(fill, floor, restart);
    }
}

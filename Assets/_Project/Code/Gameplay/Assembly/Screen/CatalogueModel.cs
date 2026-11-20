using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="ICatalogueModel"/>
    /// <remarks>
    /// The cards are built once; filtering refills one reused list when a filter changes, and — with "fits selection" on — when
    /// the selection or the design changes (checked once per frame by revision). Fit is Core's: a part fits when
    /// <see cref="IAttachmentRules.TryFindOwnNode"/> finds one of its nodes for a free node of the selected part.
    /// </remarks>
    public sealed class CatalogueModel : ICatalogueModel, ICatalogueCommands, IFramePresenter
    {
        /// <summary>The standard stack diameters (UX §3 chips, and the 9 m launcher family), m.</summary>
        static readonly double[] Diameters = { 1.25, 2.5, 3.7, 5.2, 9.0 };

        /// <summary>A chip matches a node within this, m (the parts' as-modelled sizes, e.g. 3.93 m for the 3.7 m class; the standards are over 1 m apart).</summary>
        const double DiameterMatch = 0.25;
        const int GroupCount = (int)CatalogueGroup.Ground + 1;

        readonly ICatalogueEntryFactory _factory;
        readonly IAttachmentRules _rules;
        readonly IDesignLayout _layout;
        readonly IAssemblySelection _selection;

        readonly List<CatalogueEntry> _visible = new List<CatalogueEntry>();
        readonly bool[] _diameterOn = new bool[Diameters.Length];
        readonly bool[] _collapsed = new bool[GroupCount];
        readonly int[] _counts = new int[GroupCount];
        readonly System.Comparison<CatalogueEntry>[] _comparers;
        List<CatalogueEntry> _all;
        string _searchLower = string.Empty;
        int _selectionRevision = -1, _layoutRevision = -1;

        public CatalogueModel(ICatalogueEntryFactory factory, IAttachmentRules rules, IDesignLayout layout, IAssemblySelection selection)
        {
            _factory = factory;
            _rules = rules;
            _layout = layout;
            _selection = selection;
            _comparers = new System.Comparison<CatalogueEntry>[] { ByName, ByMass, ByDiameter };
        }

        public int Revision { get; private set; }

        public IReadOnlyList<CatalogueEntry> Visible
        {
            get
            {
                EnsureBuilt();
                return _visible;
            }
        }

        public IReadOnlyList<double> StandardDiameters => Diameters;

        public string Search { get; private set; } = string.Empty;

        public bool FitsSelection { get; private set; }

        public CatalogueSort Sort { get; private set; }

        public bool IsDiameterOn(int index) => index >= 0 && index < _diameterOn.Length && _diameterOn[index];

        public bool IsCollapsed(CatalogueGroup group) => _collapsed[(int)group];

        public int CountIn(CatalogueGroup group)
        {
            EnsureBuilt();
            return _counts[(int)group];
        }

        public bool TryGet(string partId, out CatalogueEntry entry)
        {
            EnsureBuilt();
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].PartId == partId)
                {
                    entry = _all[i];
                    return true;
                }
            }

            entry = null;
            return false;
        }

        public void SetSearch(string text)
        {
            text = text ?? string.Empty;
            if (text == Search)
            {
                return;
            }

            Search = text;
            _searchLower = text.Trim().ToLowerInvariant();
            Refilter();
        }

        public void ToggleDiameter(int index)
        {
            if (index >= 0 && index < _diameterOn.Length)
            {
                _diameterOn[index] = !_diameterOn[index];
                Refilter();
            }
        }

        public void ToggleFitsSelection()
        {
            FitsSelection = !FitsSelection;
            Refilter();
        }

        public void ToggleGroup(CatalogueGroup group)
        {
            _collapsed[(int)group] = !_collapsed[(int)group];
            Revision++;
        }

        public void SetSort(CatalogueSort sort)
        {
            if (sort != Sort)
            {
                Sort = sort;
                Refilter();
            }
        }

        public void Present(float frameSeconds)
        {
            if (FitsSelection && (_selection.Revision != _selectionRevision || _layout.Revision != _layoutRevision))
            {
                Refilter();
            }
        }

        void EnsureBuilt()
        {
            if (_all == null)
            {
                _all = _factory.Build();
                Refilter();
            }
        }

        void Refilter()
        {
            EnsureBuilt();
            _selectionRevision = _selection.Revision;
            _layoutRevision = _layout.Revision;
            _visible.Clear();
            for (int g = 0; g < GroupCount; g++)
            {
                _counts[g] = 0;
            }

            bool anyDiameter = false;
            for (int d = 0; d < _diameterOn.Length; d++)
            {
                anyDiameter |= _diameterOn[d];
            }

            int selected = _selection.Selected;
            for (int i = 0; i < _all.Count; i++)
            {
                CatalogueEntry entry = _all[i];
                if ((_searchLower.Length == 0 || entry.SearchText.Contains(_searchLower)) && (!anyDiameter || MatchesDiameter(entry))
                    && (!FitsSelection || Fits(entry.PartId, selected)))
                {
                    _visible.Add(entry);
                    _counts[(int)entry.Group]++;
                }
            }

            System.Comparison<CatalogueEntry> order = _comparers[(int)Sort];
            _visible.Sort((a, b) =>
            {
                int byGroup = a.Group.CompareTo(b.Group);
                return byGroup != 0 ? byGroup : order(a, b);
            });
            Revision++;
        }

        bool MatchesDiameter(CatalogueEntry entry)
        {
            for (int d = 0; d < Diameters.Length; d++)
            {
                if (!_diameterOn[d])
                {
                    continue;
                }

                for (int k = 0; k < entry.Diameters.Count; k++)
                {
                    if (System.Math.Abs(entry.Diameters[k] - Diameters[d]) < DiameterMatch)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>True when the part has a node that fits a free node of the selected part (no selection: everything fits).</summary>
        bool Fits(string partId, int selected)
        {
            DesignGeometry geometry = _layout.Geometry;
            if (selected < 0 || geometry == null)
            {
                return true;
            }

            for (int n = 0; n < geometry.Nodes.Count; n++)
            {
                DesignNode node = geometry.Nodes[n];
                if (node.InstanceId == selected && node.IsFree
                    && _rules.TryFindOwnNode(_layout.Design, partId, new AttachTarget(selected, node.NodeId), out _, out _))
                {
                    return true;
                }
            }

            return false;
        }

        static int ByName(CatalogueEntry a, CatalogueEntry b) => string.CompareOrdinal(a.Name, b.Name);

        static int ByMass(CatalogueEntry a, CatalogueEntry b) => a.WetMass.CompareTo(b.WetMass);

        static int ByDiameter(CatalogueEntry a, CatalogueEntry b) =>
            (a.Diameters.Count > 0 ? a.Diameters[0] : 0).CompareTo(b.Diameters.Count > 0 ? b.Diameters[0] : 0);
    }
}

using Spatium.Core.Flight;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The SYSTEMS block and its hold-row chips (UX living-vehicle §2, §4, §5.2): the collapsed line, the rows the pinning rule shows, each field
    /// and row in its grade's colour and shape, the state-of-charge bar, the dead-band chip and <c>NO POWER</c> with the hold chips greyed on a
    /// dead bus. Words from <see cref="SystemsText"/>; text set only on a new read, a pin change or a mode change. The header toggles as <c>F6</c>,
    /// the chip cycles as <c>Alt+B</c>.
    /// </summary>
    public sealed class SystemsBlockPresenter : IFramePresenter
    {
        static readonly SystemsRow[] Rows = { SystemsRow.Power, SystemsRow.Source, SystemsRow.Cabin, SystemsRow.Pools, SystemsRow.Rcs, SystemsRow.Comms };
        static readonly SystemsHudRegion[] RowRegions =
        {
            SystemsHudRegion.RowPower, SystemsHudRegion.RowSource, SystemsHudRegion.RowCabin, SystemsHudRegion.RowPools, SystemsHudRegion.RowRcs,
            SystemsHudRegion.RowComms,
        };

        readonly SystemsHudView _view;
        readonly ISystemsReadModel _model;
        readonly ISystemsPins _pins;
        readonly ISystemsControls _controls;
        readonly SystemsLevelRules _rules;
        readonly IFlightHudModel _hud;
        readonly SystemsText _text;
        readonly bool[] _rowShown = new bool[Rows.Length];
        readonly int[] _levels = new int[10];
        int _revision = -1, _pinRevision = -1;
        bool _initialised, _shown, _expanded, _forced, _quiet, _orbitMinimum, _noPower, _dbShown, _dbTight;

        public SystemsBlockPresenter(SystemsHudView view, ISystemsReadModel model, ISystemsPins pins, ISystemsControls controls, SystemsLevelRules rules,
            IFlightHudModel hud, IUnitFormatter format)
        {
            _view = view;
            _model = model;
            _pins = pins;
            _controls = controls;
            _rules = rules;
            _hud = hud;
            _text = new SystemsText(format, rules);
            for (int i = 0; i < _levels.Length; i++)
            {
                _levels[i] = -1;
            }
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_initialised)
            {
                _initialised = true;
                _view.HeaderClicked += _controls.ToggleExpanded;
                _view.DeadBandClicked += _controls.CycleDeadBand;
            }

            SystemsRegime regime = _model.Regime;
            bool shown = _model.HasVehicle && (_model.HasPower || _model.HasLife || _model.HasRcs) && regime != SystemsRegime.Lost && regime != SystemsRegime.None;
            Flag(ref _shown, shown, SystemsHudRegion.Block, "systems-block--none", !shown);
            if (!shown)
            {
                Chips(false);
                return;
            }

            Flag(ref _expanded, _pins.Expanded, SystemsHudRegion.Block, "systems-block--expanded", _pins.Expanded);
            Flag(ref _forced, _pins.Forced, SystemsHudRegion.Block, "systems-block--forced", _pins.Forced);
            bool modeChanged = _pins.OrbitMinimum != _orbitMinimum;
            _orbitMinimum = _pins.OrbitMinimum;
            if (_model.Revision == _revision && _pins.Revision == _pinRevision && !modeChanged)
            {
                return;
            }

            _revision = _model.Revision;
            _pinRevision = _pins.Revision;
            double age = System.Math.Max(0, _hud.SimTime - _model.ReadTime);
            Fields(age);
            RowsText(age);
            Chips(true);
        }

        void Fields(double age)
        {
            SystemsLevels levels = _model.Levels;
            Field(SystemsHudText.Pwr, SystemsHudRegion.FieldPwr, _text.PowerField(_model), levels.Power, 0);
            Field(SystemsHudText.Life, SystemsHudRegion.FieldLife, _text.LifeField(_model, age), Max(levels.Pools, levels.Cabin), 1);
            Field(SystemsHudText.Rcs, SystemsHudRegion.FieldRcs, _text.RcsField(_model), levels.Rcs, 2);
            Field(SystemsHudText.Link, SystemsHudRegion.FieldLink, _text.LinkField(_model, age), ReadoutLevel.None, 3);
            bool quiet = levels.Worst == ReadoutLevel.None && !_pins.Expanded;
            Flag(ref _quiet, quiet, SystemsHudRegion.Block, "systems-block--quiet", quiet);
        }

        void RowsText(double age)
        {
            SystemsLevels levels = _model.Levels;
            for (int i = 0; i < Rows.Length; i++)
            {
                bool shown = _pins.Shows(Rows[i]) && Has(Rows[i]);
                if (shown != _rowShown[i])
                {
                    _rowShown[i] = shown;
                    _view.SetRegionClass(RowRegions[i], "sys-row--none", !shown);
                }
            }

            if (_rowShown[0])
            {
                _view.SetText(SystemsHudText.PwrValue, _text.PowerRow(_model, age, _orbitMinimum));
                var p = _model.Power;
                _view.SetBar((float)p.StateOfCharge, (float)p.Floor, (float)p.Restart);
                Level(SystemsHudRegion.RowPower, levels.Power, 4);
            }

            if (_rowShown[1])
            {
                _view.SetText(SystemsHudText.SourceValue, _text.SourceRow(_model, age));
            }

            if (_rowShown[2])
            {
                _view.SetText(SystemsHudText.CabinValue, _text.CabinRow(_model));
                Level(SystemsHudRegion.RowCabin, levels.Cabin, 5);
            }

            if (_rowShown[3])
            {
                _view.SetText(SystemsHudText.Pools1, _text.PoolsRow(_model, age, 0));
                _view.SetText(SystemsHudText.Pools2, _text.PoolsRow(_model, age, 2));
                Level(SystemsHudRegion.RowPools, levels.Pools, 6);
            }

            if (_rowShown[4])
            {
                _view.SetText(SystemsHudText.Rcs1, _text.RcsRow(_model));
                _view.SetText(SystemsHudText.Rcs2, _text.SealedRow(_model));
                Level(SystemsHudRegion.RowRcs, levels.Rcs, 7);
            }

            if (_rowShown[5])
            {
                _view.SetText(SystemsHudText.Comms1, _text.CommsRow(_model, age));
                _view.SetText(SystemsHudText.Comms2, _text.CommsDetailRow(_model));
            }
        }

        /// <summary>The dead-band chip (§4) and, on a dead bus, <c>NO POWER</c> with the hold chips greyed (§5.2).</summary>
        void Chips(bool shown)
        {
            bool db = shown && _model.HasRcs && _model.Regime != SystemsRegime.Pad;
            Flag(ref _dbShown, db, SystemsHudRegion.DeadBandChip, "db-chip--none", !db);
            if (db)
            {
                var rcs = _model.Rcs;
                int kind = _rules.DeadBandClass(in rcs);
                _view.SetText(SystemsHudText.DeadBandChip, _text.DeadBandChip(in rcs, kind));
                Flag(ref _dbTight, kind < 0, SystemsHudRegion.DeadBandChip, "db-chip--caution", kind < 0);
            }

            bool noPower = shown && _model.HasPower && !_model.Power.Ground && !_model.Power.BusUp;
            if (noPower != _noPower)
            {
                _noPower = noPower;
                _view.SetRegionClass(SystemsHudRegion.NoPowerChip, "nopower-chip--none", !noPower);
                _view.SetRegionClass(SystemsHudRegion.HoldChips, "hold-chips--nopower", noPower);
            }
        }

        bool Has(SystemsRow row)
        {
            switch (row)
            {
                case SystemsRow.Power:
                case SystemsRow.Source: return _model.HasPower;
                case SystemsRow.Cabin:
                case SystemsRow.Pools: return _model.HasLife && _model.Life.Crew > 0;
                case SystemsRow.Rcs: return _model.HasRcs;
                default: return _model.HasComms;
            }
        }

        void Field(SystemsHudText text, SystemsHudRegion region, string words, ReadoutLevel level, int slot)
        {
            _view.SetText(text, words);
            _view.SetRegionClass(region, "sys-field--none", words.Length == 0);
            Level(region, level, slot);
        }

        void Level(SystemsHudRegion region, ReadoutLevel level, int slot)
        {
            if (_levels[slot] == (int)level)
            {
                return;
            }

            _levels[slot] = (int)level;
            _view.SetRegionClass(region, "sys--caution", level == ReadoutLevel.Caution);
            _view.SetRegionClass(region, "sys--warning", level == ReadoutLevel.Warning);
        }

        void Flag(ref bool last, bool value, SystemsHudRegion region, string className, bool on)
        {
            if (last == value && _initialisedFlags)
            {
                return;
            }

            last = value;
            _view.SetRegionClass(region, className, on);
        }

        bool _initialisedFlags => _revision >= 0;

        static ReadoutLevel Max(ReadoutLevel a, ReadoutLevel b) => a > b ? a : b;
    }
}

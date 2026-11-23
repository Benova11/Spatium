using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using Spatium.UI.Elements;
using Spatium.UI.Hud;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// The left display's ENTRY page (return UX §11.2 "in PREP/entry: corridor gauge, RNG, XR"): γ at the interface on the HUD's corridor
    /// gauge (one component, one formatter: <see cref="CorridorGaugeText"/>), the verdict, RNG and XR — the entry column's numbers.
    /// </summary>
    public sealed class EntryCorridorDisplayPage : ICockpitDisplayPage
    {
        readonly IEntryHudModel _entry;
        readonly CorridorGaugeText _gauge;
        readonly EntryText _text;
        Readout _verdict, _gamma, _range, _crossrange;
        CorridorGaugeElement _corridor;

        public EntryCorridorDisplayPage(CockpitDisplaySources sources, IEntryHudModel entry)
        {
            _entry = entry;
            _gauge = new CorridorGaugeText(sources.Format);
            _text = new EntryText(sources.Format);
        }

        public DisplayPageId Id => DisplayPageId.EntryCorridor;

        public string ElementName => "page-entry-corridor";

        public void Bind(VisualElement page)
        {
            _verdict = new Readout(page, "entry-verdict");
            _gamma = new Readout(page, "entry-gamma");
            _range = new Readout(page, "entry-rng");
            _crossrange = new Readout(page, "entry-xr");
            _corridor = new CorridorGaugeElement { name = "entry-corridor" };
            VisualElement host = page.Q("entry-corridor-host");
            host.Clear();
            host.Add(_corridor);
        }

        public void Present()
        {
            var p = _entry.Prediction;
            bool predicted = p.HasEntry;
            _verdict.SetText(predicted ? CorridorGaugeText.Verdict(p.Fit) : "—");
            if (_gauge.Update(predicted ? p.FlightPathAngle : _entry.FlightPathAngle, predicted ? p.Fit : Spatium.Core.Planning.EntryCorridorFit.None,
                    _entry.Corridor, double.NaN, out CorridorGaugeState state))
            {
                _corridor.SetState(in state);
            }

            _gamma.SetText(_gauge.ValueWithUnit);
            _range.SetText(_text.Range(_entry.RangeToGo));
            _crossrange.SetText(_text.Crossrange(_entry.Guidance.Crossrange));
        }
    }

    /// <summary>
    /// The centre display's ENTRY page (return UX §11.2 "in entry: the bank indicator"): the HUD's bank indicator — bank now, the command on
    /// the rim, the reversal cue — and its label.
    /// </summary>
    public sealed class EntryBankDisplayPage : ICockpitDisplayPage
    {
        readonly IEntryHudModel _entry;
        readonly IFlightHudModel _flight;
        readonly ProgramChipText _chip = new ProgramChipText();
        Readout _mode, _label;
        BankIndicatorElement _bank;

        public EntryBankDisplayPage(CockpitDisplaySources sources, IEntryHudModel entry)
        {
            _entry = entry;
            _flight = sources.Flight;
        }

        public DisplayPageId Id => DisplayPageId.EntryBank;

        public string ElementName => "page-entry-bank";

        public void Bind(VisualElement page)
        {
            _mode = new Readout(page, "entry-bank-mode");
            _label = new Readout(page, "entry-bank-label");
            _bank = new BankIndicatorElement { name = "bank-indicator" };
            _bank.AddToClassList("bank-indicator");
            VisualElement host = page.Q("entry-bank-host");
            host.Clear();
            host.Add(_bank);
        }

        public void Present()
        {
            const double Deg = MathD.RadiansToDegrees;
            Spatium.Core.Flight.ProgramStatus program = _flight.Program;
            _mode.SetText(_chip.For(in program, _flight.ProgramSelection));
            _bank.SetBank((float)(_entry.Bank * Deg), (float)(_entry.BankCommand * Deg), _entry.Guidance.ReversalDue);
            _label.SetText(EntryText.BankLabel(_entry.Bank, _entry.BankCommand, _entry.Guidance.Reversals));
        }
    }

    /// <summary>
    /// The right display's ENTRY page (return UX §11.2 "in entry: G, HEAT, SHIELD, BOND, CHUTES"): the entry column's read-outs through its
    /// text family, the G meter with the crew limit and the flight's peak.
    /// </summary>
    public sealed class EntryTelemetryDisplayPage : ICockpitDisplayPage
    {
        const double GFullScale = 15.0 * PhysicalConstants.StandardGravity;

        readonly IEntryHudModel _entry;
        readonly EntryText _text;
        Readout _g, _peak, _heat, _shield, _bond, _chutes;
        PeakMeterElement _meter;

        public EntryTelemetryDisplayPage(CockpitDisplaySources sources, IEntryHudModel entry)
        {
            _entry = entry;
            _text = new EntryText(sources.Format);
        }

        public DisplayPageId Id => DisplayPageId.EntryTelemetry;

        public string ElementName => "page-entry-telemetry";

        public void Bind(VisualElement page)
        {
            _g = new Readout(page, "entry-g");
            _peak = new Readout(page, "entry-g-peak");
            _heat = new Readout(page, "entry-heat");
            _shield = new Readout(page, "entry-shield");
            _bond = new Readout(page, "entry-bond");
            _chutes = new Readout(page, "entry-chutes");
            _meter = new PeakMeterElement { name = "entry-g-meter" };
            VisualElement host = page.Q("entry-g-host");
            host.Clear();
            host.Add(_meter);
        }

        public void Present()
        {
            double limit = _entry.CrewLimit;
            _meter.SetValues(Fraction(_entry.Acceleration), double.IsInfinity(limit) ? float.NaN : Fraction(limit), Fraction(_entry.PeakAcceleration));
            _meter.EnableInClassList("meter--caution", _entry.AccelerationLevel == ReadoutLevel.Caution);
            _meter.EnableInClassList("meter--warning", _entry.AccelerationLevel == ReadoutLevel.Warning);
            _g.SetText(EntryText.G(_entry.Acceleration));
            _peak.SetText(EntryText.GPeak(_entry.PeakAcceleration, limit));
            _heat.SetText(_text.Heat(_entry.HeatFlux));
            _shield.SetText(EntryText.Shield(_entry.HasShield, _entry.Ablator, _entry.AblatorInitial));
            _bond.SetText(EntryText.Bond(_entry.BondTemperature, _entry.BondLimit));
            int key = _entry.ChutesArmed ? 1 : 0;
            for (int i = 0; i < _entry.Chutes.Count; i++)
            {
                key = key * 8 + (int)_entry.Chutes[i].State + 1;
            }

            if (key != _chutesKey)
            {
                // Rebuilt only when the switch or a set's state changes.
                _chutesKey = key;
                _chutes.SetText(Chutes());
            }
        }

        int _chutesKey = -1;

        /// <summary><c>ARMED · DROGUE DEPLOYED · MAIN packed</c>: the switch and each set's state word.</summary>
        string Chutes()
        {
            string text = EntryText.Armed(_entry.ChutesArmed);
            for (int i = 0; i < _entry.Chutes.Count; i++)
            {
                ParachuteSetReadout set = _entry.Chutes[i];
                text += " · " + set.Name.ToUpperInvariant() + " " + Word(set.State);
            }

            return text;
        }

        static string Word(ParachuteCanopyState state) => state switch
        {
            ParachuteCanopyState.Packed => "packed",
            ParachuteCanopyState.Reefed => "REEFED",
            ParachuteCanopyState.Full => "OPEN",
            ParachuteCanopyState.Torn => "TORN",
            _ => "CUT",
        };

        static float Fraction(double acceleration) => double.IsNaN(acceleration) ? float.NaN : (float)(acceleration / GFullScale);
    }
}

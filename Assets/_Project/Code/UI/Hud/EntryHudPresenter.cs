using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Drives <see cref="EntryHudView"/> from <see cref="IEntryHudModel"/> (UX return-and-entry §9–§10): the column by
    /// <see cref="HudColumnTable"/>, γ and the corridor gauge before capture, the G meter with the crew limit and peak, HEAT / SHIELD / BOND
    /// graded by the model, RNG/XR/PRED, the CHUTES rows with the pilot's pending confirmation, the splash line, the bank indicator in the
    /// ADI's place from capture to drogue, and the ENTRY hold chip. Meters every frame; text rows at most ten times a second and only when
    /// their text changed. Every decision is the model's.
    /// </summary>
    public sealed class EntryHudPresenter : IFramePresenter
    {
        const float TextInterval = 0.1f;
        static readonly string[] LevelClasses = { "entry-value--caution", "entry-value--warning" };

        readonly EntryHudView _view;
        readonly FlightHudView _hudView;
        readonly IEntryHudModel _entry;
        readonly IFlightHudModel _hud;
        readonly IEntryPilotState _controls;
        readonly HudSettings _settings;
        readonly EntryText _text;
        readonly CorridorGaugeText _corridorText;
        readonly string[] _shown = new string[System.Enum.GetValues(typeof(EntryHudText)).Length];
        readonly int[] _chuteRows = { (int)EntryHudText.Chute0, (int)EntryHudText.Chute1, (int)EntryHudText.Chute2 };
        float _sinceText = float.PositiveInfinity;
        bool _lastPrep, _lastBlock, _lastCorridor, _lastBank, _lastConfirm, _lastSplash, _lastEntryChip = true;
        int _lastG = -1;

        public EntryHudPresenter(EntryHudView view, FlightHudView hudView, IEntryHudModel entry, IFlightHudModel hud, IEntryPilotState controls,
            IUnitFormatter format, HudSettings settings)
        {
            _settings = settings;
            _view = view;
            _hudView = hudView;
            _entry = entry;
            _hud = hud;
            _controls = controls;
            _text = new EntryText(format);
            _corridorText = new CorridorGaugeText(format);
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            bool block = _hud.HasVehicle && !_hud.VehicleLost && HudColumnTable.ShowsEntry(_entry.Column);
            if (Changed(ref _lastBlock, block))
            {
                _view.SetRegionClass(EntryHudRegion.Block, "entry-block--none", !block);
            }

            PresentEntryChip();
            PresentBank(block);
            if (!block)
            {
                PresentSplash(false);
                return;
            }

            PresentMeters();
            _sinceText += frameSeconds;
            if (_sinceText >= TextInterval)
            {
                _sinceText = 0f;
                PresentRows();
                PresentPrep();
                PresentChutes();
                PresentSplash(true);
            }
        }

        void PresentMeters()
        {
            double limit = _entry.CrewLimit;
            _view.SetG(Fraction(_entry.Acceleration), double.IsInfinity(limit) ? float.NaN : Fraction(limit), Fraction(_entry.PeakAcceleration));
            int level = (int)_entry.AccelerationLevel;
            if (level != _lastG)
            {
                _lastG = level;
                _view.SetGClass("meter--caution", _entry.AccelerationLevel == ReadoutLevel.Caution);
                _view.SetGClass("meter--warning", _entry.AccelerationLevel == ReadoutLevel.Warning);
                Grade(EntryHudText.G, _entry.AccelerationLevel);
            }

            bool corridor = _entry.CorridorShown;
            if (Changed(ref _lastCorridor, corridor))
            {
                _view.SetRegionClass(EntryHudRegion.Corridor, "entry-corridor--none", !corridor);
            }

            if (corridor && _corridorText.Update(_entry.Prediction.FlightPathAngle, _entry.Prediction.Fit, _entry.Corridor, double.NaN,
                    out CorridorGaugeState state))
            {
                _view.SetCorridor(in state);
            }
        }

        long _rowsKey = long.MinValue, _gammaKey = long.MinValue;

        static long Q(double value, double scale) => double.IsNaN(value) || double.IsInfinity(value) ? 0x5A5A : (long)System.Math.Round(value * scale);

        static float Fraction(double acceleration) => double.IsNaN(acceleration) ? float.NaN : (float)(acceleration / EntryText.GFullScale);

        void PresentRows()
        {
            // γ first, outside the key (gate S1: in PREP it reads the entry prediction's γ at EI, the gauge's own value — never a dash
            // beside a gauge that shows a number); Show itself skips an unchanged string.
            // S6 T6 (gate S1 leftover): also before the air, on rails in PREP (γ now unknown, no gauge yet) — the prediction's γ at EI, not a dash.
            bool corridor = _entry.CorridorShown || double.IsNaN(_entry.FlightPathAngle) && _entry.Prediction.HasEntry;
            double gamma = corridor ? _entry.Prediction.FlightPathAngle : _entry.FlightPathAngle;
            long gammaKey = Q(gamma * MathD.RadiansToDegrees, 100) ^ (corridor ? 1L << 40 : 0) ^ (long)_entry.Prediction.Fit << 44;
            if (gammaKey != _gammaKey)
            {
                // Rebuilt only when the shown γ (0.01°), the corridor or its verdict moves (no strings per frame).
                _gammaKey = gammaKey;
                Show(EntryHudText.Gamma, _text.Gamma(gamma));
                Show(EntryHudText.GammaTag, corridor ? "at EI · " + CorridorGaugeText.Verdict(_entry.Prediction.Fit) : string.Empty);
            }

            // The rows' inputs at display precision: nothing is rebuilt while none moves (S5 review: no strings per tick for nothing).
            const double G0 = Spatium.Core.Math.PhysicalConstants.StandardGravity, Deg = MathD.RadiansToDegrees;
            long key = Q(_entry.FlightPathAngle * Deg, 100) ^ Q(_entry.Prediction.FlightPathAngle * Deg, 100) << 7 ^ Q(_entry.Acceleration / G0, 10) << 14
                       ^ Q(_entry.PeakAcceleration / G0, 10) << 21 ^ Q(_entry.HeatFlux, 1e-4) << 28 ^ Q(_entry.Ablator, 1) << 35 ^ Q(_entry.BondTemperature, 1) << 42
                       ^ Q(_entry.RangeToGo, 1e-2) << 49 ^ Q(_entry.Guidance.Crossrange, 1e-2) << 3 ^ Q(_entry.Guidance.PredictedMiss, 1e-2) << 11
                       ^ (int)_entry.Prediction.Fit << 59 ^ (_entry.CorridorShown ? 1L << 62 : 0) ^ (int)_entry.HeatLevel << 17 ^ (int)_entry.BondLevel << 25;
            if (key == _rowsKey)
            {
                return;
            }

            _rowsKey = key;
            Show(EntryHudText.G, EntryText.G(_entry.Acceleration));
            Show(EntryHudText.GPeak, EntryText.GPeak(_entry.PeakAcceleration, _entry.CrewLimit));
            Show(EntryHudText.Heat, _text.Heat(_entry.HeatFlux));
            Grade(EntryHudText.Heat, _entry.HeatLevel);
            Show(EntryHudText.Shield, EntryText.Shield(_entry.HasShield, _entry.Ablator, _entry.AblatorInitial));
            Grade(EntryHudText.Shield, _entry.ShieldLevel);
            Show(EntryHudText.Bond, EntryText.Bond(_entry.BondTemperature, _entry.BondLimit));
            Grade(EntryHudText.Bond, _entry.BondLevel);
            Show(EntryHudText.Range, _text.Range(_entry.RangeToGo));
            Show(EntryHudText.Crossrange, _text.Crossrange(_entry.Guidance.Crossrange));
            Show(EntryHudText.Miss, _text.Miss(_entry.Guidance.PredictedMiss));
        }

        /// <summary>The PREP checklist while EI is under the prep window (UX §8.1).</summary>
        void PresentPrep()
        {
            EntryPrepList prep = _entry.Prep;
            if (Changed(ref _lastPrep, prep.Shown))
            {
                _view.SetRegionClass(EntryHudRegion.Prep, "entry-chute--none", !prep.Shown);
            }

            if (prep.Shown)
            {
                Show(EntryHudText.Prep, EntryText.PrepList(in prep));
            }
        }

        void PresentChutes()
        {
            Show(EntryHudText.Armed, EntryText.Armed(_entry.ChutesArmed));
            _view.SetTextClass(EntryHudText.Armed, "entry-armed--armed", _entry.ChutesArmed);
            for (int i = 0; i < _chuteRows.Length; i++)
            {
                var id = (EntryHudText)_chuteRows[i];
                bool row = i < _entry.Chutes.Count;
                _view.SetTextClass(id, "entry-chute--none", !row);
                if (!row)
                {
                    continue;
                }

                ParachuteSetReadout set = _entry.Chutes[i];
                Show(id, _text.ChuteRow(in set, _hud.DynamicPressure, _hud.Mach, _entry.ChutesArmed, _settings.ChuteTimeShownSeconds));
                _view.SetTextClass(id, "entry-chute--torn", set.State == ParachuteCanopyState.Torn);
                _view.SetTextClass(id, "entry-chute--safe", set.State == ParachuteCanopyState.Packed && set.InsideEnvelope);
                _view.SetTextClass(id, "entry-chute--quiet", EntryText.ChuteRowQuiet(in set));
            }

            bool confirm = _controls.ChuteConfirmPending;
            if (Changed(ref _lastConfirm, confirm))
            {
                _view.SetRegionClass(EntryHudRegion.Confirm, "entry-chute--none", !confirm);
            }

            if (confirm)
            {
                ParachuteSetReadout set = _controls.ChuteConfirmSet;
                Show(EntryHudText.Confirm, _text.Confirm(in set, _hud.DynamicPressure, _hud.Mach));
            }
        }

        /// <summary>The speed block's line once down (SPLASHDOWN with the sink rate).</summary>
        void PresentSplash(bool block)
        {
            bool splash = block && _entry.Down && _entry.Splash != null;
            if (Changed(ref _lastSplash, splash))
            {
                _view.SetRegionClass(EntryHudRegion.Splash, "splash-line--none", !splash);
            }

            if (splash)
            {
                Show(EntryHudText.Splash, _text.Down(_entry.Splash));
            }
        }

        void PresentBank(bool block)
        {
            bool bank = block && _entry.BankIndicatorShown;
            if (Changed(ref _lastBank, bank))
            {
                _view.SetBankShown(bank);
                _view.SetRegionClass(EntryHudRegion.BankLabel, "bank-label--none", !bank);
            }

            if (!bank)
            {
                return;
            }

            const double Deg = MathD.RadiansToDegrees;
            _view.SetBank((float)(_entry.Bank * Deg), (float)(_entry.BankCommand * Deg), _entry.Guidance.ReversalDue);
            if (_sinceText == 0f)
            {
                Show(EntryHudText.BankLabel, EntryText.BankLabel(_entry.Bank, _entry.BankCommand, _entry.Guidance, _entry.CrewLimit));
            }
        }

        /// <summary>The ENTRY hold chip (§9.3): with a heat shield aboard in the entry column, or while it is the held mode.</summary>
        void PresentEntryChip()
        {
            if (_hudView.HoldChipCount <= HoldTable.EntryChip)
            {
                return;
            }

            bool shown = _entry.EntryChip;
            if (Changed(ref _lastEntryChip, shown))
            {
                _hudView.SetChipClass(HoldTable.EntryChip, "chip--hidden", !shown);
            }
        }

        void Grade(EntryHudText id, ReadoutLevel level)
        {
            _view.SetTextClass(id, LevelClasses[0], level == ReadoutLevel.Caution);
            _view.SetTextClass(id, LevelClasses[1], level == ReadoutLevel.Warning);
        }

        void Show(EntryHudText id, string text)
        {
            if (!string.Equals(_shown[(int)id], text, System.StringComparison.Ordinal))
            {
                _shown[(int)id] = text;
                _view.SetText(id, text);
            }
        }

        static bool Changed(ref bool last, bool now)
        {
            if (last == now)
            {
                return false;
            }

            last = now;
            return true;
        }
    }
}

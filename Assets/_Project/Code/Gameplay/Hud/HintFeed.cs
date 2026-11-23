using Spatium.Core.Recovery;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The way home's teaching moments (UX return-and-entry §14), each worded by the UI's hint table.</summary>
    public enum HintKind
    {
        None,
        FirstLanded,
        FirstReturnNode,
        FirstCorridorGauge,
        FirstReturnCoast,
        EntryPrep,
        Capture,
        SkipCue,
        DrogueSafe,
    }

    /// <summary>The hint line's read model: the hint shown now (none when <see cref="HintKind.None"/>) and the numbers it quotes (Core's).</summary>
    public interface IHintFeed
    {
        HintKind Current { get; }

        /// <summary>A number the hint quotes (the corridor's target γ, rad; the drogues' Mach limit), NaN when none.</summary>
        double Value { get; }

        /// <summary>A second number (the drogues' q limit, Pa).</summary>
        double Value2 { get; }
    }

    /// <summary>
    /// The minimal hint system (UX return-and-entry §14, planning UX §10 format): each trigger once per session (in memory until saves carry it,
    /// M6), the newest shown for a while; <c>F1</c> dismisses it or recalls the last. Triggers read the entry, landing and return-plan read
    /// models — one table, in the order of the spec.
    /// </summary>
    public sealed class HintFeed : IHintFeed, IFramePresenter
    {
        readonly IEntryHudModel _entry;
        readonly ILandingHudModel _landing;
        readonly IReturnPlanModel _return;
        readonly IFlightInput _input;
        readonly HudSettings _settings;
        readonly bool[] _given = new bool[System.Enum.GetValues(typeof(HintKind)).Length];
        HintKind _last;
        double _lastValue = double.NaN, _lastValue2 = double.NaN;
        float _left;

        public HintFeed(IEntryHudModel entry, ILandingHudModel landing, IReturnPlanModel returnPlan, IFlightInput input, HudSettings settings)
        {
            _settings = settings;
            _entry = entry;
            _landing = landing;
            _return = returnPlan;
            _input = input;
        }

        public HintKind Current { get; private set; }
        public double Value { get; private set; } = double.NaN;
        public double Value2 { get; private set; } = double.NaN;

        public void Present(float frameSeconds)
        {
            Trigger(HintKind.FirstLanded, _landing.HasStay && _landing.StayParentName.Length > 0, double.NaN, double.NaN);
            Trigger(HintKind.FirstReturnNode, _return.NodeEntry.HasEntry && !_entry.Down, double.NaN, double.NaN);
            Trigger(HintKind.FirstCorridorGauge, _entry.CorridorShown || _return.NodeEntry.HasEntry,
                _entry.CorridorShown ? _entry.Corridor.Target : _return.CorridorOf(_return.NodeEntry).Target, double.NaN);
            Trigger(HintKind.FirstReturnCoast, _entry.Prediction.HasEntry && _entry.TimeToInterface > _settings.ReturnCoastHintAhead, _entry.Corridor.Target, double.NaN);
            Trigger(HintKind.EntryPrep, _entry.Prep.Shown, double.NaN, double.NaN);
            Trigger(HintKind.Capture, _entry.BankIndicatorShown, double.NaN, double.NaN);
            Trigger(HintKind.SkipCue, _entry.Guidance.SkipPredicted, double.NaN, double.NaN);
            // The drogues: the first of several sets (Core's order); a single set is the mains.
            bool drogue = _entry.Chutes.Count > 1 && _entry.Chutes[0].State == Spatium.Core.Vehicles.ParachuteCanopyState.Packed && _entry.Chutes[0].InsideEnvelope;
            ParachuteSetReadout first = drogue ? _entry.Chutes[0] : default;
            Trigger(HintKind.DrogueSafe, drogue, drogue ? first.Limits.MaxMach : double.NaN, drogue ? first.Limits.MaxDynamicPressure : double.NaN);

            _left -= frameSeconds;
            if (_input.Read().Hint)
            {
                // F1: dismiss the hint up, or recall the last one.
                bool showing = Current != HintKind.None;
                Show(showing ? HintKind.None : _last, _lastValue, _lastValue2);
            }
            else if (_left <= 0f && Current != HintKind.None)
            {
                Show(HintKind.None, double.NaN, double.NaN);
            }
        }

        void Trigger(HintKind kind, bool now, double value, double value2)
        {
            if (!now || _given[(int)kind])
            {
                return;
            }

            _given[(int)kind] = true;
            _last = kind;
            _lastValue = value;
            _lastValue2 = value2;
            Show(kind, value, value2);
        }

        void Show(HintKind kind, double value, double value2)
        {
            Current = kind;
            Value = value;
            Value2 = value2;
            _left = _settings.HintSeconds;
        }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The line under the warp ladder (split from <see cref="PlanningHudPresenter"/>, S6 T6): for a few seconds after a resource warp stop its
    /// reason, in the stop's level (UX living-vehicle §7 <c>warp stopped - battery empty in 1h 00m</c>); else the <c>next:</c> line (UX gate B3) with
    /// the systems events (<c>next: eclipse (Moon) in 12m</c>) and, when the next resource stop is not the line's own event, its clause
    /// (<c>· stop: battery empty in 1h 12m</c>); over 60 characters the first clause drops (§3). Text rebuilt only when a shown value changes,
    /// and then as one string: the clauses' words are kept from when their event changed, the countdowns appended in a reused buffer.
    /// </summary>
    public sealed class NextEventLinePresenter : IFramePresenter
    {
        const int MaxLength = 60;
        static readonly string[] LevelClasses = { "warp-next--advisory", "warp-next--caution", "warp-next--warning" };

        readonly PlanningHudView _view;
        readonly IPlanningReadModel _planning;
        readonly INextEventLine _nextEvent;
        readonly ISystemsReadModel _systems;
        readonly IWarpStopReason _stopReason;
        readonly IBodyCatalog _bodies;
        readonly SystemsStopText _stopText;
        readonly FormattedValue _nextIn = new FormattedValue(), _nextAt = new FormattedValue(), _stopIn = new FormattedValue();
        NextEventTail _lastTail = (NextEventTail)(-1);
        readonly System.Text.StringBuilder _compose = new System.Text.StringBuilder(96);
        string _lead = string.Empty, _stopLead;
        NextEventLineKind _lastKind = (NextEventLineKind)(-1);
        int _lastNode = -1, _lastReasonSerial = -1, _lastLevel = -2;
        BodyId _lastBody;
        bool _lastShown, _lastHasStop, _lastReason;
        double _lastStopTime = double.NaN;

        public NextEventLinePresenter(PlanningHudView view, IPlanningReadModel planning, PlanningHudModels models, ISystemsReadModel systems,
            IWarpStopReason stopReason, IBodyCatalog bodies, IUnitFormatter format)
        {
            _view = view;
            _planning = planning;
            _nextEvent = models.NextEvent;
            _systems = systems;
            _stopReason = stopReason;
            _bodies = bodies;
            _stopText = new SystemsStopText(format);
            _format = format;
        }

        readonly IUnitFormatter _format;

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (_stopReason.Active)
            {
                PresentReason();
                return;
            }

            if (_lastReason)
            {
                _lastReason = false;
                _lastKind = (NextEventLineKind)(-1);
                Level(-1);
            }

            PresentNext();
        }

        void PresentReason()
        {
            Shown(true);
            if (_lastReason && _stopReason.Serial == _lastReasonSerial)
            {
                return;
            }

            _lastReason = true;
            _lastReasonSerial = _stopReason.Serial;
            VehicleSystemEvent reason = _stopReason.Reason;
            _view.SetText(PlanningHudText.WarpNext, AlertText.LevelWord(_stopReason.Level) + "  " + _stopText.Stopped(in reason, _systems.PartLabel(reason.Part)));
            Level((int)_stopReason.Level);
        }

        void PresentNext()
        {
            NextEventLine line = _nextEvent.Line;
            // Landed (C1) the stop clause alone is the line.
            bool shown = line.Kind != NextEventLineKind.None || line.HasStop;
            Shown(shown);
            if (!shown)
            {
                return;
            }

            NextEvent next = line.Source;
            int node = (line.Kind == NextEventLineKind.Node || line.Kind == NextEventLineKind.EngageBy) && _planning.TryGetNode(next.NodeId, out PlanningNodeReadout readout)
                ? readout.Index + 1
                : 0;
            BodyId body = line.Body.IsNone ? next.Body : line.Body;
            // C2: a time when the simulation has one, else the altitude the event comes at, else the event alone.
            NextEventTail tail = line.Kind == NextEventLineKind.None ? NextEventTail.None
                : line.HasAltitude ? NextEventTail.At
                : double.IsNaN(line.TimeLeft) ? NextEventTail.None
                : NextEventTail.In;
            bool changed = tail == NextEventTail.In ? _format.TimeTo(line.TimeLeft, _nextIn)
                : tail == NextEventTail.At && _format.EntryDistance(line.Altitude, _nextAt);
            double stopTime = line.HasStop ? line.Stop.Time : double.NaN;
            if (line.HasStop)
            {
                changed |= _format.TimeToShort(SystemsStopText.TimeToConsequence(line.Stop, _planning.Now), _stopIn);
            }

            bool eventChanged = line.Kind != _lastKind || node != _lastNode || body != _lastBody || tail != _lastTail;
            bool stopChanged = line.HasStop != _lastHasStop || !(stopTime == _lastStopTime || (double.IsNaN(stopTime) && double.IsNaN(_lastStopTime)));
            if (!changed && !eventChanged && !stopChanged)
            {
                return;
            }

            _lastKind = line.Kind;
            _lastNode = node;
            _lastBody = body;
            _lastTail = tail;
            _lastHasStop = line.HasStop;
            _lastStopTime = stopTime;
            if (eventChanged)
            {
                _lead = PlanningText.NextEventLead(line.Kind, BodyName(body), node, tail);
            }

            if (stopChanged)
            {
                VehicleSystemEvent reason = line.Stop.Reason;
                _stopLead = line.HasStop ? PlanningText.StopLead(_stopText.Phrase(in reason, _systems.PartLabel(reason.Part))) : null;
            }

            string value = tail == NextEventTail.In ? _nextIn.Text : tail == NextEventTail.At ? AlertText.WithUnit(_nextAt) : string.Empty;
            _compose.Clear();
            PlanningText.AppendNextLine(_compose, _lead, value, _stopLead, _stopIn.Text, MaxLength);
            _view.SetText(PlanningHudText.WarpNext, _compose.ToString());
        }

        void Shown(bool shown)
        {
            if (shown != _lastShown)
            {
                _lastShown = shown;
                _view.SetRegionClass(PlanningHudRegion.WarpNext, "warp-next--none", !shown);
            }
        }

        void Level(int level)
        {
            if (level == _lastLevel)
            {
                return;
            }

            _lastLevel = level;
            for (int i = 0; i < LevelClasses.Length; i++)
            {
                _view.SetRegionClass(PlanningHudRegion.WarpNext, LevelClasses[i], i == level);
            }
        }

        string BodyName(BodyId body) => !body.IsNone && _bodies.Contains(body) ? _bodies.Get(body).Name : string.Empty;
    }
}

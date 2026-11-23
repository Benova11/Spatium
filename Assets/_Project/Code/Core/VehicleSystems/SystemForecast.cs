namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// A forecast's event log (<see cref="VehicleSystems.NextStop"/>): every event that stops warp becomes a candidate at its time and,
    /// per <see cref="SystemEventTable"/>, at each lead before it; the earliest after now and within the horizon wins. Settled once the
    /// walk is a longest lead past the best candidate (no later event's lead can come earlier).
    /// </summary>
    public sealed class SystemForecast : ISystemEventLog
    {
        readonly SystemsForecastSettings _settings;
        double _now;
        double _end;
        bool _found;
        SystemStop _best;

        public SystemForecast(SystemsForecastSettings settings)
        {
            _settings = settings;
        }

        /// <summary>Starts a forecast from <paramref name="now"/> looking <paramref name="horizon"/> s ahead.</summary>
        public void Begin(double now, double horizon)
        {
            _now = now;
            _end = now + horizon;
            _found = false;
            _best = default;
        }

        public bool Settled(double walked) => _found && walked >= _best.Time + _settings.LongestLead;

        public bool TryGetStop(out SystemStop stop)
        {
            stop = _best;
            return _found;
        }

        public void Add(in VehicleSystemEvent e)
        {
            WarpStop rule = SystemEventTable.StopFor(e.Kind);
            if (rule == WarpStop.None)
            {
                return;
            }

            Consider(e.Time, in e);
            var leads = _settings.Leads;
            int count = rule == WarpStop.AllLeads ? leads.Count : rule == WarpStop.ShortLead && leads.Count > 0 ? 1 : 0;
            for (int i = 0; i < count; i++)
            {
                double at = e.Time - leads[i];
                var lead = new VehicleSystemEvent(at, e.Vehicle, VehicleSystemEventKind.ConsequenceAhead, leads[i], e.Cause, e.Part, e.Body, e.Kind);
                Consider(at, in lead);
            }
        }

        void Consider(double at, in VehicleSystemEvent reason)
        {
            if (at > _now + _settings.Tolerance && at <= _end && (!_found || at < _best.Time))
            {
                _best = new SystemStop(at, in reason);
                _found = true;
            }
        }
    }
}

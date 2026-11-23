
using Spatium.Core.Bodies;
using Spatium.Meta.Saves;
using Spatium.Services.Time;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.UI.Saves
{
    /// <summary>A body's name as the save screens show it (the flight's catalogue in the sandbox; the id, capitalised, on the entry screen).</summary>
    public interface IBodyNames
    {
        string NameOf(BodyId body);
    }

    /// <summary>Body names from the session's catalogue.</summary>
    public sealed class CatalogBodyNames : IBodyNames
    {
        readonly IBodyCatalog _bodies;

        public CatalogBodyNames(IBodyCatalog bodies)
        {
            _bodies = bodies;
        }

        public string NameOf(BodyId body) => body.IsNone ? string.Empty : _bodies.Contains(body) ? _bodies.Get(body).Name : IdBodyNames.Capitalised(body);
    }

    /// <summary>Body names without a catalogue (the entry screen): the id with a capital (<c>moon</c> → <c>Moon</c>).</summary>
    public sealed class IdBodyNames : IBodyNames
    {
        public string NameOf(BodyId body) => Capitalised(body);

        public static string Capitalised(BodyId body) =>
            body.IsNone ? string.Empty : char.ToUpperInvariant(body.Value[0]) + body.Value.Substring(1);
    }

    /// <summary>
    /// A save's words for the screens, the advisories and CONTINUE (living-vehicle UX §11.3), through the one formatter: the row, the name,
    /// the situation, the MET. Builds strings — call on a change (the list's revision, a load), never every frame.
    /// </summary>
    public sealed class SaveEntryWords
    {
        readonly IUnitFormatter _format;
        readonly IBodyNames _bodies;
        readonly IWallClock _clock;
        readonly FormattedValue _met = new FormattedValue(), _saved = new FormattedValue(), _pe = new FormattedValue(), _ap = new FormattedValue();
        readonly FormattedValue _utc = new FormattedValue();

        public SaveEntryWords(IUnitFormatter format, IBodyNames bodies, IWallClock clock)
        {
            _format = format;
            _bodies = bodies;
            _clock = clock;
        }

        public SaveRowText Row(SaveEntry entry)
        {
            bool damaged = entry.Compatibility == SaveCompatibility.Damaged;
            _format.SavedAt(entry.SavedUtc, _clock.UtcNow.ToLocalTime(), _saved);
            return new SaveRowText(SaveText.Kind(entry), Name(entry), damaged ? "—" : entry.VehicleName, damaged ? "—" : Met(entry), Situation(entry),
                _saved.Text, SaveText.Tag(entry.Compatibility), SaveText.TagHover(entry), entry.Loadable);
        }

        /// <summary>The save's name in words (<c>quicksave</c>, <c>entry prep (Earth)</c>).</summary>
        public string Name(SaveEntry entry) => SaveText.Name(entry, _bodies.NameOf(entry.Body));

        /// <summary>Its MET to the minute (<c>T+ 3d 01:49</c>).</summary>
        public string Met(SaveEntry entry)
        {
            _format.MissionClockMinutes(entry.MissionElapsed, _met);
            return _met.Text;
        }

        /// <summary>Its situation (<c>Orbit 108 x 112 km (Moon)</c>).</summary>
        public string Situation(SaveEntry entry)
        {
            SaveSituationKind kind = SaveSituation.Of(entry.Summary);
            _format.Kilometres(entry.Summary.PeriapsisAltitude, _pe);
            _format.Kilometres(entry.Summary.ApoapsisAltitude, _ap);
            return SaveText.Situation(kind, _bodies.NameOf(entry.Body), _pe.Text, AlertText.WithUnit(_ap));
        }

        /// <summary>The detail line (<c>LV-9 · 2 crew · 2031-03-29 03:04 UTC · build 0.5.2</c>).</summary>
        public string Detail(SaveEntry entry)
        {
            _format.Utc(entry.Summary.SimulationTime, _utc);
            return SaveText.Detail(entry, double.IsNaN(entry.Summary.SimulationTime) ? string.Empty : AlertText.WithUnit(_utc));
        }

        /// <summary>The entry screen's CONTINUE line (UX §11.3): <c>CONTINUE  LV-9 · orbit 108 x 112 km (Moon) · T+ 3d 01:49</c>.</summary>
        public string Continue(SaveEntry entry)
        {
            string situation = Situation(entry);
            if (situation.Length > 1)
            {
                situation = char.ToLowerInvariant(situation[0]) + situation.Substring(1);
            }

            return "CONTINUE  " + entry.VehicleName + " · " + situation + " · " + Met(entry);
        }

        /// <summary>When it was saved, local time (<c>today 14:02</c>).</summary>
        public string SavedAt(SaveEntry entry)
        {
            _format.SavedAt(entry.SavedUtc, _clock.UtcNow.ToLocalTime(), _saved);
            return _saved.Text;
        }

        /// <summary>The flight time between a save and <paramref name="simulationTimeNow"/>, s (NaN when the save's time is unknown).</summary>
        public static double Since(SaveEntry entry, double simulationTimeNow) => simulationTimeNow - entry.Summary.SimulationTime;
    }
}

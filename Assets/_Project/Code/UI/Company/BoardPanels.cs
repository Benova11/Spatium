using System;
using System.Collections.Generic;
using Spatium.Company.Reading;
using Spatium.Gameplay.Company.Board;
using Spatium.Services.Time;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Board's news wire in words (year-one UX §2.5; S8 T4): its line is the newest item — the items that came in with the last run
    /// of time take turns on it, one every few seconds — and its panel, when open, the last few, newest first.
    /// </summary>
    public interface IBoardWire
    {
        bool Open { get; }

        /// <summary>Time is about to run: what the wire holds now is old news after it.</summary>
        void BeforeARun();

        /// <summary>Reads the wire and words its line and its panel (the company changed, or the panel was opened or closed).</summary>
        void Show(IBoardView view);

        /// <summary>A frame: several new items take turns on the line. Nothing is read.</summary>
        void Tick(IBoardView view);

        void Toggle(IBoardView view);
    }

    public sealed class BoardWire : IBoardWire
    {
        readonly IEventsReader _events;
        readonly BoardNames _names;
        readonly ITimeProvider _clock;
        readonly BoardSettings _settings;
        readonly List<KeyedLine> _panel = new List<KeyedLine>();
        readonly List<string> _fresh = new List<string>();
        int _turn, _count, _before = int.MaxValue;
        double _since;
        string _newest = string.Empty;

        public BoardWire(IEventsReader events, BoardNames names, ITimeProvider clock, BoardSettings settings)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _names = names ?? throw new ArgumentNullException(nameof(names));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public bool Open { get; private set; }

        public void BeforeARun() => _before = _count;

        public void Show(IBoardView view)
        {
            ICompanyFormatter f = _names.Format;
            IReadOnlyList<NewsView> news = _events.News();
            _count = news.Count;
            _fresh.Clear();
            _panel.Clear();
            for (int i = news.Count - 1, taken = 0; i >= 0 && taken < _settings.NewsShown; i--, taken++)
            {
                // The newest item always; with it, whatever else came in since time last ran.
                bool fresh = taken == 0 || i >= _before;
                if (!fresh && !Open)
                {
                    break;
                }

                string line = BoardText.News(f, news[i], _names.RivalShortName);
                if (fresh)
                {
                    _fresh.Add(line);
                }

                if (Open)
                {
                    _panel.Add(new KeyedLine(f.Count(i), line));
                }
            }

            // The wire's turn is its own: a refresh that brings nothing new (a month ending while time runs) leaves the line and its
            // clock where they were, so the items still take their turns (gate-4 N5). Something new goes on the line at once.
            string newest = _fresh.Count > 0 ? _fresh[0] : string.Empty;
            if (newest != _newest || _turn >= _fresh.Count)
            {
                _newest = newest;
                _turn = 0;
                _since = 0;
            }

            view.SetNews(_fresh.Count > 0 ? _fresh[_turn] : BoardText.NoNews);
            view.SetNewsPanel(_panel, Open);
        }

        public void Tick(IBoardView view)
        {
            if (_fresh.Count < 2)
            {
                return;
            }

            _since += _clock.UnscaledDeltaTime;
            if (_since >= _settings.NewsSeconds)
            {
                _since = 0;
                _turn = (_turn + 1) % _fresh.Count;
                view.SetNews(_fresh[_turn]);
            }
        }

        public void Toggle(IBoardView view)
        {
            Open = !Open;
            Show(view);
        }
    }

    /// <summary>
    /// The Board's map and the card of what is selected on it, in words (year-one UX §2.2–2.3; S8 T4): the read model's assets named,
    /// the rival's line under them, and the selected asset's facts.
    /// </summary>
    public interface IBoardMapPanel
    {
        /// <summary>The key of what is selected; empty for nothing.</summary>
        string Selected { get; }

        /// <summary>Reads the map for <paramref name="today"/> and shows it, with the card of what is still selected.</summary>
        void Show(IBoardView view, int today, string siteName);

        /// <summary>Selects a marker by its key (an empty key: nothing) and shows its card.</summary>
        void Select(IBoardView view, string assetKey);
    }

    public sealed class BoardMapPanel : IBoardMapPanel
    {
        readonly IBoardMapReader _reader;
        readonly BoardNames _names;
        readonly List<string> _assetNames = new List<string>();
        readonly List<CardRow> _rows = new List<CardRow>();
        BoardMapView _map;

        public BoardMapPanel(IBoardMapReader reader, BoardNames names)
        {
            _reader = reader ?? throw new ArgumentNullException(nameof(reader));
            _names = names ?? throw new ArgumentNullException(nameof(names));
        }

        public string Selected { get; private set; } = string.Empty;

        public void Show(IBoardView view, int today, string siteName)
        {
            ICompanyFormatter f = _names.Format;
            _map = _reader.Read(today);
            _assetNames.Clear();
            foreach (MapAsset asset in _map.Assets)
            {
                _assetNames.Add(BoardText.AssetName(f, asset));
            }

            view.SetMap(_map, _assetNames, siteName, BoardText.RivalAssets(f, _names.RivalShortName, _map.Rival, _names.Destination));
            ShowCard(view);
        }

        public void Select(IBoardView view, string assetKey)
        {
            Selected = assetKey ?? string.Empty;
            ShowCard(view);
        }

        /// <summary>The card of what is selected; something selected that is no longer on the map is let go.</summary>
        void ShowCard(IBoardView view)
        {
            MapAsset selected = null;
            for (int i = 0; _map != null && i < _map.Assets.Count && selected == null; i++)
            {
                selected = _map.Assets[i].Key == Selected ? _map.Assets[i] : null;
            }

            if (selected == null)
            {
                Selected = string.Empty;
                view.ClearCard();
                return;
            }

            ICompanyFormatter f = _names.Format;
            _rows.Clear();
            _rows.Add(new CardRow(BoardText.What, BoardText.AssetKind(selected)));
            _rows.Add(new CardRow(BoardText.Orbit, f.Orbit(selected.PeriapsisAltitude, selected.ApoapsisAltitude, selected.Inclination)));
            if (selected.IncomeMPerMonth > 0)
            {
                _rows.Add(new CardRow(BoardText.Earns, BoardText.AssetEarns(f, selected)));
            }

            _rows.Add(new CardRow(BoardText.Launched, BoardText.AssetLaunched(f, selected)));
            view.SetCard(Selected, new AssetCard(BoardText.AssetName(f, selected), BoardText.Yours, Tone.Yours, _rows));
        }
    }

    /// <summary>The Board's panels that are worded apart from its presenter, as one dependency.</summary>
    public sealed class BoardPanels
    {
        public BoardPanels(IBoardWire wire, IBoardMapPanel map, IBoardStops stops)
        {
            Wire = wire;
            Map = map;
            Stops = stops;
        }

        public IBoardWire Wire { get; }
        public IBoardMapPanel Map { get; }
        public IBoardStops Stops { get; }
    }
}

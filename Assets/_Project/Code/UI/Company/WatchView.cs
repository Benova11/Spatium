using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>One row of the result card: what, and its figure.</summary>
    public readonly struct WatchRow
    {
        public WatchRow(string key, string value)
        {
            Key = key;
            Value = value;
        }

        public string Key { get; }
        public string Value { get; }
    }

    /// <summary>
    /// The Watch screen (year-one UX §5, §1.2; S8 T6): the pad's panel at dawn, the webcast strip, the result card — a passive view over
    /// <c>Watch.uxml</c>. Setters only; the presenter decides everything. A setter writes an element only when its text changed.
    /// </summary>
    public sealed class WatchView : MonoBehaviour
    {
        [SerializeField] UIDocument _document;

        VisualElement _screen, _dawn, _result, _strip, _chapters, _resultRows, _reserveBar, _reserveFill, _reserveTick, _pad;
        Label _first, _padDate, _padSite, _dawnLabel, _dawnNameHint, _dawnFlight, _dawnCargo, _dawnStatus, _dawnCount, _dawnFooter, _resultKicker, _resultHeadline,
            _resultDetail, _resultMoney, _hint, _live, _rate, _name, _shot, _clockLabel, _clock, _altitudeLabel, _altitude, _speedLabel, _speed, _speedOf,
            _reserveLabel, _reserveValue, _reserveSub, _spare, _directorLabel, _director;
        TextField _dawnName;
        Button _launch, _board, _desk, _skip, _toResult, _camera;
        readonly List<VisualElement> _chapterItems = new List<VisualElement>();

        /// <summary>"Watch the launch".</summary>
        public event Action LaunchClicked;

        /// <summary>"Go to the Board".</summary>
        public event Action BoardClicked;

        /// <summary>"Open design desk" on a lost flight's result card.</summary>
        public event Action DeskClicked;

        public event Action SkipClicked;
        public event Action ResultClicked;
        public event Action CameraClicked;

        public bool TryBind()
        {
            if (_screen != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            VisualElement screen = root?.Q("watch-root");
            if (screen == null)
            {
                return false;
            }

            _first = root.Q<Label>("watch-first");
            _pad = root.Q("watch-pad");
            _padDate = root.Q<Label>("watch-pad-date");
            _padSite = root.Q<Label>("watch-pad-site");
            _dawn = root.Q("watch-dawn");
            _dawnLabel = root.Q<Label>("watch-dawn-label");
            _dawnNameHint = root.Q<Label>("watch-dawn-name-hint");
            _dawnName = root.Q<TextField>("watch-dawn-name");
            _dawnFlight = root.Q<Label>("watch-dawn-flight");
            _dawnCargo = root.Q<Label>("watch-dawn-cargo");
            _dawnStatus = root.Q<Label>("watch-dawn-status");
            _dawnCount = root.Q<Label>("watch-dawn-count");
            _dawnFooter = root.Q<Label>("watch-dawn-footer");
            _launch = root.Q<Button>("watch-dawn-launch");
            _result = root.Q("watch-result");
            _resultKicker = root.Q<Label>("watch-result-kicker");
            _resultHeadline = root.Q<Label>("watch-result-headline");
            _resultDetail = root.Q<Label>("watch-result-detail");
            _resultMoney = root.Q<Label>("watch-result-money");
            _resultRows = root.Q("watch-result-rows");
            _board = root.Q<Button>("watch-result-board");
            _desk = root.Q<Button>("watch-result-desk");
            _desk.clicked += () => DeskClicked?.Invoke();
            _hint = root.Q<Label>("watch-hint");
            _strip = root.Q("watch-strip");
            _chapters = root.Q("watch-chapters");
            _live = root.Q<Label>("watch-live");
            _rate = root.Q<Label>("watch-rate");
            _name = root.Q<Label>("watch-name");
            _shot = root.Q<Label>("watch-shot");
            _clockLabel = root.Q<Label>("watch-clock-label");
            _clock = root.Q<Label>("watch-clock");
            _altitudeLabel = root.Q<Label>("watch-altitude-label");
            _altitude = root.Q<Label>("watch-altitude");
            _speedLabel = root.Q<Label>("watch-speed-label");
            _speed = root.Q<Label>("watch-speed");
            _speedOf = root.Q<Label>("watch-speed-of");
            _reserveLabel = root.Q<Label>("watch-reserve-label");
            _reserveBar = root.Q("watch-reserve-bar");
            _reserveFill = root.Q("watch-reserve-fill");
            _reserveTick = root.Q("watch-reserve-tick");
            _reserveValue = root.Q<Label>("watch-reserve-value");
            _reserveSub = root.Q<Label>("watch-reserve-sub");
            _spare = root.Q<Label>("watch-spare");
            _directorLabel = root.Q<Label>("watch-director-label");
            _director = root.Q<Label>("watch-director");
            _skip = root.Q<Button>("watch-skip");
            _toResult = root.Q<Button>("watch-to-result");
            _camera = root.Q<Button>("watch-camera");
            _launch.clicked += () => LaunchClicked?.Invoke();
            _board.clicked += () => BoardClicked?.Invoke();
            _skip.clicked += () => SkipClicked?.Invoke();
            _toResult.clicked += () => ResultClicked?.Invoke();
            _camera.clicked += () => CameraClicked?.Invoke();
            _screen = screen;
            return true;
        }

        /// <summary>The name typed on the pad at dawn.</summary>
        public string CompanyName => _dawnName.value;

        /// <summary>True while the name field has the keyboard (the screen's keys wait).</summary>
        public bool Typing
        {
            get
            {
                // The field hands its focus to the text input inside it: either counts.
                var focused = _dawnName.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == _dawnName || _dawnName.Contains(focused));
            }
        }

        public void SetCompanyName(string name) => _dawnName.SetValueWithoutNotify(name);

        public void SetLabels(string newCompany, string nameHint, string clock, string altitude, string speed, string reserve, string director, string footer)
        {
            _dawnLabel.text = newCompany;
            _dawnNameHint.text = nameHint;
            _clockLabel.text = clock;
            _altitudeLabel.text = altitude;
            _speedLabel.text = speed;
            _reserveLabel.text = reserve;
            _directorLabel.text = director;
            _dawnFooter.text = footer;
        }

        public void SetButtons(string launch, string board, string skip, string result, string camera, string desk)
        {
            _launch.text = launch;
            _desk.text = desk;
            _board.text = board;
            _skip.text = skip;
            _toResult.text = result;
            _camera.text = camera;
        }

        public void SetPad(string date, string site)
        {
            Write(_padDate, date);
            Write(_padSite, site);
        }

        /// <summary>The first-time items, top left (first flights only); hidden when empty.</summary>
        public void SetFirstTime(string text)
        {
            Write(_first, text);
            _first.EnableInClassList("watch-none", string.IsNullOrEmpty(text));
        }

        /// <summary>Which of the three faces is up: the pad's panel, the strip, the result card (the strip may stay under the card).</summary>
        public void SetFaces(bool dawn, bool strip, bool result, bool lost)
        {
            _dawn.EnableInClassList("watch-none", !dawn);
            _strip.EnableInClassList("watch-none", !strip);
            _result.EnableInClassList("watch-none", !result);
            _result.EnableInClassList("watch-result--lost", lost);
            _pad.EnableInClassList("watch-none", !dawn);
        }

        public void SetDawn(string flight, string cargo, string status, string count, bool canLaunch)
        {
            Write(_dawnFlight, flight);
            Write(_dawnCargo, cargo);
            Write(_dawnStatus, status);
            Write(_dawnCount, count);
            _launch.SetEnabled(canLaunch);
        }

        /// <summary>The chapters: the first <paramref name="passed"/> are done, the next is the current one, and <paramref name="lostAt"/> (≥ 0) is marked lost.</summary>
        public void SetChapters(IReadOnlyList<string> names, int passed, int lostAt)
        {
            while (_chapterItems.Count < names.Count)
            {
                var item = new VisualElement();
                item.AddToClassList("watch-chapter");
                var name = new Label();
                name.AddToClassList("watch-chapter-name");
                item.Add(name);
                var line = new VisualElement();
                line.AddToClassList("watch-chapter-line");
                item.Add(line);
                _chapters.Add(item);
                _chapterItems.Add(item);
            }

            for (int i = 0; i < _chapterItems.Count; i++)
            {
                VisualElement item = _chapterItems[i];
                bool shown = i < names.Count;
                item.EnableInClassList("watch-none", !shown);
                if (!shown)
                {
                    continue;
                }

                Write((Label)item[0], names[i]);
                item[1].EnableInClassList("watch-none", i == names.Count - 1);
                item.EnableInClassList("watch-chapter--done", i < passed && i != lostAt);
                item.EnableInClassList("watch-chapter--now", i == passed && lostAt < 0);
                item.EnableInClassList("watch-chapter--lost", i == lostAt);
            }
        }

        public void SetLive(string live, string rate, string name, string shot)
        {
            Write(_live, live);
            Write(_rate, rate);
            Write(_name, name);
            Write(_shot, shot);
        }

        public void SetFigures(string clock, string altitude, string speed, string speedOf)
        {
            Write(_clock, clock);
            Write(_altitude, altitude);
            Write(_speed, speed);
            Write(_speedOf, speedOf);
        }

        /// <summary>The reserve bar: the fill and Prove's tick as shares of its width (0–1), the tone 0 good, 1 low, 2 short.</summary>
        public void SetReserve(string value, string sub, string spare, float fill, float tick, int tone)
        {
            Write(_reserveValue, value);
            Write(_reserveSub, sub);
            Write(_spare, spare);
            _reserveFill.style.width = Length.Percent(Mathf.Clamp01(fill) * 100f);
            _reserveTick.style.left = Length.Percent(Mathf.Clamp01(tick) * 100f);
            VisualElement block = _reserveBar.parent.parent;
            block.EnableInClassList("watch-reserve--low", tone == 1);
            block.EnableInClassList("watch-reserve--short", tone == 2);
        }

        public void SetDirector(string line) => Write(_director, line);

        public void SetHint(string text)
        {
            Write(_hint, text);
            _hint.EnableInClassList("watch-none", string.IsNullOrEmpty(text));
        }

        /// <summary>The result card; <paramref name="offersDesk"/> shows the way to the design desk beside the Board's (a lost flight).</summary>
        public void SetResult(string kicker, string headline, string detail, string money, IReadOnlyList<WatchRow> rows, bool offersDesk)
        {
            _desk.EnableInClassList("watch-none", !offersDesk);
            Write(_resultKicker, kicker);
            Write(_resultHeadline, headline);
            Write(_resultDetail, detail);
            Write(_resultMoney, money);
            _resultMoney.EnableInClassList("watch-none", string.IsNullOrEmpty(money));
            _resultRows.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("watch-result-row");
                var key = new Label(rows[i].Key);
                key.AddToClassList("watch-result-key");
                var value = new Label(rows[i].Value);
                value.AddToClassList("watch-result-value");
                row.Add(key);
                row.Add(value);
                _resultRows.Add(row);
            }
        }

        static void Write(Label label, string text)
        {
            if (!string.Equals(label.text, text, StringComparison.Ordinal))
            {
                label.text = text;
            }
        }
    }
}

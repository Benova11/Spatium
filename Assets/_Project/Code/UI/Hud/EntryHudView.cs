using System;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Hud
{
    /// <summary>Every text the entry column shows, named once (the view's element table).</summary>
    public enum EntryHudText
    {
        Gamma, GammaTag, G, GPeak, Heat, Shield, Bond, Range, Crossrange, Miss, Armed, Chute0, Chute1, Chute2, Confirm, Splash, BankLabel, Prep, Hint,
    }

    /// <summary>The entry column's styled regions (for state classes).</summary>
    public enum EntryHudRegion
    {
        Block, Corridor, HeatRow, Confirm, Splash, BankLabel, AdiHost, Prep, Hint,
    }

    /// <summary>
    /// The entry column on the flight HUD (UX return-and-entry §9–§10), a passive view on the HUD's document: γ with the corridor gauge, the
    /// G meter, HEAT, SHIELD, BOND, RNG/XR/PRED, the CHUTES rows, the splash line in the speed block, and the bank indicator in the ADI's
    /// place with its label. Cached elements and setters only.
    /// </summary>
    public sealed class EntryHudView : MonoBehaviour
    {
        static readonly string[] TextNames =
        {
            "entry-gamma", "entry-gamma-tag", "entry-g", "entry-g-peak", "entry-heat", "entry-shield", "entry-bond", "entry-rng", "entry-xr", "entry-pred",
            "entry-chutes-armed", "entry-chute-0", "entry-chute-1", "entry-chute-2", "entry-chute-confirm", "splash-line", "bank-label", "entry-prep", "hint-line",
        };

        static readonly string[] RegionNames =
        {
            "entry-block", "entry-corridor-host", "entry-heat-row", "entry-chute-confirm", "splash-line", "bank-label", "adi-host", "entry-prep", "hint-line",
        };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly VisualElement[] _regions = new VisualElement[RegionNames.Length];
        CorridorGaugeElement _corridor;
        PeakMeterElement _g;
        BankIndicatorElement _bank;
        VisualElement _summary, _hudRoot, _lost, _lostCheckpoint;
        Label _summaryTitle, _summarySubtitle, _summaryBody, _lostCause, _lostNumbers, _splashChutes;
        bool _bound;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null || root.Q("entry-block") == null)
            {
                return false;
            }

            for (int i = 0; i < TextNames.Length; i++)
            {
                _texts[i] = root.Q<Label>(TextNames[i]) ?? throw new InvalidOperationException($"FlightHud.uxml has no label '{TextNames[i]}'.");
            }

            for (int i = 0; i < RegionNames.Length; i++)
            {
                _regions[i] = root.Q(RegionNames[i]) ?? throw new InvalidOperationException($"FlightHud.uxml has no element '{RegionNames[i]}'.");
            }

            _corridor = new CorridorGaugeElement { name = "entry-corridor" };
            _regions[(int)EntryHudRegion.Corridor].Add(_corridor);
            _g = new PeakMeterElement { name = "entry-g-meter" };
            _g.style.flexGrow = 1;
            root.Q("entry-g-host").Add(_g);
            _bank = new BankIndicatorElement { name = "bank-indicator" };
            _bank.AddToClassList("bank-indicator");
            _bank.style.position = Position.Absolute;
            _bank.style.left = 0;
            _bank.style.right = 0;
            _bank.style.top = 0;
            _bank.style.bottom = 0;
            _bank.style.display = DisplayStyle.None;
            _regions[(int)EntryHudRegion.AdiHost].Add(_bank);
            _summary = root.Q("mission-summary");
            _summaryTitle = root.Q<Label>("summary-title");
            _summaryBody = root.Q<Label>("summary-body");
            _summarySubtitle = root.Q<Label>("summary-subtitle");
            _hudRoot = root.Q("hud-root");
            root.Q("summary-hall").RegisterCallback<ClickEvent>(_ => SummaryHallClicked?.Invoke());
            root.Q("summary-map").RegisterCallback<ClickEvent>(_ => SummaryMapClicked?.Invoke());
            _lost = root.Q("vehicle-lost");
            _lostCause = root.Q<Label>("lost-cause");
            _lostNumbers = root.Q<Label>("lost-numbers");
            _lostCheckpoint = root.Q("lost-checkpoint");
            _splashChutes = root.Q<Label>("splash-chutes");
            _lostCheckpoint.RegisterCallback<ClickEvent>(_ => LostCheckpointClicked?.Invoke());
            root.Q("lost-launch").RegisterCallback<ClickEvent>(_ => LostLaunchClicked?.Invoke());
            root.Q("lost-hall").RegisterCallback<ClickEvent>(_ => LostHallClicked?.Invoke());
            _bound = true;
            return true;
        }

        public void SetText(EntryHudText id, string text) => _texts[(int)id].text = text;

        public void SetTextClass(EntryHudText id, string className, bool on) => _texts[(int)id].EnableInClassList(className, on);

        public void SetRegionClass(EntryHudRegion region, string className, bool on) => _regions[(int)region].EnableInClassList(className, on);

        public void SetCorridor(in CorridorGaugeState state) => _corridor.SetState(in state);

        /// <summary>The G meter: value, limit tick and peak needle as fractions of full scale.</summary>
        public void SetG(float value, float limit, float peak) => _g.SetValues(value, limit, peak);

        public void SetGClass(string className, bool on) => _g.EnableInClassList(className, on);

        /// <summary>Shows the bank indicator in the ADI's place (the ball hidden) or gives the ball back.</summary>
        public void SetBankShown(bool shown)
        {
            _bank.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            _regions[(int)EntryHudRegion.AdiHost].EnableInClassList("adi-host--bank", shown);
        }

        public void SetBank(float bank, float commanded, bool reversalDue) => _bank.SetBank(bank, commanded, reversalDue);

        /// <summary>The mission summary (UX §10.4, gate B9): its title, the vehicle line and the body; null hides it (and gives the HUD back).</summary>
        public void SetSummary(string title, string subtitle, string body)
        {
            VisualElement panel = _summary;
            panel.EnableInClassList("mission-summary--none", title == null);
            _hudRoot.EnableInClassList("hud-root--summary", title != null);
            if (title != null)
            {
                _summaryTitle.text = title;
                _summarySubtitle.text = subtitle;
                _summaryBody.text = body;
            }
        }

        /// <summary>
        /// The vehicle-lost panel (UX §12, gate B8): the cause, the key numbers and the checkpoint button's words (null hides that button);
        /// a null cause hides the panel and gives the HUD back.
        /// </summary>
        public void SetLost(string cause, string numbers, string checkpoint)
        {
            _lost.EnableInClassList("vehicle-lost--none", cause == null);
            _hudRoot.EnableInClassList("hud-root--lost", cause != null);
            if (cause != null)
            {
                _lostCause.text = cause;
                _lostNumbers.text = numbers;
                _lostCheckpoint.EnableInClassList("lost-button--none", checkpoint == null);
                ((Label)_lostCheckpoint).text = checkpoint ?? string.Empty;
            }
        }

        /// <summary>The splashdown moment (gate B9): the CONTACT chip, the collapsed entry column's chutes line, γ / PRED / ORBIT hidden.</summary>
        public void SetSplashMoment(bool on, string chutes)
        {
            _hudRoot.EnableInClassList("hud-root--splash", on);
            _splashChutes.text = chutes;
        }

        /// <summary>The vehicle-lost panel's buttons.</summary>
        public event Action LostCheckpointClicked;

        public event Action LostLaunchClicked;

        public event Action LostHallClicked;

        /// <summary>The summary's buttons: <c>Return to the hall</c> and <c>View the map</c>.</summary>
        public event Action SummaryHallClicked;

        public event Action SummaryMapClicked;
    }
}

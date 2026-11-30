using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>The Jobs screen's fixed words, set once.</summary>
    public sealed class JobsLabels
    {
        public string Title, Have, Manifest, Sign, Decline, Design, Go, Up, Down, Hold, Release;
    }

    /// <summary>
    /// Jobs and the Manifest (year-one UX §3) as their presenter sees them: the job cards, what the company has to fly them with, and
    /// every planned flight in pad order. Passive; lists are kept by key.
    /// </summary>
    public interface IJobsView
    {
        event Action<string> SignClicked;
        event Action<string> DeclineClicked;

        /// <summary>"Open design desk" on a job's card.</summary>
        event Action<string> DesignClicked;

        /// <summary>A first flight given its go: its Manifest entry.</summary>
        event Action<string> GoClicked;

        /// <summary>A Manifest row moved: its entry, and −1 for earlier or +1 for later.</summary>
        event Action<string, int> MoveClicked;

        /// <summary>A Manifest row held or released.</summary>
        event Action<string> HoldClicked;

        /// <summary>The pointer came over one of a job card's buttons: the job, and which ("take", "decline", "design").</summary>
        event Action<string, string> JobOptionHovered;

        /// <summary>The pointer came over one of a Manifest row's order buttons: which ("up", "down", "hold").</summary>
        event Action<string> ManifestOptionHovered;

        bool TryBind();

        void SetLabels(JobsLabels labels);

        void SetShown(bool shown);

        /// <summary>The page's head: the rocket the cards speak of and where it flies from, and the hint that glosses "speed to spare".</summary>
        void SetHeader(string rocket, string hint);

        void SetJobs(IReadOnlyList<JobCard> jobs, string none);

        /// <summary>The "what you have" strip: the pad, the factory, the cash.</summary>
        void SetHave(string pad, string factory, string cash);

        void SetManifest(IReadOnlyList<ManifestLine> rows, string none);

        /// <summary>The status words of one row of the Manifest last set, re-worded in place. A row that is not there is ignored.</summary>
        void SetManifestStatus(int row, string status);

        /// <summary>Why the last action was refused, in the rules' words — or what it led to that needs saying (a slot already late) — under the cards; empty clears it.</summary>
        void SetRefusal(string text);
    }

    /// <summary>The UI Toolkit Jobs screen: an overlay of the Board's document, over its dimmed body (the top bar and the calendar stay).</summary>
    public sealed class JobsView : MonoBehaviour, IJobsView
    {
        [SerializeField] UIDocument _document;

        VisualElement _root;
        Label _rocket, _hint, _none, _refusal, _pad, _factory, _cash, _manifestNone;
        KeyedRows<JobCardElement> _cards;
        KeyedRows<ManifestRowElement> _rows;
        readonly JobCardActions _cardActions = new JobCardActions();
        readonly ManifestRowActions _rowActions = new ManifestRowActions();

        public event Action<string> SignClicked;
        public event Action<string> DeclineClicked;
        public event Action<string> DesignClicked;
        public event Action<string> GoClicked;
        public event Action<string, int> MoveClicked;
        public event Action<string> HoldClicked;
        public event Action<string, string> JobOptionHovered;
        public event Action<string> ManifestOptionHovered;

        public bool TryBind()
        {
            if (_root != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement?.Q("jobs-root") : null;
            if (root == null)
            {
                return false;
            }

            _rocket = root.Q<Label>("jobs-rocket");
            _hint = root.Q<Label>("jobs-hint");
            _none = root.Q<Label>("jobs-none");
            _refusal = root.Q<Label>("jobs-refusal");
            _pad = root.Q<Label>("jobs-have-pad");
            _factory = root.Q<Label>("jobs-have-factory");
            _cash = root.Q<Label>("jobs-have-cash");
            _manifestNone = root.Q<Label>("jobs-manifest-none");
            _cardActions.Sign = job => SignClicked?.Invoke(job);
            _cardActions.Decline = job => DeclineClicked?.Invoke(job);
            _cardActions.Design = job => DesignClicked?.Invoke(job);
            _rowActions.Go = entry => GoClicked?.Invoke(entry);
            _rowActions.Up = entry => MoveClicked?.Invoke(entry, -1);
            _rowActions.Down = entry => MoveClicked?.Invoke(entry, 1);
            _rowActions.Hold = entry => HoldClicked?.Invoke(entry);
            _cardActions.Hover = (job, option) => JobOptionHovered?.Invoke(job, option);
            _rowActions.Hover = option => ManifestOptionHovered?.Invoke(option);
            _cards = new KeyedRows<JobCardElement>(root.Q<ScrollView>("jobs-cards").contentContainer, () => new JobCardElement(_cardActions));
            _rows = new KeyedRows<ManifestRowElement>(root.Q<ScrollView>("jobs-manifest-list").contentContainer, () => new ManifestRowElement(_rowActions));
            KeyboardSafety.ButtonsNonFocusable(root);
            _root = root;
            return true;
        }

        public void SetLabels(JobsLabels labels)
        {
            _root.Q<Label>("jobs-title").text = labels.Title;
            _root.Q<Label>("jobs-have-title").text = labels.Have;
            _root.Q<Label>("jobs-manifest-title").text = labels.Manifest;
            _cardActions.SignLabel = labels.Sign;
            _cardActions.DeclineLabel = labels.Decline;
            _cardActions.DesignLabel = labels.Design;
            _rowActions.GoLabel = labels.Go;
            _rowActions.UpLabel = labels.Up;
            _rowActions.DownLabel = labels.Down;
            _rowActions.HoldLabel = labels.Hold;
            _rowActions.ReleaseLabel = labels.Release;
        }

        public void SetShown(bool shown) => _root.EnableInClassList("jobs-root--hidden", !shown);

        public void SetHeader(string rocket, string hint)
        {
            _rocket.text = rocket;
            _hint.text = hint;
        }

        public void SetJobs(IReadOnlyList<JobCard> jobs, string none)
        {
            _none.text = none;
            RowParts.Show(_none, jobs.Count == 0);
            _cards.Begin();
            for (int i = 0; i < jobs.Count; i++)
            {
                _cards.Row(jobs[i].JobId).Set(jobs[i]);
            }

            _cards.End();
        }

        public void SetHave(string pad, string factory, string cash)
        {
            _pad.text = pad;
            _factory.text = factory;
            _cash.text = cash;
        }

        public void SetManifest(IReadOnlyList<ManifestLine> rows, string none)
        {
            _manifestNone.text = none;
            RowParts.Show(_manifestNone, rows.Count == 0);
            _rows.Begin();
            for (int i = 0; i < rows.Count; i++)
            {
                _rows.Row(rows[i].EntryId).Set(rows[i]);
            }

            _rows.End();
        }

        public void SetManifestStatus(int row, string status) => _rows.At(row)?.SetStatus(status);

        public void SetRefusal(string text)
        {
            _refusal.text = text;
            RowParts.Show(_refusal, !string.IsNullOrEmpty(text));
        }
    }
}

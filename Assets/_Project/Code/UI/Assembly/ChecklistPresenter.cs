using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the launch checklist (vehicle-assembly UX §9): the header (<c>READY</c>, <c>READY - 2 cautions</c>,
    /// <c>2 BLOCKERS</c>) and a line per item in the spec's words with its numbers. A click on a line selects and frames the
    /// parts concerned and turns on the overlay that shows the cause (the centres, for the CoP and thrust-line checks);
    /// <c>[Delete loose]</c> deletes the loose parts. Blockers always show; cautions and advisories start collapsed to a count in the
    /// header (UX gate, the first 30 seconds: no advisory wall) and a click on the header shows or hides them.
    /// </summary>
    public sealed class ChecklistPresenter : IFramePresenter, IDisposable
    {
        static readonly string[] Words = { "ADVISORY", "CAUTION", "BLOCKER" };

        readonly AssemblyScreenView _view;
        readonly AssemblyReadouts _readouts;
        readonly AssemblyHall _hall;
        readonly AssemblyPanelContext _context;

        /// <summary>The lines shown, most severe first: a core item's index (≥ 0), or a systems fact's as −(index + 1).</summary>
        readonly List<int> _shown = new List<int>();
        readonly SystemsHallText _systemsText;
        ChecklistView _list;
        int _revision = -1, _systemsRevision = -1;
        bool _expanded;

        public ChecklistPresenter(AssemblyScreenView view, AssemblyReadouts readouts, AssemblyHall hall, AssemblyPanelContext context)
        {
            _view = view;
            _readouts = readouts;
            _hall = hall;
            _context = context;
            _systemsText = new SystemsHallText(readouts.Format);
        }

        public void Present(float frameSeconds)
        {
            if (_list == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                _list = _view.Checklist;
                _list.LineClicked += OnLine;
                _list.ActionClicked += OnAction;
                _list.HeaderClicked += OnHeader;
            }

            IAssemblyScreenModel model = _readouts.Model;
            ISystemsHallModel systems = _readouts.Systems;
            if (model.Revision == _revision && systems.Revision == _systemsRevision)
            {
                return;
            }

            _revision = model.Revision;
            _systemsRevision = systems.Revision;
            DesignChecklist checklist = model.Checklist;
            if (!model.HasVehicle)
            {
                _list.SetHeader("CHECKLIST  empty hall", "checklist--caution");
                _list.SetLineCount(0);
                return;
            }

            IReadOnlyList<ChecklistItem> items = checklist.Items;
            // UX living-vehicle §8.2: the systems facts join the list as cautions and advisories (none blocks launch), each after the design's of
            // its level.
            int systemsCount = systems.HasVehicle ? systems.Checks.Count : 0;
            _shown.Clear();
            for (int level = (int)CheckSeverity.Blocker; level >= (int)CheckSeverity.Advisory; level--)
            {
                bool open = _expanded || level == (int)CheckSeverity.Blocker;
                for (int i = 0; open && i < items.Count; i++)
                {
                    if ((int)items[i].Severity == level)
                    {
                        _shown.Add(i);
                    }
                }

                for (int i = 0; open && i < systemsCount; i++)
                {
                    if ((int)systems.Checks[i].Severity == level)
                    {
                        _shown.Add(-(i + 1));
                    }
                }
            }

            int total = items.Count + systemsCount, shown = _shown.Count;
            int cautions = checklist.CautionCount + (systems.HasVehicle ? systems.CautionCount : 0);
            int advisories = checklist.AdvisoryCount + (systems.HasVehicle ? systems.AdvisoryCount : 0);
            string fold = shown < total ? "  [show]" : _expanded && total > checklist.BlockerCount ? "  [hide]" : string.Empty;
            _list.SetHeader(Header(checklist.BlockerCount, cautions, advisories) + fold,
                checklist.BlockerCount > 0 ? "checklist--blocked" : cautions > 0 ? "checklist--caution" : "checklist--ready");
            _list.SetLineCount(shown);
            for (int i = 0; i < _shown.Count; i++)
            {
                if (_shown[i] < 0)
                {
                    SystemsCheckRow row = systems.Checks[-_shown[i] - 1];
                    _list.SetLine(i, (int)row.Severity, Words[(int)row.Severity], _systemsText.Check(in row, systems), string.Empty);
                    continue;
                }

                ChecklistItem item = items[_shown[i]];
                _list.SetLine(i, (int)item.Severity, Words[(int)item.Severity], _readouts.Text.Checklist(item, model.Design, model.Target),
                    item.Id == ChecklistItemId.LooseParts ? "DELETE LOOSE" : string.Empty);
            }
        }

        public void Dispose()
        {
            if (_list != null)
            {
                _list.LineClicked -= OnLine;
                _list.ActionClicked -= OnAction;
                _list.HeaderClicked -= OnHeader;
            }
        }

        void OnHeader()
        {
            _expanded = !_expanded;
            _revision = -1;
        }

        static string Header(int blockers, int cautions, int advisories)
        {
            if (blockers > 0)
            {
                return "CHECKLIST  " + blockers + (blockers == 1 ? " BLOCKER" : " BLOCKERS");
            }

            string count = (cautions > 0 ? cautions + (cautions == 1 ? " caution" : " cautions") : string.Empty)
                           + (cautions > 0 && advisories > 0 ? ", " : string.Empty)
                           + (advisories > 0 ? advisories + (advisories == 1 ? " advisory" : " advisories") : string.Empty);
            return count.Length > 0 ? "CHECKLIST  READY - " + count : "CHECKLIST  READY";
        }

        void OnLine(int index)
        {
            IReadOnlyList<ChecklistItem> items = _readouts.Model.Checklist.Items;
            if (index >= _shown.Count || _shown[index] < 0)
            {
                // A systems fact names no part to frame: the whole vehicle.
                _hall.Camera.FrameAll();
                return;
            }

            ChecklistItem item = items[_shown[index]];
            if ((item.Id == ChecklistItemId.CentreOfPressureAhead || item.Id == ChecklistItemId.UnbalancedThrust) && !_context.Ui.CentresOverlay)
            {
                _context.UiCommands.ToggleCentresOverlay();
            }

            if (item.PartInstanceIds.Count > 0)
            {
                _hall.Commands.Select(item.PartInstanceIds[0]);
                _hall.Camera.FrameSelection();
            }
            else
            {
                _hall.Camera.FrameAll();
            }
        }

        void OnAction(int index)
        {
            IReadOnlyList<ChecklistItem> items = _readouts.Model.Checklist.Items;
            if (index < _shown.Count && _shown[index] >= 0 && items[_shown[index]].Id == ChecklistItemId.LooseParts)
            {
                _readouts.Commands.DeleteLoose();
            }
        }
    }
}

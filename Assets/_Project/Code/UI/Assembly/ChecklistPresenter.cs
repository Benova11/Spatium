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

        readonly List<int> _shown = new List<int>();
        ChecklistView _list;
        int _revision = -1;
        bool _expanded;

        public ChecklistPresenter(AssemblyScreenView view, AssemblyReadouts readouts, AssemblyHall hall, AssemblyPanelContext context)
        {
            _view = view;
            _readouts = readouts;
            _hall = hall;
            _context = context;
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
            if (model.Revision == _revision)
            {
                return;
            }

            _revision = model.Revision;
            DesignChecklist checklist = model.Checklist;
            if (!model.HasVehicle)
            {
                _list.SetHeader("CHECKLIST  empty hall", "checklist--caution");
                _list.SetLineCount(0);
                return;
            }

            IReadOnlyList<ChecklistItem> items = checklist.Items;
            _shown.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                if (_expanded || items[i].Severity == CheckSeverity.Blocker)
                {
                    _shown.Add(i);
                }
            }

            string fold = _shown.Count < items.Count ? "  [show]" : _expanded && items.Count > checklist.BlockerCount ? "  [hide]" : string.Empty;
            _list.SetHeader(Header(checklist) + fold,
                checklist.BlockerCount > 0 ? "checklist--blocked" : checklist.CautionCount > 0 ? "checklist--caution" : "checklist--ready");
            _list.SetLineCount(_shown.Count);
            for (int i = 0; i < _shown.Count; i++)
            {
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

        static string Header(DesignChecklist checklist)
        {
            if (checklist.BlockerCount > 0)
            {
                return "CHECKLIST  " + checklist.BlockerCount + (checklist.BlockerCount == 1 ? " BLOCKER" : " BLOCKERS");
            }

            int advisories = checklist.AdvisoryCount;
            string count = (checklist.CautionCount > 0 ? checklist.CautionCount + (checklist.CautionCount == 1 ? " caution" : " cautions") : string.Empty)
                           + (checklist.CautionCount > 0 && advisories > 0 ? ", " : string.Empty)
                           + (advisories > 0 ? advisories + (advisories == 1 ? " advisory" : " advisories") : string.Empty);
            return count.Length > 0 ? "CHECKLIST  READY - " + count : "CHECKLIST  READY";
        }

        void OnLine(int index)
        {
            IReadOnlyList<ChecklistItem> items = _readouts.Model.Checklist.Items;
            if (index >= _shown.Count)
            {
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
            if (index < _shown.Count && items[_shown[index]].Id == ChecklistItemId.LooseParts)
            {
                _readouts.Commands.DeleteLoose();
            }
        }
    }
}

using System;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the part panel (vehicle-assembly UX §10) for the selected part: its figures, fill sliders per resource and the
    /// thrust limiter — previewed live while dragged (the stage figures follow; nothing is committed), one undo step on
    /// release, abandoned if the slider loses its pointer — and its actions (detach, duplicate, delete, make root, close). Refills on a selection or design change, never
    /// under a dragging slider.
    /// </summary>
    public sealed class PartPanelPresenter : IFramePresenter, IDisposable
    {
        readonly AssemblyScreenView _view;
        readonly AssemblyReadouts _readouts;
        readonly AssemblyHall _hall;
        readonly IPartDetailsQuery _details;
        readonly AssemblyPanelContext _context;

        PartPanelView _panel;
        PartDetails _shown;
        int _selectionRevision = -1, _modelRevision = -1;
        bool _dragging;

        public PartPanelPresenter(AssemblyScreenView view, AssemblyReadouts readouts, AssemblyHall hall, IPartDetailsQuery details,
            AssemblyPanelContext context)
        {
            _view = view;
            _readouts = readouts;
            _hall = hall;
            _details = details;
            _context = context;
        }

        public void Present(float frameSeconds)
        {
            if (_panel == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                Bind();
            }

            if (_dragging || (_hall.Selection.Revision == _selectionRevision && _readouts.Model.Revision == _modelRevision))
            {
                return;
            }

            _selectionRevision = _hall.Selection.Revision;
            _modelRevision = _readouts.Model.Revision;
            int selected = _hall.Selection.Selected;
            if (selected < 0 || _readouts.Model.IsPreviewing || !_details.TryDescribe(_readouts.Model.Design, selected, out PartDetails details))
            {
                if (selected < 0 || !_readouts.Model.IsPreviewing)
                {
                    _shown = null;
                    _panel.SetVisible(false);
                }

                return;
            }

            _shown = details;
            _context.Filler.Fill(_panel, details, true);
            _panel.SetVisible(true);
        }

        public void Dispose()
        {
            if (_panel == null)
            {
                return;
            }

            _panel.CloseClicked -= OnClose;
            _panel.DeleteClicked -= _hall.Commands.DeleteSelected;
            _panel.DuplicateClicked -= _hall.Commands.DuplicateSelected;
            _panel.DetachClicked -= OnDetach;
            _panel.MakeRootClicked -= OnMakeRoot;
            _panel.FillDragged -= OnFillDragged;
            _panel.FillReleased -= OnFillReleased;
            _panel.ThrustDragged -= OnThrustDragged;
            _panel.ThrustReleased -= OnThrustReleased;
            _panel.SliderCancelled -= OnSliderCancelled;
        }

        void Bind()
        {
            _panel = _view.PartPanel;
            _panel.SetVisible(false);
            _panel.CloseClicked += OnClose;
            _panel.DeleteClicked += _hall.Commands.DeleteSelected;
            _panel.DuplicateClicked += _hall.Commands.DuplicateSelected;
            _panel.DetachClicked += OnDetach;
            _panel.MakeRootClicked += OnMakeRoot;
            _panel.FillDragged += OnFillDragged;
            _panel.FillReleased += OnFillReleased;
            _panel.ThrustDragged += OnThrustDragged;
            _panel.ThrustReleased += OnThrustReleased;
            _panel.SliderCancelled += OnSliderCancelled;
        }

        void OnClose() => _hall.Commands.Select(-1);

        void OnDetach()
        {
            if (_shown != null)
            {
                _readouts.Commands.Detach(_shown.InstanceId);
            }
        }

        void OnMakeRoot()
        {
            if (_shown != null)
            {
                _readouts.Commands.MakeRoot(_shown.InstanceId);
            }
        }

        void OnFillDragged(int index, float fill)
        {
            if (_shown == null || index >= _shown.Resources.Count)
            {
                return;
            }

            _dragging = true;
            PartResourceRow row = _shown.Resources[index];
            _readouts.Commands.PreviewFill(_shown.InstanceId, row.Resource, fill);
            _panel.SetResourceReadout(index, _context.Filler.Amount(row.Capacity * fill, row.Capacity), _context.Filler.Percent(fill));
        }

        void OnFillReleased(int index, float fill)
        {
            _dragging = false;
            if (_shown != null && index < _shown.Resources.Count)
            {
                _readouts.Commands.SetFill(_shown.InstanceId, _shown.Resources[index].Resource, fill);
            }
        }

        void OnThrustDragged(float limit)
        {
            if (_shown == null)
            {
                return;
            }

            _dragging = true;
            _readouts.Commands.PreviewThrustLimit(_shown.InstanceId, limit);
            _panel.SetThrustReadout(_context.Filler.Percent(limit));
        }

        /// <summary>A drag lost its pointer: the preview ends and the panel shows the committed values again.</summary>
        void OnSliderCancelled()
        {
            _dragging = false;
            _modelRevision = -1;
            _readouts.Commands.CancelPreview();
        }

        void OnThrustReleased(float limit)
        {
            _dragging = false;
            if (_shown != null)
            {
                _readouts.Commands.SetThrustLimit(_shown.InstanceId, limit);
            }
        }
    }
}

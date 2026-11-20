using System;
using System.Collections.Generic;
using System.Text;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using UnityEngine;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the work area (vehicle-assembly UX §2.2, §4.1, §7): the height ruler along the stack and the centre glyphs
    /// (CoM wet/dry and its track, CoT with the thrust arrow, CoP — caution without control authority), projected each frame
    /// from Core's vehicle frame through the hall's layout and camera; the placement preview chip beside the ghost (mass, the
    /// affected stage's Δv and TWR before → after, or the refusal and <c>[Show adapters]</c>); the tool strip, legend, empty
    /// hint and <c>F2</c>. It redraws only when something drawn could have moved — the camera's pose revision, the viewport or
    /// panel size, the ghost, or the model, interaction or UI revision; label strings are rebuilt when their value changes.
    /// </summary>
    public sealed class OverlayPresenter : IFramePresenter, IDisposable
    {
        const int MaxRulerMetres = 400;
        const float MinTickSpacing = 3f;

        readonly AssemblyScreenView _view;
        readonly AssemblyHall _hall;
        readonly AssemblyReadouts _readouts;
        readonly AssemblyPanelContext _context;
        readonly IAdapterQuery _adapters;
        readonly ICatalogueModel _catalogue;
        readonly AssemblySettings _settings;
        readonly FormattedValue[] _markerValues = { new FormattedValue(), new FormattedValue(), new FormattedValue(), new FormattedValue() };
        readonly string[] _markerTexts = new string[4];
        readonly List<string> _rulerTexts = new List<string>();
        readonly FormattedValue _a = new FormattedValue();
        readonly FormattedValue _b = new FormattedValue();
        readonly StringBuilder _compose = new StringBuilder(96);

        OverlayView _overlay;
        int _interactionRevision = -1, _uiRevision = -1, _modelRevision = -1;
        int _drawnPose = -1, _drawnInteraction = -1, _drawnUi = -1, _drawnModel = -1;
        Vector2 _drawnPanel, _drawnViewport;
        Vector3 _drawnGhost;
        string _chipText = string.Empty, _chipReason = string.Empty, _hallText;
        bool _chipAdapters;

        public OverlayPresenter(AssemblyScreenView view, AssemblyHall hall, AssemblyReadouts readouts, AssemblyPanelContext context, IAdapterQuery adapters,
            ICatalogueModel catalogue, AssemblySettings settings)
        {
            _view = view;
            _hall = hall;
            _readouts = readouts;
            _context = context;
            _adapters = adapters;
            _catalogue = catalogue;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            if (_overlay == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                Bind();
            }

            IAssemblyInteraction interaction = _hall.Interaction;
            IAssemblyScreenModel model = _readouts.Model;
            IAssemblyUiState ui = _context.Ui;
            if (interaction.Revision != _interactionRevision || ui.Revision != _uiRevision || model.Revision != _modelRevision)
            {
                _interactionRevision = interaction.Revision;
                _uiRevision = ui.Revision;
                _modelRevision = model.Revision;
                ShowTools(interaction, ui);
                ComposeChip(interaction);
                _view.SetPanelsHidden(ui.UiHidden);
                _overlay.SetEmptyHint(!model.HasVehicle && !interaction.IsHolding);
            }

            Vector2 panel = _overlay.PanelSize;
            Vector2 viewport = _hall.Pose.ViewportSize;
            Vector3 ghost = interaction.IsHolding ? interaction.GhostPosition : Vector3.zero;
            if (_hall.Pose.PoseRevision == _drawnPose && interaction.Revision == _drawnInteraction && ui.Revision == _drawnUi
                && model.Revision == _drawnModel && panel == _drawnPanel && viewport == _drawnViewport && ghost == _drawnGhost)
            {
                return;
            }

            _drawnPose = _hall.Pose.PoseRevision;
            _drawnInteraction = interaction.Revision;
            _drawnUi = ui.Revision;
            _drawnModel = model.Revision;
            _drawnPanel = panel;
            _drawnViewport = viewport;
            _drawnGhost = ghost;
            OverlayElement overlay = _overlay.Overlay;
            overlay.Begin();
            DrawRuler(model, ui, panel, viewport);
            DrawCentres(model, ui, panel, viewport);
            overlay.Commit();
            PlaceChip(interaction, panel, viewport);
        }

        public void Dispose()
        {
            if (_overlay == null)
            {
                return;
            }

            _overlay.SymmetryClicked -= _hall.Commands.SymmetryNext;
            _overlay.SnapClicked -= _hall.Commands.ToggleAngleSnap;
            _overlay.NodesClicked -= _hall.Commands.ToggleNodesOverlay;
            _overlay.CentresClicked -= _context.UiCommands.ToggleCentresOverlay;
            _overlay.RulerClicked -= _context.UiCommands.ToggleRuler;
            _overlay.ShowAdaptersClicked -= OnShowAdapters;
        }

        void Bind()
        {
            _overlay = _view.Overlay;
            _overlay.SymmetryClicked += _hall.Commands.SymmetryNext;
            _overlay.SnapClicked += _hall.Commands.ToggleAngleSnap;
            _overlay.NodesClicked += _hall.Commands.ToggleNodesOverlay;
            _overlay.CentresClicked += _context.UiCommands.ToggleCentresOverlay;
            _overlay.RulerClicked += _context.UiCommands.ToggleRuler;
            _overlay.ShowAdaptersClicked += OnShowAdapters;
            _context.Format.Length(_settings.HallHeight, _a);
            _hallText = "HALL " + _a.Text + " " + _a.Unit;
        }

        void ShowTools(IAssemblyInteraction interaction, IAssemblyUiState ui)
        {
            _overlay.SetTools("SYM ×" + interaction.Symmetry, interaction.AngleSnap, ui.CentresOverlay, interaction.NodesOverlay, ui.Ruler);
            _compose.Clear();
            if (ui.CentresOverlay)
            {
                _compose.Append("CoM wet · CoM dry · CoT · CoP");
            }

            if (interaction.NodesOverlay || interaction.IsHolding)
            {
                _compose.Append(_compose.Length > 0 ? " · " : string.Empty).Append("free nodes");
            }

            _overlay.SetLegend(_compose.ToString());
        }

        void DrawRuler(IAssemblyScreenModel model, IAssemblyUiState ui, Vector2 panel, Vector2 viewport)
        {
            DesignGeometry geometry = _hall.Layout.Geometry;
            int root = _hall.Layout.Design.RootInstanceId;
            if (!ui.Ruler || geometry == null || root < 0)
            {
                _overlay.SetRulerLabelCount(0);
                _overlay.SetHallLabel(false, null, default);
                return;
            }

            float datum = _hall.Layout.ToScene(root, new Vector3d(0, 0, geometry.DatumZ)).y;
            int top = Mathf.Clamp(Mathf.CeilToInt((float)Math.Max(geometry.Height, 10.0) / 10f) * 10, 10, MaxRulerMetres);
            if (!Project(new Vector3(0f, datum, 0f), panel, viewport, out Vector2 bottom)
                || !Project(new Vector3(0f, datum + top, 0f), panel, viewport, out Vector2 topPoint))
            {
                _overlay.SetRulerLabelCount(0);
                return;
            }

            float x = _overlay.WorkAreaLeft + 28f;
            float hallY = Project(new Vector3(0f, datum + (float)_settings.HallHeight, 0f), panel, viewport, out Vector2 hall) ? hall.y : float.NaN;
            _overlay.Overlay.SetRuler(x, bottom.y, topPoint.y, hallY);
            bool minor = (bottom.y - topPoint.y) / top >= MinTickSpacing;
            int labels = 0;
            _overlay.SetRulerLabelCount(top / 10 + 1);
            for (int h = 0; h <= top; h++)
            {
                bool major = h % 10 == 0;
                if (!major && !minor)
                {
                    continue;
                }

                if (!Project(new Vector3(0f, datum + h, 0f), panel, viewport, out Vector2 at))
                {
                    continue;
                }

                _overlay.Overlay.AddTick(at.y, major);
                if (major)
                {
                    _overlay.SetRulerLabel(labels++, RulerText(h / 10), new Vector2(x + 13f, at.y - 7f));
                }
            }

            _overlay.SetRulerLabelCount(labels);
            _overlay.SetHallLabel(!float.IsNaN(hallY), _hallText, new Vector2(x + 13f, hallY - 15f));
        }

        void DrawCentres(IAssemblyScreenModel model, IAssemblyUiState ui, Vector2 panel, Vector2 viewport)
        {
            DesignReadout readout = model.Readout;
            int root = _hall.Layout.Design.RootInstanceId;
            if (!ui.CentresOverlay || readout == null || !model.HasVehicle || root < 0 || readout.Geometry == null)
            {
                for (int i = 0; i < 4; i++)
                {
                    _overlay.SetMarkerLabel(i, null, default);
                }

                return;
            }

            CentresReadout c = readout.Centres;
            Marker(0, OverlayGlyph.ComWet, root, c.ComWet, Vector3d.Zero, "CoM ", readout, panel, viewport, false, true);
            Marker(1, OverlayGlyph.ComDry, root, c.ComDry, Vector3d.Zero, "CoM dry ", readout, panel, viewport, false, true);
            for (int i = 0; i < c.ComTrack.Count; i++)
            {
                if (Project(_hall.Layout.ToScene(root, c.ComTrack[i].Position), panel, viewport, out Vector2 at))
                {
                    _overlay.Overlay.AddTrackPoint(at);
                    _overlay.Overlay.AddMarker(OverlayGlyph.TrackTick, at, Vector2.zero, false);
                }
            }

            Marker(2, OverlayGlyph.Cot, root, c.CentreOfThrust, c.ThrustDirection, "CoT ", readout, panel, viewport, false, c.HasThrust);
            Marker(3, OverlayGlyph.Cop, root, c.CentreOfPressure, Vector3d.Zero, "CoP ", readout, panel, viewport, !c.ControlAuthorityOk,
                c.HasCentreOfPressure);
        }

        void Marker(int index, OverlayGlyph glyph, int root, Vector3d position, Vector3d direction, string prefix, DesignReadout readout, Vector2 panel,
            Vector2 viewport, bool caution, bool shown)
        {
            if (!shown || !Project(_hall.Layout.ToScene(root, position), panel, viewport, out Vector2 at))
            {
                _overlay.SetMarkerLabel(index, null, default);
                return;
            }

            Vector2 screenDirection = Vector2.zero;
            if (direction.SqrMagnitude > 0 && Project(_hall.Layout.ToScene(root, position + direction * 5.0), panel, viewport, out Vector2 ahead))
            {
                screenDirection = ahead - at;
            }

            _overlay.Overlay.AddMarker(glyph, at, screenDirection, caution);
            if (_context.Format.Length(readout.Geometry.HeightOf(position), _markerValues[index]) || _markerTexts[index] == null)
            {
                _markerTexts[index] = prefix + _markerValues[index].Text + " " + _markerValues[index].Unit;
            }

            // Labels alternate sides so CoM and CoP never overprint.
            float dx = index % 2 == 0 ? 14f : -110f;
            _overlay.SetMarkerLabel(index, _markerTexts[index], new Vector2(at.x + dx, at.y - 7f));
        }

        void ComposeChip(IAssemblyInteraction interaction)
        {
            _chipText = string.Empty;
            _chipReason = string.Empty;
            _chipAdapters = false;
            if (!interaction.IsHolding)
            {
                return;
            }

            if (interaction.HasPreview && interaction.IsSnapped)
            {
                PlacementPreview p = interaction.Preview;
                IUnitFormatter f = _context.Format;
                _compose.Clear();
                f.Mass(p.DeltaMass, _a);
                _compose.Append(p.DeltaMass >= 0 ? "+" : string.Empty).Append(_a.Text).Append(' ').Append(_a.Unit);
                if (p.AffectedStage >= 0)
                {
                    f.DeltaV(p.DeltaVBefore, _a);
                    f.DeltaV(p.DeltaVAfter, _b);
                    _compose.Append(" · S").Append(p.AffectedStage + 1).Append(" Δv ").Append(_a.Text).Append(" → ").Append(_b.Text).Append(" m/s");
                    f.Ratio(p.TwrBefore, _a);
                    f.Ratio(p.TwrAfter, _b);
                    _compose.Append(" · TWR ").Append(_a.Text).Append(" → ").Append(_b.Text);
                }

                _chipText = _compose.ToString();
            }
            else if (interaction.TargetNode >= 0 && !interaction.TargetCheck.IsOk)
            {
                _chipReason = _readouts.Text.Mismatch(interaction.TargetCheck);
                _chipAdapters = interaction.TargetCheck.Compatibility == AttachCompatibility.WrongDiameter;
            }
        }

        void OnShowAdapters()
        {
            AttachCheck check = _hall.Interaction.TargetCheck;
            IReadOnlyList<string> ids = _adapters.AdaptersBetween(check.ParentDiameter, check.OwnDiameter);
            _context.Format.Diameter(check.ParentDiameter, _a);
            _context.Format.Diameter(check.OwnDiameter, _b);
            _compose.Clear();
            if (ids.Count == 0)
            {
                _compose.Append("No adapter in the catalogue joins ").Append(_a.Text).Append(" and ").Append(_b.Text).Append(" m");
            }
            else
            {
                _compose.Append("Adapters ").Append(_a.Text).Append(" → ").Append(_b.Text).Append(" m: ");
                for (int i = 0; i < ids.Count; i++)
                {
                    _compose.Append(i > 0 ? ", " : string.Empty).Append(_catalogue.TryGet(ids[i], out CatalogueEntry entry) ? entry.Name : ids[i]);
                }
            }

            _chipReason = _compose.ToString();
            _chipAdapters = false;
        }

        void PlaceChip(IAssemblyInteraction interaction, Vector2 panel, Vector2 viewport)
        {
            bool visible = interaction.IsHolding && (_chipText.Length > 0 || _chipReason.Length > 0)
                           && Project(interaction.GhostPosition, panel, viewport, out Vector2 at);
            if (!visible)
            {
                _overlay.SetChip(false, default, null, null, false);
                return;
            }

            Project(interaction.GhostPosition, panel, viewport, out Vector2 ghost);
            _overlay.SetChip(true, new Vector2(ghost.x + 36f, ghost.y - 18f), _chipText, _chipReason, _chipAdapters);
        }

        string RulerText(int tens)
        {
            while (_rulerTexts.Count <= tens)
            {
                _rulerTexts.Add((_rulerTexts.Count * 10).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return _rulerTexts[tens];
        }

        bool Project(Vector3 scene, Vector2 panel, Vector2 viewport, out Vector2 at)
        {
            if (!_hall.Pose.TryProjectToScreen(scene, out Vector2 screen))
            {
                at = default;
                return false;
            }

            at = PanelPoint.ToPanel(screen, viewport, panel);
            return true;
        }
    }
}

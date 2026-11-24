using System;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using UnityEngine;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Drives <see cref="LandingHudView"/> from <see cref="ILandingHudModel"/> and <see cref="IWorldSiteMark"/> (planning UX §7.1–§7.3,
    /// §7.6): the surface column (HS, TTI, LANDED with the touchdown's numbers), RDR as primary or secondary altitude, the STOP row with
    /// its graded gauge and <c>IGN in</c>, HVR, SITE, LEGS and the contact light, the cross-pointer below its height, and the site mark in
    /// the world view. Every decision is the model's; this formats and touches an element only when its text or state changed.
    /// </summary>
    public sealed class LandingHudPresenter : IFramePresenter
    {
        readonly LandingHudView _view;
        readonly ILandingHudModel _landing;
        readonly IFlightHudModel _hud;
        readonly IWorldSiteMark _site;
        readonly IUnitFormatter _format;
        readonly IViewMode _viewMode;
        readonly IEntryHudModel _entry;

        readonly FormattedValue _hs = new FormattedValue(), _tti = new FormattedValue();
        FormattedValue _rdr = new FormattedValue(), _alt = new FormattedValue();
        readonly FormattedValue _stop = new FormattedValue(), _ign = new FormattedValue(), _hvr = new FormattedValue(), _siteRange = new FormattedValue();
        readonly FormattedValue _siteSlope = new FormattedValue(), _legsLeft = new FormattedValue(), _sink = new FormattedValue();
        readonly FormattedValue _drift = new FormattedValue(), _tilt = new FormattedValue(), _markRange = new FormattedValue();

        // The layout's shipped states (FlightHud.uxml): surface rows, LANDED, the landing block, IGN, SITE and CONTACT hidden.
        bool _lastColumn, _lastLanded, _lastBlock, _lastIgn, _lastSite, _lastContact, _lastRadar, _lastCross, _lastVs, _lastStopRow = true;
        bool _lastMark;
        ReadoutLevel _lastStopLevel, _lastSlopeLevel;
        LegState _lastLegs = (LegState)(-1);
        int _lastLegCount = -1, _lastTouchdown = -1;
        string _lastBody;

        public LandingHudPresenter(LandingHudView view, ILandingHudModel landing, IFlightHudModel hud, IWorldSiteMark site, IUnitFormatter format,
            IViewMode viewMode, IEntryHudModel entry)
        {
            _entry = entry;
            _view = view;
            _landing = landing;
            _hud = hud;
            _site = site;
            _format = format;
            _viewMode = viewMode;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            PresentColumn();
            PresentAltitude();
            PresentBlock();
            PresentLegs();
            PresentCrossPointer();
            PresentSiteMark();
            PresentStay();
        }

        readonly FormattedValue _landedFor = new FormattedValue(), _elevation = new FormattedValue();
        bool _lastStay;
        long _lastPositionKey = long.MinValue, _lastSunKey = long.MinValue, _lastParentKey = long.MinValue;
        string _lastStayBody;

        /// <summary>
        /// The SURFACE block (UX return-and-entry §5.1; review N5): while landed it replaces the ORBIT block — position, Sun, the parent
        /// body, time on the surface. The RETURN and LIFT-OFF rows are a later task (left out, not placeholders). Rows rebuild only when
        /// their shown digits change.
        /// </summary>
        void PresentStay()
        {
            bool stay = _landing.HasStay;
            if (Changed(ref _lastStay, stay))
            {
                _view.SetRegionClass(LandingHudRegion.SurfaceBlock, "surface-block--none", !stay);
                _view.SetRegionClass(LandingHudRegion.OrbitBlock, "orbit-block--landed", stay);
                _lastPositionKey = _lastSunKey = _lastParentKey = long.MinValue;
            }

            if (!stay)
            {
                return;
            }

            Spatium.Core.Contact.SurfaceStayReadout s = _landing.Stay;
            if (!ReferenceEquals(_lastStayBody, _landing.StayBodyName))
            {
                _lastStayBody = _landing.StayBodyName;
                _view.SetText(LandingHudText.SurfaceBody, _lastStayBody);
            }

            if (_format.TimeTo(s.LandedFor, _landedFor))
            {
                _view.SetText(LandingHudText.SurfaceLanded, "LANDED " + _landedFor.Text);
            }

            const double Deg = 180.0 / System.Math.PI;
            // Gate S10: the ALT DATUM figure (the flight model's altitude), not a second elevation 7 m from it.
            bool elevationChanged = _format.Distance(_hud.Altitude, _elevation);
            long position = (long)System.Math.Round(s.Latitude * Deg * 100) * 100000 + (long)System.Math.Round(s.Longitude * Deg * 100);
            if (position != _lastPositionKey || elevationChanged)
            {
                _lastPositionKey = position;
                _view.SetText(LandingHudText.SurfacePosition, LandingText.SurfacePosition(s.Latitude * Deg, s.Longitude * Deg, AlertText.WithUnit(_elevation)));
            }

            // Fields far enough apart that none spills into the next (the rate in hundredths of a degree an hour stays below 10⁸).
            long sun = (long)System.Math.Round(s.SunElevation * Deg * 10) * 1_000_000_000_000L + (long)System.Math.Round(s.SunAzimuth * Deg) * 1_000_000_000L
                       + (long)System.Math.Round(s.SunElevationRate * Deg * 3600 * 100);
            if (sun != _lastSunKey)
            {
                _lastSunKey = sun;
                _view.SetText(LandingHudText.SurfaceSun, LandingText.SurfaceSun(s.SunElevation * Deg, s.SunAzimuth * Deg, s.SunElevationRate * Deg * 3600));
                _view.SetRegionClass(LandingHudRegion.SurfaceSun, "surface-line--caution", s.SunElevation < 0);
            }

            bool parent = _landing.StayParentName.Length > 0;
            long parentKey = parent
                ? (long)System.Math.Round(s.ParentElevation * Deg * 10) * 10000000 + (long)System.Math.Round(s.ParentAzimuth * Deg) * 10000
                  + (long)System.Math.Round(s.ParentPhase * 100) * 10 + (s.ParentWaxing ? 1 : 0)
                : -1;
            if (parentKey != _lastParentKey)
            {
                _lastParentKey = parentKey;
                _view.SetText(LandingHudText.SurfaceParent, parent
                    ? LandingText.SurfaceParent(_landing.StayParentName, s.ParentElevation * Deg, s.ParentAzimuth * Deg, s.ParentPhase, s.ParentWaxing)
                    : string.Empty);
            }
        }

        void PresentColumn()
        {
            bool column = _landing.SurfaceColumn && !_landing.Landed;
            if (Changed(ref _lastColumn, column))
            {
                _view.SetRegionClass(LandingHudRegion.SurfaceRows, "surface-rows--none", !column);
            }

            if (_format.Speed(_landing.HorizontalSpeed, _hs))
            {
                _view.SetText(LandingHudText.HsValue, _hs.Text);
                _view.SetText(LandingHudText.HsUnit, _hs.Unit);
            }

            if (_format.TimeTo(_landing.TimeToImpactShown, _tti))
            {
                _view.SetText(LandingHudText.TtiValue, _tti.Text);
            }

            bool vs = _landing.DescentRateCaution;
            if (Changed(ref _lastVs, vs))
            {
                _view.SetRegionClass(LandingHudRegion.VsValue, "vs--caution", vs);
            }

            bool landed = _landing.Landed;
            if (Changed(ref _lastLanded, landed))
            {
                _view.SetRegionClass(LandingHudRegion.Landed, "landed-line--none", !landed);
                _lastTouchdown = -1;
            }

            TouchdownReport report = _landing.Touchdown;
            if (landed && report != null && _landing.TouchdownSerial != _lastTouchdown)
            {
                // UX §7.6 "speed block shows LANDED" with the touchdown's numbers (Core's report).
                _lastTouchdown = _landing.TouchdownSerial;
                _format.Speed(report.SinkRate, _sink);
                _format.Speed(report.HorizontalSpeed, _drift);
                _format.Degrees(report.Tilt, _tilt);
                _view.SetText(LandingHudText.Landed, "LANDED  sink " + AlertText.WithUnit(_sink) + "\ndrift " + AlertText.WithUnit(_drift)
                    + " · tilt " + AlertText.WithUnit(_tilt));
            }
        }

        void PresentAltitude()
        {
            bool radar = _landing.RadarPrimary && !_landing.Landed;
            if (Changed(ref _lastRadar, radar))
            {
                _view.SetRegionClass(LandingHudRegion.AltitudeBlock, "altitude-block--radar", radar);
                _view.SetText(LandingHudText.RdrKey, radar ? _hud.DatumLabel : "RDR");
                // The values move between rows: fresh read-outs so both rows are rewritten (once per swap).
                _rdr = new FormattedValue();
                _alt = new FormattedValue();
            }

            if (!ReferenceEquals(_lastBody, _hud.ReferenceBodyName))
            {
                _lastBody = _hud.ReferenceBodyName;
                _view.SetText(LandingHudText.RdrBody, _lastBody);
            }

            // Primary: RDR big, ALT DATUM in the small row. Secondary: RDR in the small row (UX §7.2, the as-built TER renamed).
            double radarAltitude = _landing.SurfaceColumn ? _landing.RadarAltitude : double.NaN;
            if (_format.Distance(radarAltitude, _rdr))
            {
                _view.SetText(radar ? LandingHudText.RdrBig : LandingHudText.RdrValue, _rdr.Text);
                _view.SetText(radar ? LandingHudText.RdrBigUnit : LandingHudText.RdrUnit, _rdr.Unit);
            }

            if (radar && _format.Distance(_hud.Altitude, _alt))
            {
                _view.SetText(LandingHudText.RdrValue, _alt.Text);
                _view.SetText(LandingHudText.RdrUnit, _alt.Unit);
            }
        }

        void PresentBlock()
        {
            bool block = _hud.HasVehicle && !_hud.VehicleLost && HudColumnTable.ShowsLanding(_entry.Column) && !_landing.Ascending;
            if (Changed(ref _lastBlock, block))
            {
                _view.SetRegionClass(LandingHudRegion.LandingBlock, "landing-block--none", !block);
            }

            if (!block)
            {
                return;
            }

            bool stopRow = _landing.StopShown;
            if (Changed(ref _lastStopRow, stopRow))
            {
                _view.SetRegionClass(LandingHudRegion.StopRow, "stop-row--none", !stopRow);
            }

            // UX gate S6 blocker 1, re-run N3: one line — the clearance the full-thrust stop leaves above the terrain (RDR − STOP), signed, in
            // its own column, then the unit and the frame word the ALT block teaches: `STOP  +11.9 km RDR`; red with its shape when negative.
            if (_format.SignedDistance(_landing.StopClearance, _stop))
            {
                // Full thrust cannot stop the fall: the full gauge says it with a word, not a dash (S5 T8).
                bool beyond = double.IsNegativeInfinity(_landing.StopClearance);
                _view.SetText(LandingHudText.StopValue, beyond ? LandingText.CannotStop : _stop.Text);
                _view.SetText(LandingHudText.StopUnit, beyond ? string.Empty : _stop.Unit);
                _view.SetText(LandingHudText.StopFrame, beyond ? string.Empty : LandingText.StopFrame);
                _view.SetTextClass(LandingHudText.StopValue, "stop-value--word", beyond);
            }

            _view.SetStopGauge(stopRow ? (float)Math.Max(0.0, Math.Min(1.0, _landing.StopFraction)) : 0f);
            ReadoutLevel level = _landing.StopLevel;
            if (level != _lastStopLevel)
            {
                _lastStopLevel = level;
                _view.SetTextClass(LandingHudText.StopValue, "stop-value--caution", level == ReadoutLevel.Caution);
                _view.SetTextClass(LandingHudText.StopValue, "stop-value--warning", level == ReadoutLevel.Warning);
                _view.SetRegionClass(LandingHudRegion.StopGlyph, "stop-glyph--caution", level == ReadoutLevel.Caution);
                _view.SetRegionClass(LandingHudRegion.StopGlyph, "stop-glyph--warning", level == ReadoutLevel.Warning);
                _view.SetStopGaugeClass("stop-gauge--caution", level == ReadoutLevel.Caution);
                _view.SetStopGaugeClass("stop-gauge--warning", level == ReadoutLevel.Warning);
            }

            // The caption under the row: the latest ignition while the engine is off with an impact ahead.
            bool ign = !double.IsNaN(_landing.IgnitionIn);
            if (Changed(ref _lastIgn, ign))
            {
                _view.SetRegionClass(LandingHudRegion.StopIgnition, "stop-ign--none", !ign);
            }

            if (ign && _format.TimeTo(_landing.IgnitionIn, _ign))
            {
                _view.SetText(LandingHudText.StopIgnition, LandingText.IgnitionIn + _ign.Text);
            }

            if (_format.TimeTo(_landing.HoverTime, _hvr))
            {
                _view.SetText(LandingHudText.HvrValue, _hvr.Text);
            }

            bool site = _landing.HasSite;
            if (Changed(ref _lastSite, site))
            {
                _view.SetRegionClass(LandingHudRegion.SiteRow, "site-row--none", !site);
                _view.SetRegionClass(LandingHudRegion.SlopeRow, "site-row--none", !site);
            }

            // Re-run N3: SITE and SLOPE on their own rows (`SITE  140 km`, `SLOPE  1.2°`).
            if (site && _format.Distance(_landing.Site.Range, _siteRange))
            {
                _view.SetText(LandingHudText.SiteValue, LandingText.SiteRange(_landing.Site.Range, AlertText.WithUnit(_siteRange)));
            }

            if (site && _format.Degrees(_landing.Site.Slope, _siteSlope))
            {
                _view.SetText(LandingHudText.SlopeValue, LandingText.Slope(_siteSlope.Text));
            }

            ReadoutLevel slope = _landing.SiteSlopeLevel;
            if (slope != _lastSlopeLevel)
            {
                _lastSlopeLevel = slope;
                _view.SetTextClass(LandingHudText.SlopeValue, "site-value--caution", slope == ReadoutLevel.Caution);
                _view.SetTextClass(LandingHudText.SlopeValue, "site-value--warning", slope == ReadoutLevel.Warning);
            }

            bool contact = _landing.Contact || _landing.Landed;
            if (Changed(ref _lastContact, contact))
            {
                _view.SetRegionClass(LandingHudRegion.ContactChip, "contact-chip--none", !contact);
            }
        }

        void PresentLegs()
        {
            var legs = _landing.Legs;
            if (legs.Count != _lastLegCount)
            {
                _lastLegCount = legs.Count;
                _view.SetLegCount(legs.Count);
            }

            for (int i = 0; i < legs.Count; i++)
            {
                LegReadout leg = legs[i];
                _view.SetLeg(i, Glyph(leg.State), (float)leg.Azimuth, (float)leg.Extension);
            }

            LegState summary = _landing.LegsSummary;
            bool moving = summary == LegState.Deploying || summary == LegState.Stowing;
            bool changed = summary != _lastLegs;
            changed |= moving && _format.TimeTo(_landing.LegsSecondsLeft, _legsLeft);
            if (changed)
            {
                _lastLegs = summary;
                string word = legs.Count == 0 ? "none" : LandingText.LegsWord(summary);
                _view.SetText(LandingHudText.LegsWord, moving ? word + " " + _legsLeft.Text : word);
            }
        }

        /// <summary>The LEGS glyph for a leg state (UX §7.2: tick, ring at 50 %, ring, filled, X).</summary>
        static LegGlyph Glyph(LegState state)
        {
            switch (state)
            {
                case LegState.Stowed: return LegGlyph.Stowed;
                case LegState.Stowing:
                case LegState.Deploying: return LegGlyph.Moving;
                case LegState.Down: return LegGlyph.Down;
                case LegState.Loaded: return LegGlyph.Loaded;
                default: return LegGlyph.Bottomed;
            }
        }

        void PresentCrossPointer()
        {
            bool cross = _landing.CrossPointer && !_viewMode.MapOpen;
            if (Changed(ref _lastCross, cross))
            {
                _view.SetCrossPointerVisible(cross);
            }

            if (cross)
            {
                // Square-root scale to the full scale (the LM's X-pointer): fine near zero, still on the dial at ±full scale.
                double scale = _landing.CrossPointerScale;
                _view.SetCrossPointer(Root(_landing.ForwardSpeed / scale), Root(_landing.LateralSpeed / scale));
            }
        }

        static float Root(double fraction) => (float)(Math.Sign(fraction) * Math.Sqrt(Math.Min(1.0, Math.Abs(fraction))));

        /// <summary>The site label stays left of the right column and above the flight cluster (fractions of the panel).</summary>
        const float SiteLabelRight = 0.82f, SiteLabelBottom = 0.78f;

        void PresentSiteMark()
        {
            bool shown = _site.Visible && !_viewMode.MapOpen && _hud.HasVehicle && !_hud.VehicleLost;
            if (Changed(ref _lastMark, shown))
            {
                _view.SetSiteShown(shown);
            }

            if (!shown)
            {
                return;
            }

            Vector2 panel = _view.PanelSize;
            Vector2 screen = _site.ScreenSize;
            if (panel.x <= 0 || screen.x <= 0)
            {
                return;
            }

            float k = panel.y / screen.y;
            var at = new Vector2(_site.ScreenPosition.x * panel.x / screen.x, panel.y - _site.ScreenPosition.y * k);
            _view.SetSiteMark(at, _site.FootprintPixels * k, _site.ReachPixels * k);
            _view.SetSiteDropLine(_site.DropLine, new Vector2(_site.DropTop.x * panel.x / screen.x, panel.y - _site.DropTop.y * k));
            // Review N11: the label kept clear of the HUD's blocks (the right column and the bottom cluster).
            _view.SetSiteLabelBounds(panel.x * SiteLabelRight, panel.y * SiteLabelBottom);
            if (_format.Distance(_site.Range, _markRange))
            {
                _view.SetSiteLabel("SITE " + AlertText.WithUnit(_markRange));
            }
        }

        static bool Changed(ref bool last, bool now)
        {
            if (last == now)
            {
                return false;
            }

            last = now;
            return true;
        }
    }
}

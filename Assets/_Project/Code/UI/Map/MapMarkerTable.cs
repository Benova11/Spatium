using Spatium.Core.Planning;
using Spatium.Gameplay.Map;
using Spatium.UI.Elements;
using Spatium.UI.Hud;

namespace Spatium.UI.Map
{
    /// <summary>The map marker kinds' one table (split from <see cref="MapOverlayPresenter"/>, S5 T5): glyph, style class, label priority.</summary>
    static class MapMarkerTable
    {
        // The marker kinds' one table: glyph, style class, label priority (flight-HUD UX §3.3, planning UX §3.5, §8).
        public static MapGlyph Glyph(in MapMarker marker) => marker.Kind switch
        {
            MapMarkerKind.Vehicle => MapGlyph.Vehicle,
            MapMarkerKind.Apoapsis => MapGlyph.Apoapsis,
            MapMarkerKind.Periapsis => MapGlyph.Periapsis,
            MapMarkerKind.Impact => MapGlyph.Impact,
            MapMarkerKind.ReferenceChange => MapGlyph.PatchPoint,
            MapMarkerKind.Node => marker.State == (int)ManoeuvreNodeState.Imminent || marker.State == (int)ManoeuvreNodeState.Burning ? MapGlyph.NodeImminent
                : marker.State == (int)ManoeuvreNodeState.Invalid ? MapGlyph.NodeInvalid : MapGlyph.Node,
            MapMarkerKind.ClosestApproach => MapGlyph.Diamond,
            MapMarkerKind.AscendingNode => MapGlyph.TriangleUp,
            MapMarkerKind.DescendingNode => MapGlyph.TriangleDown,
            MapMarkerKind.Hover => MapGlyph.Dot,
            MapMarkerKind.Site => MapGlyph.Site,
            MapMarkerKind.EntryInterface => MapGlyph.PatchPoint,
            MapMarkerKind.Splash => MapGlyph.Site,
            MapMarkerKind.ShadowEntry => MapGlyph.Eclipse,
            MapMarkerKind.ShadowExit => MapGlyph.Eclipse,
            MapMarkerKind.SignalLoss => MapGlyph.SignalFlag,
            MapMarkerKind.SignalAcquisition => MapGlyph.SignalFlag,
            _ => MapGlyph.None,
        };

        public static string StyleOf(in MapMarker marker) => marker.Kind switch
        {
            MapMarkerKind.Vehicle => "marker--vehicle",
            MapMarkerKind.Impact => "marker--impact",
            MapMarkerKind.Body => "marker--body",
            MapMarkerKind.Node => PlanningText.StateClass((ManoeuvreNodeState)marker.State),
            MapMarkerKind.ClosestApproach => "marker--target",
            MapMarkerKind.TargetGhost => "marker--ghost",
            MapMarkerKind.AscendingNode => "marker--relative",
            MapMarkerKind.DescendingNode => "marker--relative",
            MapMarkerKind.GridRing => "marker--grid",
            MapMarkerKind.Site => "marker--target",
            MapMarkerKind.EntryInterface => "marker--planned",
            MapMarkerKind.Splash => marker.Emphasised ? "marker--caution" : "marker--target",
            MapMarkerKind.ShadowEntry or MapMarkerKind.ShadowExit or MapMarkerKind.SignalLoss or MapMarkerKind.SignalAcquisition => "marker--systems",
            _ => marker.Planned ? "marker--planned" : "marker--apsis",
        };

        /// <summary>UX §8: vehicle &gt; impact &gt; selected/next node &gt; SOI points &gt; CA &gt; Pe at target &gt; Ap/Pe &gt; bodies &gt; AN/DN &gt; other nodes.</summary>
        public static int Priority(in MapMarker marker) => marker.Kind switch
        {
            MapMarkerKind.Vehicle => 0,
            MapMarkerKind.Impact => 1,
            MapMarkerKind.Site => 2,
            MapMarkerKind.Splash => 2,
            MapMarkerKind.EntryInterface => 3,
            MapMarkerKind.Node => marker.Emphasised ? 2 : 10,
            MapMarkerKind.ReferenceChange => 3,
            MapMarkerKind.TargetGhost => 4,
            MapMarkerKind.ClosestApproach => 4,
            MapMarkerKind.Periapsis => marker.Emphasised ? 5 : 6,
            MapMarkerKind.Apoapsis => 6,
            // UX living-vehicle §3: below Ap/Pe (ties go to the earlier marker: the apsides come first), above bodies.
            MapMarkerKind.ShadowEntry or MapMarkerKind.ShadowExit or MapMarkerKind.SignalLoss or MapMarkerKind.SignalAcquisition => 6,
            MapMarkerKind.Body => 7,
            MapMarkerKind.AscendingNode => 8,
            MapMarkerKind.DescendingNode => 8,
            _ => 11,
        };
    }
}

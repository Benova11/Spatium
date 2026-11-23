using System;
using System.Collections.Generic;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// What the hint triggers read, one frame's facts from Core and the read models (<see cref="HintFeed"/> fills it): plain values, so the
    /// trigger table is a pure function of them. Bodies by display name; empty for none.
    /// </summary>
    public struct HintConditions
    {
        /// <summary>The active vehicle was destroyed (every hint clears; none starts).</summary>
        public bool VehicleLost;

        /// <summary>Standing on the pad, not launched.</summary>
        public bool OnPad;

        /// <summary>Landed after launch on a body without air (the Moon).</summary>
        public bool LandedAirless;

        /// <summary>The reference body now.</summary>
        public string ReferenceBody;

        /// <summary>The body the selected node's RESULT enters (its node-panel prediction); empty without a node or an entry.</summary>
        public string NodeEntryBody;

        /// <summary>The body the current path enters; empty without an entry.</summary>
        public string PathEntryBody;

        /// <summary>The last body the vehicle was in a closed orbit around or landed on after launch (Earth's parking orbit, then the Moon).</summary>
        public string OrbitedBody;

        /// <summary>Seconds to the path's entry interface (NaN without one).</summary>
        public double TimeToInterface;

        /// <summary>The return-coast hint waits until the interface is at least this far ahead, s.</summary>
        public double ReturnCoastAhead;

        /// <summary>Engines produce thrust now.</summary>
        public bool Thrusting;

        /// <summary>The corridor gauge shows (the entry column's, or the node panel's for a node with an entry).</summary>
        public bool CorridorShown;

        /// <summary>The PREP checklist shows (EI − 30 min).</summary>
        public bool PrepShown;

        /// <summary>The entry column is up (the entry regime: never the pad or a powered ascent).</summary>
        public bool EntryRegime;

        /// <summary>The air has taken hold inside the interface (0.05 g, the CAPTURE moment).</summary>
        public bool Captured;

        /// <summary>Down after the flight (splashed or landed).</summary>
        public bool Down;

        /// <summary>ENTRY predicts a skip-out (the skip cue).</summary>
        public bool SkipPredicted;

        /// <summary>The drogues are packed and inside their envelope now.</summary>
        public bool DrogueInEnvelope;
    }

    /// <summary>One hint's rule: the event that shows it, and the phase it belongs to (it clears when that ends).</summary>
    public readonly struct HintRule
    {
        public HintRule(HintKind kind, Func<HintConditions, bool> trigger, Func<HintConditions, bool> holds)
        {
            Kind = kind;
            Trigger = trigger;
            Holds = holds;
        }

        public HintKind Kind { get; }

        /// <summary>The explicit event or condition that shows the hint (once per save).</summary>
        public Func<HintConditions, bool> Trigger { get; }

        /// <summary>While true the hint may stay (up to its lifetime); false is the phase change that clears it.</summary>
        public Func<HintConditions, bool> Holds { get; }
    }

    /// <summary>
    /// The hint triggers (UX return-and-entry §14; UX gate B2), one table in the spec's order: each hint keyed on its exact event, never
    /// on "first shown" — the TEI hint on a node whose RESULT leaves one body for another's air (not the TLI plan's free return), the
    /// return coast once Earth-bound after orbiting another body (not at the Moon's SOI on the way in), 0.05 g at ENTRY's capture (never
    /// at lift-off or after a burn-up), the drogues inside their envelope under ENTRY (never on the pad). No hint starts with the vehicle
    /// lost. Pure: the facts arrive as <see cref="HintConditions"/>.
    /// </summary>
    public static class HintRules
    {
        /// <summary>The table, in the spec's order (the first to fire in a frame wins).</summary>
        public static readonly IReadOnlyList<HintRule> All = new[]
        {
            new HintRule(HintKind.Pad, c => c.OnPad, c => c.OnPad),
            new HintRule(HintKind.FirstLanded, c => c.LandedAirless, c => c.LandedAirless),
            new HintRule(HintKind.FirstReturnNode, ReturnNode, ReturnNode),
            new HintRule(HintKind.FirstCorridorGauge, c => c.CorridorShown && !c.Down, c => c.CorridorShown && !c.Down),
            new HintRule(HintKind.FirstReturnCoast, ReturnCoast, c => Has(c.PathEntryBody) && !c.Thrusting),
            new HintRule(HintKind.EntryPrep, c => c.PrepShown, c => c.PrepShown),
            new HintRule(HintKind.Capture, c => c.EntryRegime && c.Captured && !c.Thrusting && !c.Down, c => c.EntryRegime && c.Captured && !c.Down),
            new HintRule(HintKind.SkipCue, c => c.EntryRegime && c.SkipPredicted && !c.Down, c => c.EntryRegime && !c.Down),
            new HintRule(HintKind.DrogueSafe, c => c.EntryRegime && c.Captured && c.DrogueInEnvelope && !c.Down, c => c.DrogueInEnvelope && !c.Down),
        };

        /// <summary>The rule for <paramref name="kind"/>.</summary>
        public static HintRule Of(HintKind kind)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Kind == kind)
                {
                    return All[i];
                }
            }

            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        /// <summary>A node whose RESULT enters another body's air than the one orbited now (TEI from the Moon), not one that comes back (TLI's free return).</summary>
        static bool ReturnNode(HintConditions c) => Has(c.NodeEntryBody) && c.NodeEntryBody != c.ReferenceBody && !c.Down;

        /// <summary>Coasting on a path into another body's air than the last one orbited, a good way out (after TEI; not on the way in).</summary>
        static bool ReturnCoast(HintConditions c) =>
            Has(c.PathEntryBody) && Has(c.OrbitedBody) && c.OrbitedBody != c.PathEntryBody && !c.Thrusting && c.TimeToInterface > c.ReturnCoastAhead;

        static bool Has(string body) => !string.IsNullOrEmpty(body);
    }
}

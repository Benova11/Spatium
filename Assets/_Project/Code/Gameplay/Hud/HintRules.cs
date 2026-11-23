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
        /// <summary>The active vehicle was destroyed or its crew lost (every hint clears; none starts).</summary>
        public bool VehicleLost;

        /// <summary>The warp rate now (a hint starts only at or below the hint warp limit, UX gate B2 as built in S6 T6).</summary>
        public double WarpRate;

        /// <summary>Standing on the pad, not launched.</summary>
        public bool OnPad;

        /// <summary>The pad's TARGET block has a launch window (the pad hint names <c>;</c>).</summary>
        public bool PadHasWindow;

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

        /// <summary>The target γ of the corridor the gauge shows (the entry column's, else the node's), rad; NaN for none.</summary>
        public double GaugeCorridorTarget;

        /// <summary>The target γ of the current path's corridor, rad; NaN for none.</summary>
        public double PathCorridorTarget;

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

        /// <summary>The drogues' Mach and dynamic-pressure (Pa) limits; NaN without drogues.</summary>
        public double DrogueMaxMach, DrogueMaxDynamicPressure;

        /// <summary>The vehicle's systems (<see cref="HintSystemsFacts"/>, Core's read-outs).</summary>
        public HintSystemsState Systems;

        /// <summary>The flight has an autosave other than the launch's (§13 #7: the first, at the orbit reached).</summary>
        public bool Autosaved;

        /// <summary>The player turned the hints off (settings, UX §12): every hint clears, none starts — none is spent meanwhile.</summary>
        public bool Muted;
    }

    /// <summary>The living vehicle's facts the §13 hints read (Core's read-outs, gathered by <see cref="HintSystemsFacts"/>).</summary>
    public struct HintSystemsState
    {
        /// <summary>After lift-off, coasting, with solar wings aboard all stowed and the sensed acceleration under their load limit (they could deploy now).</summary>
        public bool WingsStowedCoast;

        /// <summary>The body whose shadow the vehicle is in; empty when sunlit.</summary>
        public string ShadowBody;

        /// <summary>The body hiding every station (loss of signal behind it); empty with a link or no occulter.</summary>
        public string LosBehindBody;

        /// <summary>The dead-band is no longer AUTO (the player changed it).</summary>
        public bool DeadBandSet;

        /// <summary>CO2 removal has stopped with a crew aboard.</summary>
        public bool RemovalStopped;

        /// <summary>The deployed wings, sunlit, give under half their output (the Sun along their booms: sin ψ &lt; 0.5).</summary>
        public bool WingsUnderHalf;

        /// <summary>The jettison confirm is armed on a drop that leaves the capsule's battery short of its recovery (Core's verdict).</summary>
        public bool EarlyJettisonArmed;

        /// <summary>The quoted numbers, each from its home: the tightest and the coasting dead-band (rad) and the tight one's cost in coasting
        /// holds; the CO2 rise with nothing removing it (Pa/s); the capsule's recovery wait (s).</summary>
        public double TightDeadBand, CoastingDeadBand, TightCostRatio, CarbonDioxideRise, RecoveryWait;
    }

    /// <summary>The numbers and body a hint quotes (Core's), chosen by its rule when it is shown.</summary>
    public readonly struct HintQuote
    {
        public HintQuote(double value, double value2 = double.NaN, string body = "", double value3 = double.NaN)
        {
            Value3 = value3;
            Value = value;
            Value2 = value2;
            Body = body ?? string.Empty;
        }

        public static HintQuote None => new HintQuote(double.NaN);

        public double Value { get; }
        public double Value2 { get; }
        public double Value3 { get; }
        public string Body { get; }
    }

    /// <summary>One hint's rule: the event that shows it, the phase it belongs to (it clears when that ends) and what it quotes.</summary>
    public readonly struct HintRule
    {
        public HintRule(HintKind kind, Func<HintConditions, bool> trigger, Func<HintConditions, bool> holds, Func<HintConditions, HintQuote> quote = null)
        {
            Kind = kind;
            Trigger = trigger;
            Holds = holds;
            Quote = quote ?? (_ => HintQuote.None);
        }

        public HintKind Kind { get; }

        /// <summary>The explicit event or condition that shows the hint (once per flight).</summary>
        public Func<HintConditions, bool> Trigger { get; }

        /// <summary>While true the hint may stay (up to its lifetime); false is the phase change that clears it.</summary>
        public Func<HintConditions, bool> Holds { get; }

        /// <summary>The numbers and body the hint quotes, taken when it is shown.</summary>
        public Func<HintConditions, HintQuote> Quote { get; }
    }

    /// <summary>
    /// The hint triggers (UX return-and-entry §14; UX gate B2; living vehicle §13), one table in the spec's order: each hint keyed on its exact
    /// event, never on "first shown" — the TEI hint on a node whose RESULT leaves one body for another's air (not the TLI plan's free return),
    /// the return coast once Earth-bound after orbiting another body (not at the Moon's SOI on the way in), 0.05 g at ENTRY's capture (never
    /// at lift-off or after a burn-up), the drogues inside their envelope under ENTRY (never on the pad); the systems hints on Core's read-outs
    /// (wings stowed on a coast, in a body's shadow, LOS behind a body, the dead-band off AUTO, CO2 removal stopped, landed with the wings
    /// along the Sun). No hint starts with the vehicle lost. Each rule also names what its hint quotes (the one table of both). Pure: the
    /// facts arrive as <see cref="HintConditions"/>.
    /// </summary>
    public static class HintRules
    {
        /// <summary>The table, in the spec's order (the first to fire in a frame wins).</summary>
        public static readonly IReadOnlyList<HintRule> All = new[]
        {
            new HintRule(HintKind.Pad, c => c.OnPad, c => c.OnPad, c => new HintQuote(c.PadHasWindow ? 1 : 0)),
            new HintRule(HintKind.FirstLanded, c => c.LandedAirless, c => c.LandedAirless),
            new HintRule(HintKind.FirstReturnNode, ReturnNode, ReturnNode),
            new HintRule(HintKind.FirstCorridorGauge, c => c.CorridorShown && !c.Down, c => c.CorridorShown && !c.Down,
                c => new HintQuote(c.GaugeCorridorTarget)),
            new HintRule(HintKind.FirstReturnCoast, ReturnCoast, c => Has(c.PathEntryBody) && !c.Thrusting, c => new HintQuote(c.PathCorridorTarget)),
            new HintRule(HintKind.EntryPrep, c => c.PrepShown, c => c.PrepShown),
            new HintRule(HintKind.Capture, c => c.EntryRegime && c.Captured && !c.Thrusting && !c.Down, c => c.EntryRegime && c.Captured && !c.Down),
            new HintRule(HintKind.SkipCue, c => c.EntryRegime && c.SkipPredicted && !c.Down, c => c.EntryRegime && !c.Down),
            new HintRule(HintKind.DrogueSafe, c => c.EntryRegime && c.Captured && c.DrogueInEnvelope && !c.Down, c => c.DrogueInEnvelope && !c.Down,
                c => new HintQuote(c.DrogueMaxMach, c.DrogueMaxDynamicPressure)),
            // Living vehicle §13 (#7, the first autosave, S6 T6b).
            new HintRule(HintKind.WingsStowed, c => c.Systems.WingsStowedCoast, c => c.Systems.WingsStowedCoast),
            new HintRule(HintKind.FirstShadow, c => Has(c.Systems.ShadowBody), c => Has(c.Systems.ShadowBody), c => new HintQuote(double.NaN, double.NaN, c.Systems.ShadowBody)),
            new HintRule(HintKind.FirstLosBehindBody, c => Has(c.Systems.LosBehindBody), c => Has(c.Systems.LosBehindBody),
                c => new HintQuote(double.NaN, double.NaN, c.Systems.LosBehindBody)),
            new HintRule(HintKind.FirstDeadBand, c => c.Systems.DeadBandSet, c => true,
                c => new HintQuote(c.Systems.TightDeadBand, c.Systems.TightCostRatio, string.Empty, c.Systems.CoastingDeadBand)),
            new HintRule(HintKind.LandedWingsLow, c => c.LandedAirless && c.Systems.WingsUnderHalf, c => c.LandedAirless),
            new HintRule(HintKind.CarbonDioxideRemovalStopped, c => c.Systems.RemovalStopped, c => c.Systems.RemovalStopped,
                c => new HintQuote(c.Systems.CarbonDioxideRise)),
            new HintRule(HintKind.FirstAutosave, c => c.Autosaved && !c.OnPad, c => !c.OnPad),
            new HintRule(HintKind.EarlyJettison, c => c.Systems.EarlyJettisonArmed, c => !c.Down, c => new HintQuote(c.Systems.RecoveryWait)),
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

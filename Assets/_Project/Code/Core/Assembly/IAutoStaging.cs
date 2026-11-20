using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The auto-staging rule (UX §6.2, as built). Segments are the parts between decouplers; depth is the tree distance
    /// from the command part (the highest control priority; the root when there is none). Because the simulation runs one
    /// activation at a time (no in-stage delays yet), each action gets its own activation, in this order:
    /// <list type="number">
    /// <item>ignite the engines of every segment with no stack decoupler beyond it (core and strap-ons);</item>
    /// <item>release the clamps;</item>
    /// <item>each separating decoupler set, deepest first (a symmetry set shares one): separate, then ignite the engines of
    /// the segment it leaves at the bottom that are not lit yet;</item>
    /// <item>jettisons (fairings) right after the first stack separation's activations (at the end if there is none);</item>
    /// <item>parachutes last. Legs and panels are not staged.</item>
    /// </list>
    /// For LV-1 this gives its shipped list: boosters, clamps, interstage, upper engine, fairing. Only connected parts are staged.
    /// </summary>
    public interface IAutoStaging
    {
        /// <summary>The auto stage list for <paramref name="design"/> (conditions <see cref="StageCondition.Auto"/>).</summary>
        IReadOnlyList<DesignStage> Build(VehicleDesign design);
    }
}

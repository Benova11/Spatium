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

        /// <summary>
        /// The payload marker auto-staging proposes for <paramref name="stages"/> of <paramref name="design"/> (brief §A, S4 T4): the
        /// last activation that lights an engine or releases a clamp below the payload — in a segment holding no payload hardware
        /// (<see cref="IPayloadHardware"/>: a landing leg, a crewed command module, a heat shield) and deeper from the command part
        /// than the deepest payload part (so a service engine above the lander stays the payload's): the stages below the first
        /// part that is not ascent hardware are the ascent's. A design with no payload hardware: "all stages"
        /// (<see cref="Vehicles.VehicleBlueprint.AllStages"/>); payload hardware but no such activation: none.
        /// </summary>
        int ProposeAscentStageLimit(VehicleDesign design, IReadOnlyList<DesignStage> stages);
    }
}

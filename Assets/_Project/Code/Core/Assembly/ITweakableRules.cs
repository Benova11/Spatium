using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The valid range of each tweakable (the one home: the editor refuses values outside it, a loaded craft file is brought
    /// inside it). A fill is 0..1 of a tank the part has; a thrust limit runs from the part's engines' highest minimum
    /// throttle to 1.
    /// </summary>
    public interface ITweakableRules
    {
        /// <summary>True if <paramref name="partId"/> has a tank of <paramref name="resource"/>.</summary>
        bool HasTank(string partId, ResourceId resource);

        /// <summary>The lowest thrust limit <paramref name="partId"/> accepts (its engines' highest minimum throttle); false without an engine.</summary>
        bool TryGetMinimumThrustLimit(string partId, out double minimum);

        /// <summary>
        /// <paramref name="part"/>'s tweakables brought into range: a fill clamped to 0..1 (a non-finite one: full) and dropped
        /// for a resource the part has no tank of; a thrust limit clamped to its range (non-finite: 1; without an engine: 1).
        /// A part the catalog lacks keeps finite values clamped to 0..1. Each change is added to <paramref name="repairs"/>.
        /// </summary>
        PartTweaks Sanitise(DesignPart part, List<TweakableRepair> repairs);
    }
}

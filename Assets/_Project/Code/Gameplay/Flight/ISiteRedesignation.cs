using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>The pilot's landing-site redesignation (planning UX §7.5), for the arrow keys and for scripted runs.</summary>
    public interface ISiteRedesignation
    {
        /// <summary>The last redesignation's result.</summary>
        RedesignationResult Last { get; }

        /// <summary>
        /// Moves the active vehicle's site <paramref name="downrange"/> m along the approach and <paramref name="crossrange"/> m to its
        /// left through Core's descent commands; a refusal is announced on the alert line.
        /// </summary>
        RedesignationResult Redesignate(double downrange, double crossrange);
    }
}

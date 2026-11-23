using System;
using Spatium.Services.Settings;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// The graphics quality tiers the player chooses between (living-vehicle UX §12; S6 T6b): Low, Medium, High as tier assets (rules §13:
    /// quality scales by data). The settings' choice picks one; nothing branches on which.
    /// </summary>
    public sealed class GraphicsQualityTiers
    {
        readonly GraphicsQualityTier[] _tiers;

        /// <param name="tiers">Low, Medium, High, in <see cref="QualityChoice"/>'s order.</param>
        public GraphicsQualityTiers(GraphicsQualityTier[] tiers)
        {
            if (tiers == null || tiers.Length != Enum.GetValues(typeof(QualityChoice)).Length)
            {
                throw new ArgumentException("one tier per quality choice (Low, Medium, High)", nameof(tiers));
            }

            _tiers = tiers;
        }

        public GraphicsQualityTier Tier(QualityChoice choice) => _tiers[(int)choice];
    }
}

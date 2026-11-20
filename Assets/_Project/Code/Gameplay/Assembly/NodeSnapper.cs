using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The snap rule (UX §4.1 step 2): the ghost snaps to the nearest compatible free node within a screen-space radius of
    /// the pointer; nodes behind the camera never count; an incompatible node in reach is reported only when no compatible
    /// one is. A pure function over the candidates' screen positions (testable without a scene).
    /// </summary>
    public static class NodeSnapper
    {
        /// <summary>The choice for <paramref name="pointer"/> among <paramref name="candidates"/>, within <paramref name="radiusPixels"/>.</summary>
        public static SnapChoice Choose(IReadOnlyList<SnapCandidate> candidates, Vector2 pointer, float radiusPixels)
        {
            float limit = radiusPixels * radiusPixels;
            float bestCompatible = float.MaxValue, bestIncompatible = float.MaxValue;
            int compatible = -1, incompatible = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                SnapCandidate candidate = candidates[i];
                if (!candidate.InFront)
                {
                    continue;
                }

                float distance = (candidate.ScreenPosition - pointer).sqrMagnitude;
                if (distance > limit)
                {
                    continue;
                }

                if (candidate.Compatible)
                {
                    if (distance < bestCompatible)
                    {
                        bestCompatible = distance;
                        compatible = i;
                    }
                }
                else if (distance < bestIncompatible)
                {
                    bestIncompatible = distance;
                    incompatible = i;
                }
            }

            return new SnapChoice(compatible, compatible >= 0 ? -1 : incompatible);
        }
    }
}

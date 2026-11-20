using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="ITweakableRules"/>, over the part catalog's tank and engine modules. A placeholder for a missing
    /// part (<see cref="IMissingParts"/>) counts as unknown: its recorded fills are kept for when the part comes back.
    /// </summary>
    public sealed class TweakableRules : ITweakableRules
    {
        readonly IPartCatalog _parts;
        readonly IMissingParts _missing;

        public TweakableRules(IPartCatalog parts, IMissingParts missing)
        {
            _parts = parts;
            _missing = missing;
        }

        public bool HasTank(string partId, ResourceId resource)
        {
            if (!_parts.TryGet(partId ?? string.Empty, out PartDefinition definition))
            {
                return false;
            }

            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is TankModuleDefinition tank && tank.Resource == resource)
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryGetMinimumThrustLimit(string partId, out double minimum)
        {
            minimum = 0;
            bool hasEngine = false;
            if (!_parts.TryGet(partId ?? string.Empty, out PartDefinition definition))
            {
                return false;
            }

            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is EngineModuleDefinition engine)
                {
                    minimum = hasEngine ? System.Math.Max(minimum, engine.MinThrottle) : engine.MinThrottle;
                    hasEngine = true;
                }
            }

            return hasEngine;
        }

        public PartTweaks Sanitise(DesignPart part, List<TweakableRepair> repairs)
        {
            PartTweaks tweaks = part.Tweaks;
            bool known = _parts.TryGet(part.PartId ?? string.Empty, out _) && !_missing.IsMissing(part.PartId);
            bool changed = false;
            var fills = new List<ResourceFill>(tweaks.Fills.Count);
            for (int i = 0; i < tweaks.Fills.Count; i++)
            {
                ResourceFill fill = tweaks.Fills[i];
                if (known && !HasTank(part.PartId, fill.Resource))
                {
                    repairs.Add(new TweakableRepair(part.InstanceId, fill.Resource, fill.Fraction, double.NaN));
                    changed = true;
                    continue;
                }

                double fraction = Clamp(fill.Fraction, 0, 1, 1);
                if (!fraction.Equals(fill.Fraction))
                {
                    repairs.Add(new TweakableRepair(part.InstanceId, fill.Resource, fill.Fraction, fraction));
                    changed = true;
                }

                fills.Add(new ResourceFill(fill.Resource, fraction));
            }

            double limit = tweaks.ThrustLimit;
            if (!known)
            {
                limit = Clamp(limit, 0, 1, 1);
            }
            else
            {
                limit = TryGetMinimumThrustLimit(part.PartId, out double minimum) ? Clamp(limit, minimum, 1, 1) : 1;
            }

            if (!limit.Equals(tweaks.ThrustLimit))
            {
                repairs.Add(new TweakableRepair(part.InstanceId, default, tweaks.ThrustLimit, limit));
                changed = true;
            }

            return changed ? new PartTweaks(fills, limit, tweaks.PreviewDeployed) : tweaks;
        }

        /// <summary><paramref name="value"/> within <paramref name="low"/>..<paramref name="high"/>; <paramref name="fallback"/> when not finite.</summary>
        static double Clamp(double value, double low, double high, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }

            return value < low ? low : value > high ? high : value;
        }
    }
}

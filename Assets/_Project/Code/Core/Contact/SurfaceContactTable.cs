using System;
using System.Collections.Generic;
using Spatium.Core.Terrain;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The one table of hull touchdown limits by <see cref="SurfaceKind"/> (M5 brief §G; a new kind is a row, no switch elsewhere).
    /// Every kind needs a row.
    /// </summary>
    public sealed class SurfaceContactTable
    {
        readonly SurfaceContactLimits[] _rows;

        public SurfaceContactTable(IReadOnlyList<SurfaceContactLimits> rows)
        {
            _rows = new SurfaceContactLimits[Enum.GetValues(typeof(SurfaceKind)).Length];
            for (int i = 0; rows != null && i < rows.Count; i++)
            {
                _rows[(int)rows[i].Kind] = rows[i];
            }

            for (int i = 0; i < _rows.Length; i++)
            {
                if (_rows[i] == null)
                {
                    throw new ArgumentException($"Surface kind {(SurfaceKind)i} has no contact limits.", nameof(rows));
                }
            }
        }

        /// <summary>
        /// The defaults for any hull without its own data (<c>Vehicles.HullImpactModuleDefinition</c>): <b>land</b> (and the pad) — hard
        /// above 3 m/s (the legs' level limit), destroyed above 5 m/s (T10 review: a crew vehicle's structure does not survive a 12 m/s hull
        /// impact; 5 m/s (U)); <b>water</b> — hard above 11 m/s, destroyed above 15 m/s (M5 brief §G).
        /// </summary>
        public static SurfaceContactTable Default => new SurfaceContactTable(new[]
        {
            new SurfaceContactLimits(SurfaceKind.Land, 3.0, 5.0),
            new SurfaceContactLimits(SurfaceKind.Water, 11.0, 15.0),
            new SurfaceContactLimits(SurfaceKind.Pad, 3.0, 5.0),
        });

        public SurfaceContactLimits For(SurfaceKind kind)
        {
            int index = (int)kind;
            return index >= 0 && index < _rows.Length ? _rows[index] : _rows[(int)SurfaceKind.Land];
        }
    }
}

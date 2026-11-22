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
        /// The design values (M5 brief §G; (U)): <b>land</b> (and the pad) — a hull ≤ 4 m/s lands, 4–9 m/s is hard (crew injury risk;
        /// Soyuz cuts ~7 m/s to ~2 m/s with soft-landing rockets), above 9 m/s it is destroyed; <b>water</b> — ≤ 11 m/s splashes down
        /// (Apollo ≈ 9–10 m/s on three mains, ≈ 10.5 on two), 11–15 m/s is a hard splashdown, above 15 m/s it is destroyed.
        /// </summary>
        public static SurfaceContactTable Default => new SurfaceContactTable(new[]
        {
            new SurfaceContactLimits(SurfaceKind.Land, 4.0, 9.0),
            new SurfaceContactLimits(SurfaceKind.Water, 11.0, 15.0),
            new SurfaceContactLimits(SurfaceKind.Pad, 4.0, 9.0),
        });

        public SurfaceContactLimits For(SurfaceKind kind)
        {
            int index = (int)kind;
            return index >= 0 && index < _rows.Length ? _rows[index] : _rows[(int)SurfaceKind.Land];
        }
    }
}

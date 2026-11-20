using System;
using System.Collections.Generic;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// A coefficient tabulated against Mach number (immutable data): linear between points, held flat beyond the ends.
    /// </summary>
    public sealed class MachTable
    {
        readonly double[] _mach;
        readonly double[] _value;

        /// <param name="mach">Mach numbers, strictly ascending (at least one).</param>
        /// <param name="values">The coefficient at each Mach number.</param>
        public MachTable(IReadOnlyList<double> mach, IReadOnlyList<double> values)
        {
            if (mach == null || values == null || mach.Count == 0 || mach.Count != values.Count)
            {
                throw new ArgumentException("A Mach table needs matching, non-empty Mach and value lists.");
            }

            _mach = new double[mach.Count];
            _value = new double[mach.Count];
            for (int i = 0; i < mach.Count; i++)
            {
                if (i > 0 && !(mach[i] > mach[i - 1]))
                {
                    throw new ArgumentException("Mach numbers must ascend.", nameof(mach));
                }

                _mach[i] = mach[i];
                _value[i] = values[i];
            }
        }

        /// <summary>The tabulated Mach numbers.</summary>
        public IReadOnlyList<double> Mach => _mach;

        /// <summary>The coefficient at each tabulated Mach number.</summary>
        public IReadOnlyList<double> Values => _value;

        /// <summary>The coefficient at <paramref name="mach"/>.</summary>
        public double At(double mach)
        {
            int last = _mach.Length - 1;
            if (mach <= _mach[0])
            {
                return _value[0];
            }

            if (mach >= _mach[last])
            {
                return _value[last];
            }

            int i = 0;
            while (mach > _mach[i + 1])
            {
                i++;
            }

            double f = (mach - _mach[i]) / (_mach[i + 1] - _mach[i]);
            return _value[i] + (_value[i + 1] - _value[i]) * f;
        }
    }
}

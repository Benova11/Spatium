using System;
using System.Globalization;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A double as its raw IEEE-754 bits in 16 lower-case hex digits (S6 T5; M6 brief §7 invariant 1): bit-exact for every value — ±0,
    /// denormals, ±∞, and NaN with its payload (no canonicalisation: the state's NaN "not set" markers come back as they were) — with no
    /// culture, no shortest-round-trip formatting and no runtime's parser in the way (Mono, IL2CPP and .NET format and parse decimals
    /// differently; bits are bits). Smaller than G17 text too (18 bytes quoted against up to 24). Floats likewise in 8 digits.
    /// </summary>
    public static class DoubleBits
    {
        /// <summary>The 16-digit hex of <paramref name="value"/>'s bits.</summary>
        public static string Format(double value) => BitConverter.DoubleToInt64Bits(value).ToString("x16", CultureInfo.InvariantCulture);

        /// <summary>Reads 16 hex digits back into the double with exactly those bits; false for anything else.</summary>
        public static bool TryParse(string text, out double value)
        {
            value = 0;
            if (text == null || text.Length != 16 || !ulong.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong bits))
            {
                return false;
            }

            value = BitConverter.Int64BitsToDouble(unchecked((long)bits));
            return true;
        }

        /// <summary>The 8-digit hex of a float's bits.</summary>
        public static string Format(float value) => BitConverter.ToInt32(BitConverter.GetBytes(value), 0).ToString("x8", CultureInfo.InvariantCulture);

        /// <summary>Reads 8 hex digits back into the float with exactly those bits.</summary>
        public static bool TryParse(string text, out float value)
        {
            value = 0;
            if (text == null || text.Length != 8 || !uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint bits))
            {
                return false;
            }

            value = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
            return true;
        }
    }
}

using System.Globalization;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// The key a design's own parts are named under (gate-4 S3): a stable 64-bit hash (FNV-1a, written out here — not
    /// <c>GetHashCode</c>, so it is the same on every machine, run and save) of what the sheet asks for — per stage the diameter, the
    /// tank length, the engine and its count; the payload; the fairing — and of what the structure rule made of it: per part its
    /// instance, its template, its dry mass and its limits, bit for bit. The sheet's name is left out: it changes no part. The same
    /// sheet under the same rule gives the same key; a design that differs in any of those figures gives another, so a part id that
    /// carries the key ("<c>template@key-instance</c>") names one set of properties, whatever catalogues are merged or saved together.
    /// </summary>
    static class SheetDesignKey
    {
        const ulong Offset = 14695981039346656037UL, Prime = 1099511628211UL;

        public static string Of(IRocketSheet sheet, SheetPlan plan)
        {
            ulong hash = Offset;
            hash = Add(hash, sheet.Stages.Count);
            for (int k = 0; k < sheet.Stages.Count; k++)
            {
                SheetStage stage = sheet.Stages[k];
                hash = Add(hash, stage.Diameter);
                hash = Add(hash, stage.TankLength);
                hash = Add(hash, stage.EngineId);
                hash = Add(hash, stage.EngineCount);
            }

            hash = Add(hash, sheet.PayloadMass);
            hash = Add(hash, sheet.FairingId);
            for (int i = 0; i < plan.Slots.Count; i++)
            {
                SheetSlot slot = plan.Slots[i];
                PartDefinition part = slot.Sized.Part;
                StructuralLimits limits = part.Structure;
                hash = Add(hash, slot.Id);
                hash = Add(hash, slot.Template.Id);
                hash = Add(hash, part.DryMass);
                hash = Add(hash, limits.MaxCompression);
                hash = Add(hash, limits.MaxTension);
                hash = Add(hash, limits.MaxShear);
                hash = Add(hash, limits.MaxBending);
                hash = Add(hash, limits.MaxTorsion);
                hash = Add(hash, limits.PressurePreload);
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>The id of instance <paramref name="instance"/> of <paramref name="templateId"/> in the design of <paramref name="key"/>.</summary>
        public static string PartId(string templateId, string key, int instance) =>
            templateId + "@" + key + "-" + instance.ToString(CultureInfo.InvariantCulture);

        static ulong Add(ulong hash, ulong value)
        {
            for (int b = 0; b < 8; b++)
            {
                hash = (hash ^ (value & 0xff)) * Prime;
                value >>= 8;
            }

            return hash;
        }

        static ulong Add(ulong hash, int value) => Add(hash, (ulong)(long)value);

        static ulong Add(ulong hash, double value) => Add(hash, (ulong)System.BitConverter.DoubleToInt64Bits(value));

        /// <summary>The string's UTF-16 units, then its length (so "ab","c" and "a","bc" differ).</summary>
        static ulong Add(ulong hash, string text)
        {
            text = text ?? string.Empty;
            for (int i = 0; i < text.Length; i++)
            {
                hash = (hash ^ (byte)text[i]) * Prime;
                hash = (hash ^ (byte)(text[i] >> 8)) * Prime;
            }

            return Add(hash, text.Length);
        }
    }
}

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The vehicle-name rules (UX §11; one home for the editor's rename, the craft library and the flow's stock copies): 1–48
    /// characters after trimming, the default name of a new design, and copy names <c>"&lt;name&gt; copy"</c>,
    /// <c>"&lt;name&gt; copy 2"</c>, … with the original cut so the whole stays within the limit.
    /// </summary>
    public static class DesignNames
    {
        /// <summary>Longest vehicle name, characters.</summary>
        public const int MaxLength = 48;

        /// <summary>A new design's name.</summary>
        public const string Untitled = "Untitled vehicle";

        /// <summary>What a copy's name adds.</summary>
        public const string CopySuffix = " copy";

        /// <summary><paramref name="name"/> trimmed (empty for null).</summary>
        public static string Normalise(string name) => name?.Trim() ?? string.Empty;

        /// <summary>True if the trimmed <paramref name="name"/> is 1–<see cref="MaxLength"/> characters.</summary>
        public static bool IsValid(string name)
        {
            int length = Normalise(name).Length;
            return length >= 1 && length <= MaxLength;
        }

        /// <summary>
        /// The <paramref name="n"/>-th copy name of <paramref name="name"/> (1: <c>"&lt;name&gt; copy"</c>, then
        /// <c>"&lt;name&gt; copy n"</c>), the original cut to fit <see cref="MaxLength"/>; <see cref="Untitled"/> stands in for
        /// an empty name.
        /// </summary>
        public static string Copy(string name, int n)
        {
            string original = Normalise(name);
            if (original.Length == 0)
            {
                original = Untitled;
            }

            string suffix = n <= 1 ? CopySuffix : CopySuffix + " " + n;
            int room = System.Math.Max(0, MaxLength - suffix.Length);
            return (original.Length > room ? original.Substring(0, room).TrimEnd() : original) + suffix;
        }
    }
}

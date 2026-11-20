namespace Spatium.Services.Runtime
{
    /// <summary>Where the game flow goes after boot (<c>-spatium-start entry|assembly|sandbox</c>; default <see cref="Entry"/>).</summary>
    public enum StartScreen
    {
        /// <summary>The entry screen: assemble, fly a stock vehicle, quit.</summary>
        Entry = 0,

        /// <summary>The assembly hall with the last edited or a new design.</summary>
        Assembly = 1,

        /// <summary>The sandbox, on the pad with the default stock vehicle.</summary>
        Sandbox = 2,
    }
}

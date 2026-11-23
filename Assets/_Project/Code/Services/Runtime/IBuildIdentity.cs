namespace Spatium.Services.Runtime
{
    /// <summary>
    /// Which build and platform this process is, read once (S6 T5): a save records both, and a save from another build or platform loads
    /// but is not expected to continue step-for-step identically (M6 brief §7 invariant 8: bit-exact on the same build and platform only).
    /// </summary>
    public interface IBuildIdentity
    {
        /// <summary>The game's version and this build's id (<c>0.5.2+&lt;build guid&gt;</c>; <c>+editor</c> in the editor).</summary>
        string Build { get; }

        /// <summary>The runtime platform and process architecture (<c>OSXPlayer/Arm64</c>).</summary>
        string Platform { get; }
    }
}

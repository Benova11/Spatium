namespace Spatium.Core.Terrain
{
    /// <summary>
    /// Turns the project's height-grid bytes (SHG1, written by <c>tools/art/lola_convert.py</c>) into a <see cref="HeightGrid"/>.
    /// A pure transform of an array: the engine side loads the bytes (asset service), Core reads no files.
    /// </summary>
    public interface IHeightGridDecoder
    {
        /// <summary>
        /// Decodes <paramref name="data"/>, checking its datum against <paramref name="referenceRadius"/> (the body's radius,
        /// m; heights are above it). Throws <see cref="System.FormatException"/> on a malformed or mismatched grid.
        /// </summary>
        HeightGrid Decode(byte[] data, double referenceRadius);
    }
}

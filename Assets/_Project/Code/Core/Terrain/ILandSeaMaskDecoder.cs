namespace Spatium.Core.Terrain
{
    /// <summary>Decodes a land/sea mask's bytes into Core data (pure; safe off the main thread).</summary>
    public interface ILandSeaMaskDecoder
    {
        /// <summary>The mask the bytes hold; throws <see cref="System.FormatException"/> when they are not one.</summary>
        LandSeaMask Decode(byte[] data);
    }
}

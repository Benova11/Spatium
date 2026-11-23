using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>Where the terrain finds a body's land/sea mask; a body without one is all land.</summary>
    public interface ILandSeaMaskSource
    {
        bool TryGet(BodyId body, out LandSeaMask mask);
    }
}

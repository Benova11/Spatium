using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>The loader's side: registers a decoded mask (on the main thread, between steps).</summary>
    public interface ILandSeaMaskRegistry
    {
        void Register(BodyId body, LandSeaMask mask);
    }
}

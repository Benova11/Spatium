using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>Presentation data per body (sky profile, map colour, HUD labels), looked up by Core id.</summary>
    public interface IBodyPresentationCatalog
    {
        CelestialBodyAsset Get(BodyId id);
    }
}

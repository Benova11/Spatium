using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Gameplay.Space
{
    /// <summary>Moves the origin. One caller per frame: the session's focus presenter.</summary>
    public interface IFloatingOriginControl
    {
        void Set(BodyId body, Vector3d position, double time);
    }
}

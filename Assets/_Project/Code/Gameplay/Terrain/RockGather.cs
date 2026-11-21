using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// When the rock scatter is gathered again (pure; <see cref="RockPresenter"/>'s rule): on another body, after the camera has
    /// moved more than the refresh distance since the last gather, or whenever the rocks were hidden in between (they come back
    /// gathered round wherever the camera is then).
    /// </summary>
    public sealed class RockGather
    {
        Vector3d _at;
        BodyId _on;

        /// <summary>Where the last gather was anchored, body-fixed, m.</summary>
        public Vector3d Anchor => _at;

        /// <summary>True when the scatter must be gathered again for a camera at <paramref name="camera"/> (body-fixed, m).</summary>
        public bool Due(BodyId body, Vector3d camera, double refresh) =>
            body != _on || (camera - _at).SqrMagnitude > refresh * refresh;

        /// <summary>A gather was made here.</summary>
        public void Gathered(BodyId body, Vector3d camera)
        {
            _on = body;
            _at = camera;
        }

        /// <summary>The rocks were hidden: the next frame that shows them gathers afresh.</summary>
        public void Hidden() => _on = BodyId.None;
    }
}

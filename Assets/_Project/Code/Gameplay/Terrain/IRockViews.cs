using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>The pool of rock renderers (rules §7): a fixed set of shadow-casting mesh renderers, posed or hidden each frame; destroyed with the scope.</summary>
    public interface IRockViews
    {
        /// <summary>Shows rock <paramref name="index"/> with a mesh and material at a scene pose and size.</summary>
        void Show(int index, Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale);

        /// <summary>Hides every rock from <paramref name="first"/> on.</summary>
        void HideFrom(int first);
    }
}

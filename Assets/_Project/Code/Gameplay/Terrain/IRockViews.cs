using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The pool of rock renderers (rules §7): shadow-casting mesh renderers under one root. The root is posed every frame (the
    /// scatter's anchor through the floating origin); each rock's pose relative to it is set only when the scatter is gathered.
    /// Destroyed with the scope.
    /// </summary>
    public interface IRockViews
    {
        /// <summary>Makes hidden renderers until <paramref name="count"/> exist (session start).</summary>
        void Warm(int count);

        /// <summary>Poses the root every rock hangs from.</summary>
        void SetRoot(Vector3 position, Quaternion rotation);

        /// <summary>Shows rock <paramref name="index"/> with a mesh and material at a pose relative to the root and a size.</summary>
        void Show(int index, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation, Vector3 scale);

        /// <summary>Hides every rock from <paramref name="first"/> on.</summary>
        void HideFrom(int first);
    }
}

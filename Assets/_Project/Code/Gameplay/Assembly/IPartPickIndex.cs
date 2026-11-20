namespace Spatium.Gameplay.Assembly
{
    /// <summary>Maps a pick collider back to the placed part it belongs to (no component lookups in the pointer path).</summary>
    public interface IPartPickIndex
    {
        /// <summary>The live part view whose pick collider has <paramref name="colliderInstanceId"/>.</summary>
        bool TryGetPart(int colliderInstanceId, out AssemblyPartView view);
    }
}

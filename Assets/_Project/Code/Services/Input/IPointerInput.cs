namespace Spatium.Services.Input
{
    /// <summary>The pointer over the sandbox (map picking, the node gizmo), wrapped (rules §10).</summary>
    public interface IPointerInput
    {
        /// <summary>The pointer for this frame.</summary>
        PointerFrame Read();
    }
}

namespace Spatium.Core.Assembly
{
    /// <summary>Which parts an edit of a placed part applies to (UX §10: the symmetry set; <c>Alt</c>: this part).</summary>
    public enum EditScope
    {
        /// <summary>The part and every part of its symmetry group.</summary>
        SymmetrySet = 0,
        /// <summary>This part alone (it leaves its symmetry group when the edit is a move).</summary>
        ThisPart = 1,
    }
}

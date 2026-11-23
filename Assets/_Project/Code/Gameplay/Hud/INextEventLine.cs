using Spatium.Core.Planning;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The HUD's <c>next:</c> line under the warp ladder (UX gate B3): Core's rule over this frame's read models.</summary>
    public interface INextEventLine
    {
        /// <summary>What the line names and the time to it (<see cref="NextEventLineKind.None"/>: no line).</summary>
        NextEventLine Line { get; }
    }
}

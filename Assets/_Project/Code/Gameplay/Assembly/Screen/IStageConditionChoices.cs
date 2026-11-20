using System.Collections.Generic;
using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>The conditions a stage's read-outs can be given under (UX §6.1 conditions chip), in the selector's order.</summary>
    public interface IStageConditionChoices
    {
        /// <summary>The choices, in the selector's order.</summary>
        IReadOnlyList<StageCondition> All { get; }

        /// <summary>The index of <paramref name="condition"/> among the choices; −1 when it is not one of them.</summary>
        int IndexOf(StageCondition condition);
    }
}

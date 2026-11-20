using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IStageConditionChoices"/>
    /// <remarks>
    /// Auto, the launch body's sea level, vacuum, the Moon's surface. The one table of them; the UI words each by its
    /// <see cref="StageConditionKind"/> and body.
    /// </remarks>
    public sealed class StageConditionChoices : IStageConditionChoices
    {
        /// <summary>The second body a stage can be read at (the reference mission lands on it).</summary>
        public static readonly BodyId Moon = new BodyId("moon");

        readonly StageCondition[] _choices;

        public StageConditionChoices(AssemblySettings settings)
        {
            _choices = new[]
            {
                StageCondition.Auto,
                StageCondition.Surface(settings.LaunchBody),
                StageCondition.Vacuum(settings.LaunchBody),
                StageCondition.Surface(Moon),
            };
        }

        /// <summary>The choices, in the selector's order.</summary>
        public IReadOnlyList<StageCondition> All => _choices;

        /// <summary>The index of <paramref name="condition"/> among the choices; −1 when it is not one of them.</summary>
        public int IndexOf(StageCondition condition)
        {
            for (int i = 0; i < _choices.Length; i++)
            {
                if (_choices[i].Equals(condition))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

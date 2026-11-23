namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// <c>Esc</c> steps back one layer at a time (planning UX §9: field → selection → menu): before the flight menu opens, a layer that has
    /// something to let go of (a selected node on the map) lets go of it instead. A text field holding the keys never sees Esc reach here.
    /// </summary>
    public interface IEscapeStep
    {
        /// <summary>Lets go of the innermost selection; true when there was one (the menu then stays shut this press).</summary>
        bool TryStepBack();
    }

    /// <summary>The layers <c>Esc</c> steps back through, innermost first (the mission summary, then the map's selection): one table.</summary>
    public sealed class EscapeSteps : IEscapeStep
    {
        readonly IEscapeStep[] _steps;

        public EscapeSteps(params IEscapeStep[] steps)
        {
            _steps = steps;
        }

        public bool TryStepBack()
        {
            for (int i = 0; i < _steps.Length; i++)
            {
                if (_steps[i].TryStepBack())
                {
                    return true;
                }
            }

            return false;
        }
    }
}

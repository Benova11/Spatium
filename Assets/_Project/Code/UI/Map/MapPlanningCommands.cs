using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;

namespace Spatium.UI.Map
{
    /// <summary>What the map's planning UI commands, as one dependency: the plan, the map focus and the map's interaction (card selection).</summary>
    public sealed class MapPlanningCommands
    {
        public MapPlanningCommands(IPlanningCommands planning, IMapFocus focus, IMapInteraction interaction, IViewMode view)
        {
            Planning = planning;
            Focus = focus;
            Interaction = interaction;
            View = view;
        }

        public IPlanningCommands Planning { get; }
        public IMapFocus Focus { get; }

        /// <summary>The map interaction: hover, gizmo and the selected body (read and commanded).</summary>
        public IMapInteraction Interaction { get; }

        public IViewMode View { get; }
    }
}

using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;

namespace Spatium.UI.Map
{
    /// <summary>What the map's planning UI commands, as one dependency: the plan, the map focus, the map's interaction (card selection) the flight computer (<c>[Execute G]</c>) and the alert line.</summary>
    public sealed class MapPlanningCommands
    {
        public MapPlanningCommands(IPlanningCommands planning, IMapFocus focus, IMapInteraction interaction, IViewMode view, IAutopilot autopilot, IAlertSink alerts)
        {
            Alerts = alerts;
            Autopilot = autopilot;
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

        /// <summary>The flight computer: the node panel's <c>[Execute G]</c> engages EXEC.</summary>
        public IAutopilot Autopilot { get; }

        /// <summary>The alert line: a refused site edit (DESCENT flying the site) says why.</summary>
        public IAlertSink Alerts { get; }
    }
}

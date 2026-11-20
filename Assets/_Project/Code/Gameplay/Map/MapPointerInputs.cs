using Spatium.Gameplay.Ui;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Map
{
    /// <summary>The map interaction's pointer side as one dependency: the pointer and what the UI keeps for itself.</summary>
    public sealed class MapPointerInputs
    {
        public MapPointerInputs(IPointerInput pointer, IUiGate ui)
        {
            Pointer = pointer;
            Ui = ui;
        }

        public IPointerInput Pointer { get; }

        /// <summary>A pointer over a HUD or overlay panel does not reach the map; keys typed into a field are not planning keys.</summary>
        public IUiGate Ui { get; }
    }
}

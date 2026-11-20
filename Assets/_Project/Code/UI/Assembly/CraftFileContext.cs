using Spatium.Gameplay.Flow;
using Spatium.Services.Runtime;
using Spatium.Services.Time;

namespace Spatium.UI.Assembly
{
    /// <summary>What a craft file is stamped with, as one dependency: the wall clock (file times), the game's version, and the default name of a new design.</summary>
    public sealed class CraftFileContext
    {
        public CraftFileContext(IWallClock clock, IAppVersion version, GameFlowConfig flow)
        {
            Clock = clock;
            Version = version;
            Flow = flow;
        }

        public IWallClock Clock { get; }

        public IAppVersion Version { get; }

        /// <summary>The flow's settings (the new-design name, one home).</summary>
        public GameFlowConfig Flow { get; }
    }
}

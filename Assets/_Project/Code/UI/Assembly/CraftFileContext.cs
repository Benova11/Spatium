using Spatium.Services.Runtime;
using Spatium.Services.Time;

namespace Spatium.UI.Assembly
{
    /// <summary>What a craft file is stamped with, as one dependency: the wall clock (file times) and the game's version.</summary>
    public sealed class CraftFileContext
    {
        public CraftFileContext(IWallClock clock, IAppVersion version)
        {
            Clock = clock;
            Version = version;
        }

        public IWallClock Clock { get; }

        public IAppVersion Version { get; }
    }
}

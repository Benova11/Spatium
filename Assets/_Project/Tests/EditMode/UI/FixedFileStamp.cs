using System;
using Spatium.Services.Runtime;
using Spatium.Services.Time;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>A fixed wall clock and game version for craft files written in tests.</summary>
    public sealed class FixedFileStamp : IWallClock, IAppVersion
    {
        public DateTime UtcNow => new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

        public string Version => "0.0.0-test";
    }
}

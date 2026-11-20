using System;

namespace Spatium.Services.Time
{
    /// <inheritdoc cref="IWallClock"/>
    public sealed class SystemWallClock : IWallClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}

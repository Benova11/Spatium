using System;

namespace Spatium.Services.Time
{
    /// <summary>The calendar time now, UTC, wrapped (rules §10). File metadata and UI only — never an input to the simulation (rules §11.5).</summary>
    public interface IWallClock
    {
        DateTime UtcNow { get; }
    }
}

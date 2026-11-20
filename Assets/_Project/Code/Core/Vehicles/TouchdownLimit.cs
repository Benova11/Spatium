using System;

namespace Spatium.Core.Vehicles
{
    /// <summary>The touchdown limits a landing exceeded (flags; <see cref="None"/> within limits).</summary>
    [Flags]
    public enum TouchdownLimit
    {
        None = 0,
        SinkRate = 1,
        HorizontalSpeed = 2,
        Slope = 4,
        LegBottomed = 8,
        LegOverloaded = 16,
    }
}

using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The max-Q case on the lift-off mass state (<see cref="IMaxQTrim"/>).</summary>
    public sealed class MaxQState
    {
        public MaxQState(IReadOnlyList<PartForceRecord> records, double aeroMoment, double gimbalMoment, double trim)
        {
            Records = records ?? Array.Empty<PartForceRecord>();
            AeroMoment = aeroMoment;
            GimbalMoment = gimbalMoment;
            Trim = trim;
        }

        /// <summary>Aerodynamic records plus the lift-off engines' thrust at the trimmed gimbal (vehicle frame).</summary>
        public IReadOnlyList<PartForceRecord> Records { get; }
        /// <summary>The destabilising aerodynamic pitching moment about the CoM, N·m (negative: stabilising).</summary>
        public double AeroMoment { get; }
        /// <summary>The pitching moment the engines' gimbals give at full deflection, N·m.</summary>
        public double GimbalMoment { get; }
        /// <summary>The gimbal deflection that holds attitude, −1..1 of the range (±1 when it cannot).</summary>
        public double Trim { get; }
    }
}

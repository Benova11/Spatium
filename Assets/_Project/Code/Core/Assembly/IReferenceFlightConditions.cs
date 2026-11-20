using Spatium.Core.Aerodynamics;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// An <see cref="IFlightConditions"/> that answers with one set condition wherever the vehicle is: it feeds the flight's
    /// own <see cref="AerodynamicsPhase"/> a reference case (the composition root builds that phase instance on it).
    /// </summary>
    public interface IReferenceFlightConditions : IFlightConditions
    {
        /// <summary>The condition every later <see cref="IFlightConditions.For"/> answers with.</summary>
        void Set(in FlightConditions conditions);
    }
}

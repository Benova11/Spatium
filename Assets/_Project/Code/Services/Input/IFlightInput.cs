namespace Spatium.Services.Input
{
    /// <summary>The flight controls, wrapped (rules §10): only the implementation references the Input System.</summary>
    public interface IFlightInput
    {
        FlightInputFrame Read();
    }
}

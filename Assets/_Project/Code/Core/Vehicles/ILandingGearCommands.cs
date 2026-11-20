namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The landing-gear command (the flight input's <c>U</c> later; the descent program's auto-deploy): sets every leg of a
    /// vehicle moving toward deployed or stowed from the simulation time given (the caller passes the universe time, so the
    /// result is the same whenever between steps it is issued). A leg already moving reverses from where it is.
    /// </summary>
    public interface ILandingGearCommands
    {
        void Deploy(VehicleState vehicle, double time);

        void Stow(VehicleState vehicle, double time);
    }
}

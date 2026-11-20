namespace Spatium.Services.Input
{
    /// <summary>Camera controls, wrapped (rules §10).</summary>
    public interface ICameraInput
    {
        CameraInputFrame Read();
    }
}

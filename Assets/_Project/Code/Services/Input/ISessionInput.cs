namespace Spatium.Services.Input
{
    /// <summary>Warp, view and pause controls, wrapped (rules §10).</summary>
    public interface ISessionInput
    {
        SessionInputFrame Read();
    }
}

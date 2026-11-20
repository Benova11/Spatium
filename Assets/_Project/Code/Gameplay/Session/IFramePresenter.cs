namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// One step of presenting a frame after the simulation has advanced. Presenters run in the explicit order
    /// written out in the sandbox scope (focus → origin → sky → vehicles → camera → UI), never by Unity's
    /// script execution order.
    /// </summary>
    public interface IFramePresenter
    {
        void Present(float frameSeconds);
    }
}

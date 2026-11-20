namespace Spatium.Services.Commands
{
    /// <summary>The app's boot sequence. Its own contract, so nothing else is injected in its place.</summary>
    public interface IInitializeCommand : IAsyncCommand
    {
    }
}

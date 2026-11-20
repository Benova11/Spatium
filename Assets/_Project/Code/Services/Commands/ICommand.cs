namespace Spatium.Services.Commands
{
    /// <summary>A synchronous unit of work with no result.</summary>
    public interface ICommand
    {
        void Execute();
    }
}

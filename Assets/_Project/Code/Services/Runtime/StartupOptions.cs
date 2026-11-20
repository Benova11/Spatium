namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IStartupOptions"/>
    /// <remarks>Plain values: the composition root reads the command line once (<see cref="StartupOptionsParser"/>) and builds this.</remarks>
    public sealed class StartupOptions : IStartupOptions
    {
        public StartupOptions(StartScreen startAt)
        {
            StartAt = startAt;
        }

        public StartScreen StartAt { get; }
    }
}

namespace Spatium.Gameplay.Flow
{
    /// <summary>The request the assembly hall was opened with. Read by the hall's startup commands.</summary>
    public interface IAssemblyRequestSource
    {
        /// <summary>The current assembly request; set by the game flow before the assembly scene loads.</summary>
        AssemblyRequest CurrentAssembly { get; }
    }
}

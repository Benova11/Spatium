namespace Spatium.Services.Input
{
    /// <summary>
    /// The assembly hall's controls, wrapped (rules §10). Its own action map: flight keys (<c>Space</c>, <c>Z</c>, <c>X</c>,
    /// <c>/</c>, <c>F10</c>) do nothing here (vehicle-assembly UX spec §5).
    /// </summary>
    public interface IAssemblyInput
    {
        /// <summary>This frame's intents. Read once per frame by the hall's input presenter.</summary>
        AssemblyInputFrame Read();
    }
}

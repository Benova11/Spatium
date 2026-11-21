using System.Text;
using Spatium.Gameplay.Terrain;

namespace Spatium.EditorTools.Dev
{
    /// <summary>Dev reader of the terrain presenter's state for capture logs: patches drawn per level, built, in flight and asked for.</summary>
    public static class TerrainDiagnostics
    {
        public static string Describe(TerrainPresenter terrain)
        {
            int deepest = 0;
            var perLevel = new int[24];
            foreach (TerrainPatchKey key in terrain.Drawn)
            {
                deepest = System.Math.Max(deepest, key.Level);
                perLevel[key.Level]++;
            }

            var levels = new StringBuilder();
            for (int i = 0; i <= deepest; i++)
            {
                levels.Append(i == 0 ? "" : ",").Append(perLevel[i]);
            }

            return $"drawn={terrain.Drawn.Count} deepest=L{deepest} built={terrain.BuiltCount} building={terrain.BuildingCount} " +
                   $"requested={terrain.RequestedCount} per level: {levels}";
        }
    }
}

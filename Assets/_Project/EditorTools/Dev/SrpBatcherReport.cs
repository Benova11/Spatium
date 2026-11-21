using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Dev tool, headless: logs whether a shader's passes are SRP-batcher compatible (the shader inspector's "SRP Batcher" line,
    /// which batch mode cannot show) through the editor's own internal query. Run:
    /// <c>tools/art/unity-run.sh Spatium.EditorTools.Dev.SrpBatcherReport.Run</c>.
    /// </summary>
    public static class SrpBatcherReport
    {
        static readonly string[] Shaders = { "Spatium/Terrain/Regolith", "HDRP/Lit" };

        public static void Run()
        {
            MethodInfo query = typeof(ShaderUtil).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .FirstOrDefault(m => m.Name.Contains("SRPBatcherCompatibility"));
            if (query == null)
            {
                Debug.Log("SrpBatcherReport: this editor has no SRP batcher compatibility query.");
                return;
            }

            Debug.Log($"SrpBatcherReport: using ShaderUtil.{query.Name}({string.Join(", ", query.GetParameters().Select(p => p.ParameterType.Name))})");
            foreach (string name in Shaders)
            {
                Shader shader = Shader.Find(name);
                if (shader == null)
                {
                    Debug.Log($"SrpBatcherReport: {name} not found");
                    continue;
                }

                ParameterInfo[] parameters = query.GetParameters();
                object[] args = parameters.Length switch
                {
                    1 => new object[] { shader },
                    2 => new object[] { shader, 0 },
                    _ => new object[] { shader, 0, 0 },
                };
                object result = query.Invoke(null, args);
                Debug.Log($"SrpBatcherReport: {name}: {result} (0 = compatible)");
            }
        }
    }
}

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The triangle list every terrain patch shares (pure; built once per resolution): the grid, wound clockwise seen from above
    /// (Unity's front face; the scene's axis swap keeps the physical orientation, so this is clockwise in Core too), and the
    /// skirts, double-sided, between each pair of
    /// neighbouring edge vertices and the skirt vertices under them (layout: <see cref="HeightFieldPatchBuilder"/>).
    /// </summary>
    public static class TerrainPatchIndices
    {
        /// <summary>The indices for patches of <paramref name="resolution"/> cells per side.</summary>
        public static ushort[] Build(int resolution)
        {
            int n = resolution, row = n + 1;
            int perimeter = 4 * n;
            var indices = new ushort[6 * n * n + 12 * perimeter];
            int k = 0;
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                    indices[k++] = (ushort)a; indices[k++] = (ushort)c; indices[k++] = (ushort)b;
                    indices[k++] = (ushort)b; indices[k++] = (ushort)c; indices[k++] = (ushort)d;
                }
            }

            int skirt = row * row;
            for (int e = 0; e < perimeter; e++)
            {
                int f = (e + 1) % perimeter;
                HeightFieldPatchBuilder.Perimeter(e, n, out int ie, out int je);
                HeightFieldPatchBuilder.Perimeter(f, n, out int jf0, out int jf1);
                int top0 = je * row + ie, top1 = jf1 * row + jf0;
                int low0 = skirt + e, low1 = skirt + f;
                indices[k++] = (ushort)top0; indices[k++] = (ushort)low0; indices[k++] = (ushort)top1;
                indices[k++] = (ushort)top1; indices[k++] = (ushort)low0; indices[k++] = (ushort)low1;
                indices[k++] = (ushort)top0; indices[k++] = (ushort)top1; indices[k++] = (ushort)low0;
                indices[k++] = (ushort)top1; indices[k++] = (ushort)low1; indices[k++] = (ushort)low0;
            }

            return indices;
        }
    }
}

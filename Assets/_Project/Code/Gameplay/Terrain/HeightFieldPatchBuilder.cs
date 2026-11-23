using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainPatchBuilder"/>
    /// <remarks>
    /// Layout (shared by every patch, <see cref="TerrainPatchIndices"/>): the (n + 1)² grid row by row (index j·(n + 1) + i,
    /// i along s), then the 4n skirt vertices, one under each edge vertex in perimeter order (bottom edge left to right, right
    /// edge upwards, top edge right to left, left edge downwards). A skirt hangs <see cref="TerrainMeshShape.SkirtPerCell"/>
    /// cells plus the sphere's sagitta over a cell below its edge vertex, which covers the step to a neighbour one level coarser.
    /// </remarks>
    public sealed class HeightFieldPatchBuilder : ITerrainPatchBuilder
    {
        /// <summary>
        /// The widest span, in cells, between vertices whose horizon is marched (the rest interpolated). 8 drew the interpolation's
        /// triangles as hexagonal steps under a low Sun (S6 T2); 2 keeps them below the shading's own softness.
        /// </summary>
        const int MaxHorizonStride = 2;

        public void Build(TerrainPatchData patch, in TerrainMeshShape shape)
        {
            int n = shape.Resolution;
            int row = n + 1;
            BodyHeightField field = patch.Field;
            double radius = patch.Radius;
            TerrainPatchKey key = patch.Key;
            key.Extent(out double s0, out double t0, out double size);
            int face = key.Face;

            // The centre: on the ground under the patch's middle; the detail offset: whole periods below the centre's face metres.
            Vector3d centreDirection = CubeSphere.Direction(face, s0 + 0.5 * size, t0 + 0.5 * size);
            ToLatLon(centreDirection, out double centreLat, out double centreLon);
            Vector3d centre = centreDirection * (radius + field.Sample(centreLat, centreLon).Height);
            patch.Centre = centre;
            CubeSphere.FaceMetres(s0 + 0.5 * size, t0 + 0.5 * size, radius, out double centreU, out double centreV);
            double offsetU = System.Math.Floor(centreU / shape.DetailPeriod) * shape.DetailPeriod;
            double offsetV = System.Math.Floor(centreV / shape.DetailPeriod) * shape.DetailPeriod;

            CubeSphere.FaceMetres(size, 0, radius, out double patchMetres, out _);
            double cell = patchMetres / n;
            double skirt = cell * shape.SkirtPerCell + cell * cell / (4.0 * radius);

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
            double lowest = double.MaxValue, highest = double.MinValue;
            for (int j = 0; j <= n; j++)
            {
                double t = t0 + size * j / n;
                for (int i = 0; i <= n; i++)
                {
                    double s = s0 + size * i / n;
                    int index = j * row + i;
                    double height = Vertex(patch, index, face, s, t, radius, centre, centreLon, offsetU, offsetV, 0.0, shape.DetailPeriod);
                    lowest = System.Math.Min(lowest, height);
                    highest = System.Math.Max(highest, height);
                    min = Vector3.Min(min, patch.Positions[index]);
                    max = Vector3.Max(max, patch.Positions[index]);
                }
            }

            // The horizon toward the Sun at every grid vertex (its skirt vertex shares it).
            Vector3d sun = patch.SunDirection;
            bool horizon = shape.HorizonReach > 0.0 && sun.SqrMagnitude > 0.5;
            // The highest ground the march can meet: the band of latitudes within its reach of the patch.
            double reachAngle = 0.75 * size + shape.HorizonReach / radius;
            double reachTop = horizon ? field.MaxHeightInBand(centreLat - reachAngle, centreLat + reachAngle) : 0.0;
            // Where the cells are finer than the data, the horizon cannot change faster than the data do: march every stride-th
            // vertex (the largest power of two, at most MaxHorizonStride, whose span stays within the data's spacing) and interpolate between.
            int stride = 1;
            double spacing = field.SampleSpacingAt(centreLat, centreLon) * radius;
            while (stride < MaxHorizonStride && n % (2 * stride) == 0 && 2 * stride * cell <= spacing)
            {
                stride *= 2;
            }

            for (int j = 0; j <= n; j += stride)
            {
                for (int i = 0; i <= n; i += stride)
                {
                    int index = j * row + i;
                    Color scale = patch.Scales[index];
                    scale.a = horizon
                        ? (float)HorizonSine(patch.Field, radius, CubeSphere.Direction(face, s0 + size * i / n, t0 + size * j / n), sun, cell, reachTop, shape)
                        : -1f;
                    patch.Scales[index] = scale;
                }
            }

            for (int j = 0; stride > 1 && j <= n; j++)
            {
                int j0 = j - j % stride, j1 = System.Math.Min(n, j0 + stride);
                float v = (float)(j - j0) / stride;
                for (int i = 0; i <= n; i++)
                {
                    if (i % stride == 0 && j % stride == 0)
                    {
                        continue;
                    }

                    int i0 = i - i % stride, i1 = System.Math.Min(n, i0 + stride);
                    float u = (float)(i - i0) / stride;
                    float a = Mathf.Lerp(patch.Scales[j0 * row + i0].a, patch.Scales[j0 * row + i1].a, u);
                    float b = Mathf.Lerp(patch.Scales[j1 * row + i0].a, patch.Scales[j1 * row + i1].a, u);
                    int index = j * row + i;
                    Color scale = patch.Scales[index];
                    scale.a = Mathf.Lerp(a, b, v);
                    patch.Scales[index] = scale;
                }
            }

            int k = row * row;
            for (int e = 0; e < 4 * n; e++)
            {
                Perimeter(e, n, out int i, out int j);
                Vertex(patch, k + e, face, s0 + size * i / n, t0 + size * j / n, radius, centre, centreLon, offsetU, offsetV, skirt, shape.DetailPeriod);
                Color scale = patch.Scales[k + e];
                scale.a = patch.Scales[j * row + i].a;
                patch.Scales[k + e] = scale;
                min = Vector3.Min(min, patch.Positions[k + e]);
            }

            patch.BoundsMin = min;
            patch.BoundsMax = max;
            patch.MinHeight = lowest;
            patch.MaxHeight = highest;
        }

        /// <summary>
        /// The sine of the horizon's elevation seen from the ground at <paramref name="direction"/> (body-fixed unit) toward the
        /// Sun's azimuth: march along the great circle toward the Sun in steps growing by the shape's factor (the first half a cell
        /// or half the data's spacing, whichever is larger) out to the shape's reach, and keep the steepest
        /// tan e = ((R + h)·cos θ − (R + h₀)) / ((R + h)·sin θ) — the sphere's fall-off included. −1 with the Sun overhead
        /// (no azimuth; nothing can hide it). The march stops early once nothing farther can matter: ground no higher than
        /// <paramref name="highest"/> beyond distance d rises at most (highest − h₀)/d, and once that is below both the steepest
        /// found and the lowest elevation the Sun reaches before the patch is rebuilt (its elevation now less the shape's
        /// margin), no farther point can hide it.
        /// </summary>
        public static double HorizonSine(BodyHeightField field, double radius, Vector3d direction, Vector3d sun, double cell, double highest,
            in TerrainMeshShape shape)
        {
            Vector3d across = sun - direction * Vector3d.Dot(sun, direction);
            if (across.SqrMagnitude < 1e-12)
            {
                return -1.0;
            }

            Vector3d azimuth = across.Normalized;
            ToLatLon(direction, out double lat0, out double lon0);
            double r0 = radius + field.Sample(lat0, lon0).Height;
            double step = 0.5 * System.Math.Max(cell, field.SampleSpacingAt(lat0, lon0) * radius);
            double steepest = double.NegativeInfinity;
            double sunElevation = System.Math.Asin(System.Math.Max(-1.0, System.Math.Min(1.0, Vector3d.Dot(sun, direction))));
            double floor = System.Math.Tan(System.Math.Max(0.0, sunElevation - shape.HorizonMargin));
            double rise = highest - (r0 - radius);
            double best = 0.0;
            for (double distance = step; distance <= shape.HorizonReach; distance *= shape.HorizonStepGrowth)
            {
                if (rise / distance < System.Math.Max(steepest, floor))
                {
                    break;
                }

                double tan = ElevationTan(field, radius, direction, azimuth, r0, distance);
                if (tan > steepest)
                {
                    steepest = tan;
                    best = distance;
                }
            }

            // The steepest step was found at a step's resolution: look again between its neighbours, eight times finer.
            for (int k = 1; best > 0.0 && k < 8; k++)
            {
                double distance = best / shape.HorizonStepGrowth * System.Math.Pow(shape.HorizonStepGrowth * shape.HorizonStepGrowth, k / 8.0);
                steepest = System.Math.Max(steepest, ElevationTan(field, radius, direction, azimuth, r0, distance));
            }

            // Nothing met that could rise above the Sun's lowest elevation: the horizon is out of play.
            return double.IsNegativeInfinity(steepest) ? -1.0 : steepest / System.Math.Sqrt(1.0 + steepest * steepest);
        }

        /// <summary>The tangent of the elevation of the ground <paramref name="distance"/> along the great circle toward <paramref name="azimuth"/>, seen from radius <paramref name="r0"/>.</summary>
        static double ElevationTan(BodyHeightField field, double radius, Vector3d direction, Vector3d azimuth, double r0, double distance)
        {
            double theta = distance / radius;
            double cos = System.Math.Cos(theta), sin = System.Math.Sin(theta);
            ToLatLon(direction * cos + azimuth * sin, out double lat, out double lon);
            double r = radius + field.Sample(lat, lon).Height;
            return (r * cos - r0) / (r * sin);
        }

        /// <summary>The grid coordinates of perimeter vertex <paramref name="e"/> (0 … 4n − 1), counter-clockwise from the corner (0, 0).</summary>
        public static void Perimeter(int e, int n, out int i, out int j)
        {
            int side = e / n, along = e % n;
            switch (side)
            {
                case 0: i = along; j = 0; break;
                case 1: i = n; j = along; break;
                case 2: i = n - along; j = n; break;
                default: i = 0; j = n - along; break;
            }
        }

        /// <summary>Writes one vertex; returns its ground height above the reference radius, m.</summary>
        static double Vertex(TerrainPatchData patch, int index, int face, double s, double t, double radius, Vector3d centre, double centreLon,
            double offsetU, double offsetV, double drop, double period)
        {
            Vector3d direction = CubeSphere.Direction(face, s, t);
            ToLatLon(direction, out double lat, out double lon);
            HeightSample sample = patch.Field.Sample(lat, lon);
            double r = radius + sample.Height;

            Vector3d normal = TerrainNormal.FromGradient(lat, lon, r, sample.DLatitude, sample.DLongitude);
            Vector3d position = direction * (r - drop) - centre;

            // Tangent along the face's u (the detail coordinate's first axis), bitangent along v, both in the ground's plane: the
            // derivative of the projected cube point along s is the face's s axis less its radial part, so projecting the axis on
            // the ground's plane gives the same direction.
            Vector3d tangent = Vector3d.ProjectOnPlane(CubeSphere.SAxis(face), normal).Normalized;
            Vector3d bitangent = Vector3d.ProjectOnPlane(CubeSphere.TAxis(face), normal).Normalized;

            Vector3 sceneNormal = Scene(normal);
            Vector3 sceneTangent = Scene(tangent);
            float handedness = Vector3.Dot(Vector3.Cross(sceneNormal, sceneTangent), Scene(bitangent)) >= 0f ? 1f : -1f;
            patch.Positions[index] = Scene(position);
            patch.Normals[index] = sceneNormal;
            patch.Tangents[index] = new Vector4(sceneTangent.x, sceneTangent.y, sceneTangent.z, handedness);

            CubeSphere.FaceMetres(s, t, radius, out double u, out double v);
            // z: the height data's sample spacing here, m — the shader draws procedural relief only below it.
            double spacing = patch.Field.SampleSpacingAt(lat, lon) * radius;
            patch.Detail[index] = new Vector2((float)(u - offsetU), (float)(v - offsetV));
            // b: 1 on a skirt's lower edge — skirts cast no shadow (at a low Sun their small walls at a coarser neighbour would).
            patch.Scales[index] = new Color((float)spacing, (float)period, drop > 0.0 ? 1f : 0f, 1f);
            double unwrapped = centreLon + MathD.WrapPi(lon - centreLon);
            patch.Map[index] = new Vector2((float)(unwrapped / (2.0 * System.Math.PI) + 0.5), (float)(lat / System.Math.PI + 0.5));
            return sample.Height;
        }

        /// <summary>Latitude and longitude (rad) of a body-fixed unit direction, as <c>IBodyFrames.ToGeodetic</c> computes them.</summary>
        public static void ToLatLon(Vector3d direction, out double latitude, out double longitude)
        {
            double horizontal = System.Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y);
            latitude = System.Math.Atan2(direction.Z, horizontal);
            longitude = MathD.WrapPi(System.Math.Atan2(direction.Y, direction.X));
        }

        /// <summary>Core body-fixed axes written in scene order: the one axis swap of <see cref="SceneSpace"/>.</summary>
        static Vector3 Scene(Vector3d v) => SceneSpace.ToScene(v);
    }
}

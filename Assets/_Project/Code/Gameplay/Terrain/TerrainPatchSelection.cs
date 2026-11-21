using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Services.Rendering;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainPatchSelection"/>
    /// <remarks>
    /// Bounds of a patch: its centre direction ĉ and angular radius β (to its farthest corner); its heights between the body's
    /// lowest ground and the band maximum of its latitudes. It is beyond the horizon when the angle from the camera's direction
    /// to ĉ, less β, exceeds acos(R_low / r_cam) + acos(R_low / (R + h_max)) — the farthest a point of height h_max can be seen
    /// over a sphere of the lowest ground. It splits while its edge (R·π/2 / 2^level) exceeds the tier's split ratio times the
    /// distance from the camera to its bounding sphere.
    /// </remarks>
    public sealed class TerrainPatchSelection : ITerrainPatchSelection
    {
        const double HalfPi = System.Math.PI / 2.0;

        readonly TerrainSettings _settings;
        readonly GraphicsQualityTier _tier;

        TerrainView _view;
        readonly float[] _floor = new float[TerrainReliefMap.Rows];
        TerrainReliefMap _floorMap;
        Vector3d _floorFrom;
        ITerrainPatchCache _built;
        List<TerrainPatchKey> _draw;
        List<TerrainPatchKey> _request;

        public TerrainPatchSelection(TerrainSettings settings, GraphicsQualityTier tier)
        {
            _settings = settings;
            _tier = tier;
        }

        public void Select(in TerrainView view, ITerrainPatchCache built, List<TerrainPatchKey> draw, List<TerrainPatchKey> request)
        {
            draw.Clear();
            request.Clear();
            _view = view;
            _built = built;
            UpdateFloor();
            _draw = draw;
            _request = request;
            for (int face = 0; face < CubeSphere.FaceCount; face++)
            {
                Visit(new TerrainPatchKey(face, 0, 0, 0));
            }

            _built = null;
            _draw = null;
            _request = null;
        }

        void Visit(TerrainPatchKey key)
        {
            if (!Bounds(key, out bool split))
            {
                return;
            }

            if (split)
            {
                bool ready = true;
                for (int i = 0; i < 4; i++)
                {
                    TerrainPatchKey child = key.Child(i);
                    if (!_built.IsBuilt(child) && Bounds(child, out _))
                    {
                        ready = false;
                        _request.Add(child);
                    }
                }

                if (ready)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Visit(key.Child(i));
                    }

                    return;
                }
            }

            if (_built.IsBuilt(key))
            {
                _draw.Add(key);
            }
            else
            {
                _request.Insert(0, key);
            }
        }

        /// <summary>The lowest ground by angle from the camera (when the relief map is ready), refreshed once the camera moves 0.1°.</summary>
        void UpdateFloor()
        {
            if (_view.Relief == null)
            {
                _floorMap = null;
                return;
            }

            Vector3d from = _view.Camera.Normalized;
            if (_view.Relief != _floorMap || Vector3d.Angle(from, _floorFrom) > _settings.FloorRefreshDegrees * MathD.DegreesToRadians)
            {
                _floorMap = _view.Relief;
                _floorFrom = from;
                _floorMap.FloorProfile(from, _floor);
            }
        }

        /// <summary>The longitudes a patch spans (its corners', unwrapped about its centre; the whole circle at a pole), rad.</summary>
        static void Longitudes(int face, double s0, double t0, double size, Vector3d centre, out double minLon, out double maxLon)
        {
            double centreLon = System.Math.Atan2(centre.Y, centre.X);
            minLon = maxLon = centreLon;
            for (int c = 0; c < 4; c++)
            {
                Vector3d corner = CubeSphere.Direction(face, s0 + size * (c & 1), t0 + size * (c >> 1));
                double lon = centreLon + MathD.WrapPi(System.Math.Atan2(corner.Y, corner.X) - centreLon);
                minLon = System.Math.Min(minLon, lon);
                maxLon = System.Math.Max(maxLon, lon);
            }

            if (face >= 4 && s0 <= 0 && s0 + size >= 0 && t0 <= 0 && t0 + size >= 0)
            {
                minLon = -System.Math.PI;
                maxLon = System.Math.PI;
            }
        }

        /// <summary>
        /// Whether a patch (its bounding sphere: centre offset from the camera, radius) is worth refining: near the camera always,
        /// else when the sphere reaches into the refinement cone about the view direction.
        /// </summary>
        bool InViewCone(Vector3d offset, double sphere, double distance)
        {
            if (distance < _settings.RefineAllWithin)
            {
                return true;
            }

            double length = offset.Magnitude;
            if (length <= sphere)
            {
                return true;
            }

            double angle = Vector3d.Angle(offset, _view.Forward);
            return angle - System.Math.Asin(sphere / length) < _settings.RefineConeDegrees * MathD.DegreesToRadians;
        }

        /// <summary>False when the patch is wholly beyond the horizon; else whether it should split.</summary>
        bool Bounds(TerrainPatchKey key, out bool split)
        {
            key.Extent(out double s0, out double t0, out double size);
            int face = key.Face;
            Vector3d centre = CubeSphere.Direction(face, s0 + 0.5 * size, t0 + 0.5 * size);
            double beta = 0, minZ = centre.Z, maxZ = centre.Z;
            for (int c = 0; c < 4; c++)
            {
                Vector3d corner = CubeSphere.Direction(face, s0 + size * (c & 1), t0 + size * (c >> 1));
                beta = System.Math.Max(beta, Vector3d.Angle(centre, corner));
                minZ = System.Math.Min(minZ, corner.Z);
                maxZ = System.Math.Max(maxZ, corner.Z);
            }

            double minLat = System.Math.Asin(MathD.Clamp(minZ, -1, 1)), maxLat = System.Math.Asin(MathD.Clamp(maxZ, -1, 1));
            bool polar = face >= 4 && s0 <= 0 && s0 + size >= 0 && t0 <= 0 && t0 + size >= 0;
            if (polar)
            {
                if (face == 4) maxLat = HalfPi; else minLat = -HalfPi;
            }

            double radius = _view.Radius;
            Vector3d camera = _view.Camera;
            double cameraRadius = camera.Magnitude;
            double theta = Vector3d.Angle(camera, centre);
            // The occluder (the lowest ground between the camera and the patch) and the patch's own ground: the body's extremes,
            // or tighter from the relief map once it is built.
            double occluder = _view.LowestGround, patchLow = _view.LowestGround, patchHigh = _view.Field.MaxHeightInBand(minLat, maxLat);
            if (_floorMap != null)
            {
                // The ground between the camera and the patch lies within θ + β of the camera.
                int k = System.Math.Min(_floor.Length - 1, System.Math.Max(0, (int)System.Math.Ceiling((theta + beta) * MathD.RadiansToDegrees) - 1));
                occluder = _floor[k];
                if (key.Level >= 3)
                {
                    Longitudes(face, s0, t0, size, centre, out double minLon, out double maxLon);
                    _floorMap.Range(minLat, maxLat, minLon, maxLon, out double boxLow, out double boxHigh);
                    patchLow = System.Math.Max(patchLow, boxLow);
                    patchHigh = System.Math.Min(patchHigh, boxHigh);
                }
            }

            // A built patch knows its own ground (between its vertices the bicubic surface strays a little: a tenth of a cell).
            if (_built.TryGetHeights(key, out double builtLow, out double builtHigh))
            {
                double slack = 0.1 * radius * HalfPi / (1 << key.Level) / _settings.Shape.Resolution;
                patchLow = builtLow - slack;
                patchHigh = builtHigh + slack;
            }

            double low = radius + System.Math.Min(occluder, patchLow);
            double high = radius + System.Math.Max(patchHigh, patchLow);

            split = false;
            if (cameraRadius > low)
            {
                double reach = System.Math.Acos(low / cameraRadius) + System.Math.Acos(MathD.Clamp(low / high, -1, 1));
                if (theta - beta > reach)
                {
                    return false;
                }
            }

            double bottom = radius + patchLow;
            double mid = 0.5 * (bottom + high);
            double sphere = 2.0 * high * System.Math.Sin(0.5 * beta) + 0.5 * (high - bottom);
            double distance = System.Math.Max((camera - centre * mid).Magnitude - sphere, 1.0);
            double edge = radius * HalfPi / (1 << key.Level);
            split = key.Level < _settings.MaxLevel && edge > _tier.TerrainSplitRatio * distance && InViewCone(centre * mid - camera, sphere, distance);
            return true;
        }
    }
}

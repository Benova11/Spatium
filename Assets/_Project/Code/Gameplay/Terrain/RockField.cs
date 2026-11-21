using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="IRockField"/>
    /// <remarks>
    /// The grid is the cube face's metres (as the regolith shader's detail coordinate), so a rock belongs to the ground, not to the
    /// camera. A cell of side c holds a rock with probability λ = k·D_min^−s·c² (k the density of rocks over 1 m per m², s the
    /// slope); its diameter is D = D_min·u^(−1/s), at most D_max. Kept when D exceeds the distance from the camera times the
    /// visible angle, and — unless it is a pebble, far below what a leg's stroke would notice — when its edge is beyond the
    /// exclusion radius of the vehicle's ground point.
    /// </remarks>
    public sealed class RockField : IRockField
    {
        const double QuarterPi = System.Math.PI / 4.0;

        static readonly Vector3d[] Normals = { Vector3d.UnitX, -Vector3d.UnitX, Vector3d.UnitY, -Vector3d.UnitY, Vector3d.UnitZ, -Vector3d.UnitZ };

        readonly TerrainSettings _settings;

        public RockField(TerrainSettings settings)
        {
            _settings = settings;
        }

        public int Collect(BodyHeightField field, double radius, Vector3d camera, Vector3d vehicle, int meshCount, List<RockInstance> rocks)
        {
            rocks.Clear();
            if (meshCount == 0)
            {
                return 0;
            }

            // The camera's own face and any neighbour its reach crosses into: each cell belongs to the face it lies on (|u|, |v|
            // within the face's quarter turn), so rocks are neither lost nor doubled at a seam.
            Vector3d down = camera.Normalized;
            double edge = QuarterPi * radius, reach = _settings.RockRadius;
            for (int face = 0; face < 6 && rocks.Count < _settings.MaxRocks; face++)
            {
                double nd = Vector3d.Dot(down, Normals[face]);
                if (nd <= 0.1)
                {
                    continue;
                }

                double uCam = System.Math.Atan(Vector3d.Dot(down, CubeSphere.SAxis(face)) / nd) * radius;
                double vCam = System.Math.Atan(Vector3d.Dot(down, CubeSphere.TAxis(face)) / nd) * radius;
                if (System.Math.Abs(uCam) > edge + reach || System.Math.Abs(vCam) > edge + reach)
                {
                    continue;
                }

                CollectOnFace(field, radius, camera, vehicle, meshCount, rocks, face, uCam, vCam, edge);
            }

            return rocks.Count;
        }

        /// <summary>The rocks of one cube face's cells within reach of the camera (its face metres <paramref name="uCam"/>, <paramref name="vCam"/>).</summary>
        void CollectOnFace(BodyHeightField field, double radius, Vector3d camera, Vector3d vehicle, int meshCount, List<RockInstance> rocks,
            int face, double uCam, double vCam, double edge)
        {
            Vector3d sAxis = CubeSphere.SAxis(face);
            double cell = _settings.RockCell, reach = _settings.RockRadius;
            double slope = _settings.RockSlope, minimum = _settings.RockMinDiameter;
            double chance = _settings.RockDensity * System.Math.Pow(minimum, -slope) * cell * cell;
            int i0 = (int)System.Math.Floor((uCam - reach) / cell), i1 = (int)System.Math.Floor((uCam + reach) / cell);
            int j0 = (int)System.Math.Floor((vCam - reach) / cell), j1 = (int)System.Math.Floor((vCam + reach) / cell);
            Vector3d vehicleUp = vehicle.Normalized;
            float tilt = (float)_settings.RockTiltDegrees;

            for (int j = j0; j <= j1 && rocks.Count < _settings.MaxRocks; j++)
            {
                for (int i = i0; i <= i1 && rocks.Count < _settings.MaxRocks; i++)
                {
                    uint h = Hash((uint)face, (uint)i, (uint)j);
                    if (Unit(ref h) >= chance)
                    {
                        continue;
                    }

                    double u = (i + Unit(ref h)) * cell, v = (j + Unit(ref h)) * cell;
                    double diameter = System.Math.Min(_settings.RockMaxDiameter, minimum * System.Math.Pow(System.Math.Max(Unit(ref h), 1e-6), -1.0 / slope));
                    // Cheap rejections first, on the face's metres: off this face (another face owns that ground), out of reach,
                    // too small to see from here.
                    double planar = System.Math.Sqrt((u - uCam) * (u - uCam) + (v - vCam) * (v - vCam));
                    if (System.Math.Abs(u) > edge || System.Math.Abs(v) > edge || planar > reach || diameter < planar * _settings.RockVisibleAngle)
                    {
                        continue;
                    }

                    Vector3d direction = CubeSphere.Direction(face, u / radius / QuarterPi, v / radius / QuarterPi);
                    HeightFieldPatchBuilder.ToLatLon(direction, out double lat, out double lon);
                    double ground = radius + field.Sample(lat, lon).Height;
                    Vector3d onGround = direction * ground;
                    double distance = (onGround - camera).Magnitude;
                    if (distance > reach || diameter < distance * _settings.RockVisibleAngle)
                    {
                        continue;
                    }

                    Vector3d across = onGround - vehicleUp * Vector3d.Dot(onGround, vehicleUp) - (vehicle - vehicleUp * Vector3d.Dot(vehicle, vehicleUp));
                    if (diameter > _settings.RockPebbleSize && across.Magnitude < _settings.RockExclusion + 0.5 * diameter)
                    {
                        continue;
                    }

                    float height = (float)(diameter * (_settings.RockHeightMin + (_settings.RockHeightMax - _settings.RockHeightMin) * Unit(ref h)));
                    float aspect = (float)(_settings.RockAspectMin + (_settings.RockAspectMax - _settings.RockAspectMin) * Unit(ref h));
                    var scale = new Vector3((float)diameter, height, (float)diameter * aspect);
                    Vector3 up = SceneSpace.ToScene(direction);
                    Vector3 forward = SceneSpace.ToScene(Vector3d.ProjectOnPlane(sAxis, direction).Normalized);
                    Quaternion turn = Quaternion.Euler((Unit(ref h) - 0.5f) * 2f * tilt, Unit(ref h) * 360f, (Unit(ref h) - 0.5f) * 2f * tilt);
                    rocks.Add(new RockInstance
                    {
                        Position = direction * (ground - _settings.RockSink * height),
                        Rotation = Quaternion.LookRotation(forward, up) * turn,
                        Scale = scale,
                        Mesh = (int)(Unit(ref h) * meshCount) % meshCount,
                    });
                }
            }
        }

        static uint Hash(uint face, uint i, uint j)
        {
            uint h = face * 0x9E3779B1u ^ i * 0x85EBCA77u ^ j * 0xC2B2AE3Du;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            return h;
        }

        /// <summary>The next uniform number in [0, 1) of the cell's stream.</summary>
        static float Unit(ref uint h)
        {
            h = h * 747796405u + 2891336453u;
            uint w = ((h >> (int)((h >> 28) + 4u)) ^ h) * 277803737u;
            w = (w >> 22) ^ w;
            return (w >> 8) * (1f / 16777216f);
        }
    }
}

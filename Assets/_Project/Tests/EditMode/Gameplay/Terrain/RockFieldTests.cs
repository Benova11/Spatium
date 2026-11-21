using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Terrain;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Terrain
{
    /// <summary>
    /// The rock scatter's rules (Sprint 4 T7b; rocks are visual only): the same ground gives the same rocks wherever the camera
    /// comes from, and no rock bigger than a pebble lies within the exclusion radius of the vehicle — so none sits under a pad.
    /// </summary>
    public sealed class RockFieldTests
    {
        const double Radius = 1.7374e6;

        static BodyHeightField FlatField()
        {
            const double degree = System.Math.PI / 180.0;
            var layout = new HeightGridLayout(360, 180, 89.5 * degree, -179.5 * degree, -1.0 * degree, 1.0 * degree);
            return new BodyHeightField(new HeightGrid(layout, new short[360 * 180], 0.5, -1900.0), new HeightGrid[0], 16);
        }

        static Vector3d Ground(double latitudeDeg, double longitudeDeg, double up)
        {
            double lat = latitudeDeg * System.Math.PI / 180.0, lon = longitudeDeg * System.Math.PI / 180.0;
            return new Vector3d(System.Math.Cos(lat) * System.Math.Cos(lon), System.Math.Cos(lat) * System.Math.Sin(lon), System.Math.Sin(lat))
                   * (Radius - 1900.0 + up);
        }

        [Test]
        public void At_a_cube_face_seam_rocks_lie_on_both_sides()
        {
            var settings = ScriptableObject.CreateInstance<TerrainSettings>();
            try
            {
                // Longitude 45° on the equator is the seam between the +X and +Y faces.
                var rocks = new List<RockInstance>();
                Vector3d camera = Ground(0.0, 45.0, 3.0);
                new RockField(settings).Collect(FlatField(), Radius, camera, Ground(10.0, 10.0, 0.0), 8, rocks);
                int west = 0, east = 0;
                foreach (RockInstance rock in rocks)
                {
                    if (System.Math.Abs(rock.Position.X) > System.Math.Abs(rock.Position.Y)) west++; else east++;
                }

                var seen = new HashSet<(double, double, double)>();
                foreach (RockInstance rock in rocks)
                {
                    Assert.That(seen.Add((rock.Position.X, rock.Position.Y, rock.Position.Z)), Is.True, "no rock is gathered twice at the seam");
                }

                Assert.That(west, Is.GreaterThan(5), "rocks on the +X face's side");
                Assert.That(east, Is.GreaterThan(5), "rocks on the +Y face's side");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Rocks_belong_to_the_ground_and_keep_clear_of_the_vehicle()
        {
            var settings = ScriptableObject.CreateInstance<TerrainSettings>();
            try
            {
                Check(settings);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        static void Check(TerrainSettings settings)
        {
            var field = new RockField(settings);
            BodyHeightField flat = FlatField();
            Vector3d vehicle = Ground(0.7, 23.5, 5.0);
            var first = new List<RockInstance>();
            var second = new List<RockInstance>();

            field.Collect(flat, Radius, Ground(0.7, 23.5, 3.0), vehicle, 8, first);
            // The camera a few metres away: the rocks both views share are the same rocks.
            field.Collect(flat, Radius, Ground(0.70003, 23.50003, 3.0), vehicle, 8, second);
            Assert.That(first.Count, Is.GreaterThan(10), "a scatter round the camera");
            int shared = 0;
            foreach (RockInstance a in first)
            {
                foreach (RockInstance b in second)
                {
                    if ((a.Position - b.Position).Magnitude < 1e-6)
                    {
                        shared++;
                        Assert.That(b.Scale, Is.EqualTo(a.Scale));
                    }
                }
            }

            Assert.That(shared, Is.GreaterThan(first.Count / 2), "rocks are anchored to the ground, not to the camera");

            Vector3d up = vehicle.Normalized;
            foreach (RockInstance rock in first)
            {
                Vector3d across = rock.Position - up * Vector3d.Dot(rock.Position, up);
                double distance = (across - (vehicle - up * Vector3d.Dot(vehicle, up))).Magnitude;
                if (rock.Scale.x > settings.RockPebbleSize)
                {
                    Assert.That(distance, Is.GreaterThan(settings.RockExclusion), "no rock bigger than a pebble under the pads");
                }
            }
        }
    }
}

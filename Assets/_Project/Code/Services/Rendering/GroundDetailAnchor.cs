using UnityEngine;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// Where the planet shader's close-up ground work is anchored (ADR-0021): a surface frame fixed to the body, the scene
    /// origin's place in it, and the coast drawn around the site. Scene-space directions; metres.
    /// </summary>
    public readonly struct GroundDetailAnchor
    {
        public GroundDetailAnchor(Vector3 eastScene, Vector3 northScene, Vector2 originOffsetMetres, Vector2 originFromSiteMetres,
            float strength, float coastOffsetEastMetres, float coastRangeMetres)
        {
            EastScene = eastScene;
            NorthScene = northScene;
            OriginOffsetMetres = originOffsetMetres;
            OriginFromSiteMetres = originFromSiteMetres;
            Strength = strength;
            CoastOffsetEastMetres = coastOffsetEastMetres;
            CoastRangeMetres = coastRangeMetres;
        }

        /// <summary>No ground detail (a body without an anchored site).</summary>
        public static GroundDetailAnchor None => new GroundDetailAnchor(Vector3.right, Vector3.forward, Vector2.zero, Vector2.zero, 0f, 0f, 1f);

        /// <summary>The surface frame's east, in the scene.</summary>
        public Vector3 EastScene { get; }

        /// <summary>The surface frame's north, in the scene.</summary>
        public Vector3 NorthScene { get; }

        /// <summary>The scene origin's offset east/north in the frame, wrapped to the detail tile so it stays precise.</summary>
        public Vector2 OriginOffsetMetres { get; }

        /// <summary>The same offset unwrapped: metres east/north of the site, for features placed around it (the coast).</summary>
        public Vector2 OriginFromSiteMetres { get; }

        /// <summary>Strength of the ground detail, 0 (none) to 1.</summary>
        public float Strength { get; }

        /// <summary>Where the site's coast runs, metres east of the site.</summary>
        public float CoastOffsetEastMetres { get; }

        /// <summary>How far from the site the drawn coast reaches, metres; beyond it the planet map's coastline holds.</summary>
        public float CoastRangeMetres { get; }
    }
}

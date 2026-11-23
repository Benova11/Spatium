// Spatium — the launch site's ground shape (Sprint 6 T2), shared by the vertex stage (GroundVertex.hlsl) and the surface
// (GroundSurface.hlsl). The mesh is authored in the site frame (x east, y metres above sea level, z north; origin at sea level under
// the vehicle axis): the natural ground's heights are baked into it. Near the pad the ground follows the pad set instead
// (_GroundApron, set per pad set by SiteGroundView): sunk under the apron slab (hidden by it, trench included), at the apron's grade
// beside it, a channel carrying the flame trench's run-out from the apron's open +x edge back up to grade — then easing into the
// natural ground. A pad's apron need not sit at sea level (the 9 m pad's is 12 m below it: the vehicle's place is the simulation's).
#ifndef SPATIUM_GROUND_SHAPE
#define SPATIUM_GROUND_SHAPE

// The pad-relative height (m, 0 = the apron's top) at site-frame `xz`, and how much the natural ground holds there (0 pad … 1 natural).
float GroundPadShape(float2 xz, out float natural)
{
    float S = _GroundApron.x, tw = _GroundApron.y, depth = _GroundApron.z;
    float2 a = abs(xz);
    float cheb = max(a.x, a.y);
    // Under the slab (and its trench): below the trench floor, hidden by the concrete; a hand's width under grade beside it.
    float y = lerp(-(depth + 2.0), -0.06, saturate((cheb - (S - 0.5)) / 0.5));
    // The trench's run-out beyond the open +x edge: its floor climbs back to grade over 140 m, its banks open from near-vertical at
    // the mouth to 1:3.
    float run = xz.x - S;
    float floorDepth = depth * saturate(1.0 - run / 140.0) * step(-0.5, run);
    float bank = 3.0 + max(run, 0.0) * 0.9;
    float channel = -floorDepth * saturate((tw + bank - a.y) / bank);
    y = min(y, channel);
    natural = smoothstep(S + _GroundPadBlend.x, S + _GroundPadBlend.y, cheb);
    return y;
}

// The ground's height above sea level at site-frame `xz` for the baked natural height `naturalHeight`.
float GroundHeight(float2 xz, float naturalHeight)
{
    float natural;
    float pad = _GroundApron.w + GroundPadShape(xz, natural);
    return lerp(pad, naturalHeight, natural);
}

#endif

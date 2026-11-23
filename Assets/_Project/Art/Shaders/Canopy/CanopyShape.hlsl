// Spatium — a parachute's shape (Sprint 5 T7), shared by the canopy's vertex stage and its surface. The mesh is the canopy fully open
// in its object space: origin at the risers' confluence, +Y up the axis to the apex; the cloth is above _CanopySkirtY, the suspension
// lines below it (straight from the confluence to the skirt). Everything else is computed from the position alone, so every pass
// (shadows and depth included) moves the cloth the same way without extra vertex data:
//  * inflation 0 → 1: from a long thin streamer (the bag just opened) to the full dome, the crown filling before the mouth;
//  * reefing: the mouth held to a fraction of its full radius (the reefing line), the crown still fills;
//  * breathing: the skirt pulses slowly in and out (± a few per cent, below 0.5 Hz), each canopy at its own phase;
//  * torn: a seeded third of the gores blown out — they fold inward and droop, the dome sags.
#ifndef SPATIUM_CANOPY_SHAPE
#define SPATIUM_CANOPY_SHAPE

float CanopyHash(float n)
{
    return frac(sin(n * 12.9898 + 4.1414) * 43758.5453);
}

// The gore a point is in (0 … gores−1) from its angle about the axis.
float CanopyGore(float3 p)
{
    float turns = atan2(p.z, p.x) * (0.5 * INV_PI) + 0.5;
    return floor(turns * _CanopyGores);
}

// 0 at the skirt … 1 at the apex (lines below the skirt: 0).
float CanopyAlong(float3 p)
{
    return saturate((p.y - _CanopySkirtY) / max(_CanopyApexY - _CanopySkirtY, 1e-3));
}

float CanopyTornGore(float gore)
{
    return _CanopyTorn * step(CanopyHash(gore + 17.0 * _CanopyPhase), 0.33);
}

// The full-open position moved to the canopy's state at time t.
float3 CanopyDeform(float3 p, float t)
{
    float v = CanopyAlong(p);
    float inflate = saturate(_CanopyInflation);
    float crown = lerp(0.10, 1.0, saturate(inflate * 1.35));
    float mouth = min(lerp(0.06, 1.0, inflate * inflate), max(_CanopyReef, 0.06));
    float breathe = 1.0 + _CanopyBreath * inflate * sin(6.2831853 * (_CanopyBreathRate * t + _CanopyPhase)) * (1.0 - v);
    float gore = CanopyGore(p);
    float torn = CanopyTornGore(gore);
    float radial;
    if (p.y < _CanopySkirtY)
    {
        // A suspension line: it runs to the skirt point, wherever the skirt is.
        radial = mouth * breathe * (1.0 - 0.45 * torn);
    }
    else
    {
        radial = lerp(mouth, crown, sqrt(v)) * breathe * (1.0 - 0.45 * torn);
    }

    float3 q = float3(p.x * radial, p.y, p.z * radial);
    // A streamer is longer than the dome; a torn dome sags at its blown gores.
    float height = p.y - _CanopySkirtY;
    q.y = _CanopySkirtY + height * lerp(1.7, 1.0, inflate) - torn * 0.18 * (_CanopyApexY - _CanopySkirtY) * (1.0 - v) * step(_CanopySkirtY, p.y);
    return q;
}

#endif

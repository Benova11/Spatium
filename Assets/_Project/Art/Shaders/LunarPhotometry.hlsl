// Spatium — airless-regolith photometry, shared by the planet sky shader (the far Moon) and the regolith terrain shader (the
// near Moon), so the two agree where one hands over to the other (Sprint 4 T7).
//
// Lunar-Lambert (McEwen 1991): r = A [(1 − L) μ0 + 2 L μ0 / (μ0 + μ)], with μ0, μ the cosines of incidence and emission and
// L(g) a cubic in the phase angle g (degrees). Relative to Lambert (A μ0) the factor is (1 − L) + 2L / (μ0 + μ): 1 at normal
// incidence and view, rising toward the limb at small phase — why the full Moon looks like a flat disc. Times Hapke's
// shadow-hiding opposition surge B(g) = 1 + B0 / (1 + tan(g/2) / h). Applied as a multiplier on the albedo (one Sun).
#ifndef SPATIUM_LUNAR_PHOTOMETRY
#define SPATIUM_LUNAR_PHOTOMETRY

float LunarLambertWeight(float phase)
{
    float g = phase * 57.2957795;
    return saturate(1.0 - 0.019 * g + 2.42e-4 * g * g - 1.46e-6 * g * g * g);
}

// The factor on a Lambert albedo for incidence cosine mu0, emission cosine mu and phase angle (rad); weight 0 = plain Lambert.
float LunarReflectanceFactor(float mu0, float mu, float phase, float weight, float surgeAmplitude, float surgeWidth)
{
    float L = LunarLambertWeight(phase) * weight;
    float limb = (1.0 - L) + 2.0 * L / max(mu0 + mu, 0.1);
    float surge = 1.0 + surgeAmplitude / (1.0 + tan(0.5 * min(phase, 3.0)) / max(surgeWidth, 1e-3));
    return min(limb, 4.0) * surge;
}

// The relief no grid resolves (S6 T9): the incidence cosine a pixel's surface takes, averaged over sub-grid slopes of RMS
// SPATIUM_LUNAR_UNRESOLVED_SLOPE about its shading normal — the expected positive part of a Gaussian, σ φ(μ/σ) + μ Φ(μ/σ). Near
// the terminator the sign of a coarse normal's n·L no longer flips a whole facet from black to lit: the light rolls off over a few
// degrees, as real ground's does (without it the zero contour of n·L, interpolated linearly across the terrain's triangles, drew the
// triangle grid's diamonds and hexagons at a low Sun). Far from grazing it changes nothing.
#define SPATIUM_LUNAR_UNRESOLVED_SLOPE 0.07

float LunarRoughIncidence(float mu0)
{
    float s = SPATIUM_LUNAR_UNRESOLVED_SLOPE;
    float x = mu0 / s;
    float pdf = 0.3989423 * exp(-0.5 * x * x);
    float cdf = 0.5 * (1.0 + tanh(0.7978846 * (x + 0.044715 * x * x * x)));
    return max(0.0, s * pdf + mu0 * cdf);
}

#endif

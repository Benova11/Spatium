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

#endif

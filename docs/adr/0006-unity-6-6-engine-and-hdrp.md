# ADR-0006: Unity 6.6 (6000.6.7f1) with HDRP

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** [ADR-0004](0004-desktop-first-macos-and-windows.md), Pond ADR-0006, Riser ADR-0010

## Context

The newest editor installed on this machine is `6000.6.7f1` (Pond uses the same). Spatium's pitch is high-end
visuals from the start: physically based sky and atmosphere, volumetric clouds, planet-scale lighting, HDR.

## Decision

We will use **Unity `6000.6.7f1`** and the **High Definition Render Pipeline** (17.6), linear colour space, with
**VFX Graph** and **Shader Graph**. The pipeline asset is `Assets/_Project/Settings/SpatiumHDRP.asset`; quality
tiers are separate HDRP assets selected through a graphics service (rules §13). **Burst, Collections and
Mathematics** are in the manifest for fast paths ([ADR-0014](0014-burst-implementations-behind-core-contracts.md)).
Patch upgrades within 6.6 are routine (update `ProjectVersion.txt`, re-run tests); a minor/major upgrade needs a
new ADR.

## Alternatives considered

- **URP** — lighter and more portable, but its sky, atmosphere, volumetrics and lighting model are well short of
  HDRP's; the pitch is visual quality on desktop. Rejected.
- **A custom SRP** — full control over planet rendering, at a cost a solo project cannot carry. Rejected; custom
  passes inside HDRP are allowed where needed.

## Consequences

- **Positive:** the best built-in lighting, sky and volumetric stack Unity has.
- **Negative:** HDRP is heavy (import and shader-compile times, GPU cost) and not available on mobile; planet-scale
  rendering (camera-relative rendering, depth precision across scale spaces) needs care —
  see [ADR-0012](0012-floating-origin-and-layered-scale-spaces.md).
- **Follow-ups:** run the HDRP Wizard checks interactively once; define quality tiers.

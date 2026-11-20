# ADR-0021: The dominant planet is rendered by HDRP's physically based sky with our own planet shader

- **Status:** Accepted (producer, under the GM's standing approval of 2026-11-20; GM may overturn)
- **Date:** 2026-11-20
- **Related:** [ADR-0012](0012-floating-origin-and-layered-scale-spaces.md) (refines its layers), [ADR-0006](0006-unity-6-6-hdrp.md), rules §11.4

## Context

ADR-0012 asked for local / scaled / sky layers; HDRP has no cheap camera stacking. The Sprint 1 spike showed
HDRP's Physically Based Sky renders a planet of true radius with physically correct scattering from the ground
to deep space when the planet centre is moved with the floating origin, and accepts a custom material.

## Decision

- The body that dominates the view is **the sky's planet**: `VisualEnvironment` planet radius and centre are
  driven each frame from the floating origin, and the sky uses `Spatium/Sky/PlanetSky` — a fork of HDRP's
  PbrSky shader that keeps HDRP's atmosphere and shades the ground itself (equirect day/night maps, cloud
  layer with shadows, ocean glint, star field). Airless bodies use the same shader with zero air density.
- **Local space** is ordinary true-scale geometry near the origin (vehicles, pad, terrain patches generated
  from `ITerrainModel`), drawn over the sky's ground.
- **Other bodies** are HDRP celestial bodies (directional lights with a disc: Sun, Moon/Earth with phase).
- The **map** is a separate schematic scene layer with its own camera; it is not the scaled space of ADR-0012.
- All of it sits behind `ISkyService` / `IPlanetPresentation`; gameplay never touches a `Volume`.
- Headless look checks: `tools/art/unity-run.sh` renders captures with graphics in batch mode.

## Alternatives considered

- **Two stacked cameras (scaled + local)** — double post-processing cost and exposure mismatch in HDRP. Rejected.
- **A quadtree planet mesh with a custom atmosphere** — months of work to reach what HDRP's sky already does.
  Deferred until surface flight over long distances needs it.

## Consequences

- **Positive:** one physically based lighting model from pad to orbit; the forked shader is ~250 lines.
- **Negative:** the fork must follow HDRP upgrades; ground detail near the surface comes from local terrain,
  which must blend into the sky's ground; only one planet has a volumetric atmosphere at a time (handoff near
  the sphere-of-influence change).

## Implementation notes (found the hard way, Sprint 1)

- `VisualEnvironment.planetRadius` / `planetCenter` are in **kilometres** (HDRP multiplies by 1000). Passing
  metres renders a planet 1000× too large with a paper-thin atmosphere.
- HDRP attenuates directional light on opaque objects with the atmosphere of the scene's **`StaticLightingSky`**
  planet, not the camera volume's. Without one bound to the live profile, sunlight on objects is computed for a
  default planet at the world origin and comes out black. `HdrpSkyRenderer.Initialize` binds it, run by the session's
  first start command (`InitializeSkyCommand`), and destroys its private profile copy with the scene.
- With a custom sky material HDRP does not pass `planetRotation` / `spaceRotation`; the adapter sets its own
  matrices on the material every frame.


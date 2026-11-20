# ADR-0012: Floating origin and layered scale spaces for rendering

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** Rules §11.4, [ADR-0011](0011-pure-double-precision-simulation-on-a-simulation-clock.md), [ADR-0006](0006-unity-6-6-engine-and-hdrp.md)

## Context

The simulation is `double`, but the GPU, HDRP, PhysX and every Unity transform are `float`. A single camera
cannot hold a 2 m capsule and a planet 400,000 km away in one depth range, and a scene whose origin is far from
the camera jitters.

## Decision

- **Floating origin.** The Unity scene is a small window around a focus. One service, `IFloatingOrigin`, owns
  the world(`double`) ↔ scene(`float`) transform; every view gets its scene position from it. When the focus
  drifts past a threshold, the origin shifts in that one place and the shift is announced.
- **Layered scale spaces.** Rendering is split into **local space** (true scale near the focus), **scaled
  space** (bodies and orbits at a fixed scale-down, composited behind) and **sky**. A body moves between layers
  through one service, with a cross-fade owned by presentation.
- HDRP's camera-relative rendering stays on; it complements, and does not replace, the floating origin.
- Gameplay code never holds a `Vector3` world position.

## Alternatives considered

- **One camera, reversed-Z, huge far plane** — simpler, but precision and shadow quality collapse across nine
  orders of magnitude. Rejected.
- **Rebuild Unity transforms in double** — not possible without engine source. Rejected.

## Consequences

- **Positive:** stable rendering and local physics at any distance from the system origin.
- **Negative:** everything that crosses layers (atmosphere, clouds, lighting, shadows, eclipses, particles that
  outlive an origin shift) needs explicit handling; compositing cameras in HDRP has a real cost.
- **Follow-ups:** a rendering spike proving the three layers in HDRP on Metal and DX12 is an early task.

## As built (Sprint 1)

- `FocusPresenter` places the origin each frame (first after input in the frame order), from the active vehicle's
  interpolated position; `IFloatingOrigin` holds it as (body, position in that body's inertial frame, render time).
- **Near a surface** (below `ScenePresentationSettings.SurfaceAnchorCeiling`, 80 km) the origin is a point **fixed to
  the rotating body**: the ground, the pad and lingering smoke stay still in the scene while the vehicle moves away
  from the origin. Once the vehicle is more than `ReanchorDistance` (3 km) from that point, the origin re-anchors to
  the vehicle.
- **Higher up** the origin simply **rides the focus every frame** (no threshold).
- **Every origin move is announced** (Sprint 2): `IOriginShift.ShiftThisFrame` is the previous origin, carried with the
  rotating body to this frame, minus the new one — zero while anchored, the jump on a re-anchor or on leaving the
  anchor, the focus's body-fixed motion while riding it — so scene-space content carried by the air (the exhaust
  trail's particles) stays put over the ground through the anchor ceiling. The rule is `OriginPlacement` (unit-tested).
- **Scene axes are the inertial axes** of the origin's body (Core → scene through `SceneSpace`, a fixed axis swap),
  so the scene does not rotate with the body; the camera takes "up" and "north" from the focus. Only local space and
  the HDRP sky exist so far; the map is a separate rescaled layer (`MapPresenter`), not the scaled space above.

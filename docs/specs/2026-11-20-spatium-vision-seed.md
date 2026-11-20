# Spatium — Vision Seed

- **Date:** 2026-11-20
- **Status:** **Superseded** by the [game design](2026-11-20-spatium-game-design.md) (2026-11-20). Kept as the record of the original pitch.

> This is deliberately **not** a design. It records Ben's pitch in substance, the decisions already made, and the
> questions the design session must answer. Nothing here is settled beyond what the ADRs say.

## The pitch

Ben has wanted to make a space project in Unity for a long time — game or simulation, not yet decided. The
reference point is the **build-launch-orbit rocketry sandbox** genre: the aim is something in that genre that is
**much better in visuals and gameplay**. It is an original project, not a remake of any existing game.

Decided on 2026-11-20:

1. **Sandbox first.** A free-play simulation is the first target; goals, progression and other game layers come later.
2. **Realistic, eventually.** Realism is the destination. The first slice may simplify the physics model (patched
   conics, [ADR-0013](../adr/0013-gravity-model-behind-an-interface.md)) but **never the visuals: it must look
   good all the way**, from the first playable. 3D assets come through Meshy ([ADR-0008](../adr/0008-ai-assisted-art-pipeline.md)).
3. **Tone: cool and awesome, not funny.** Grounded, serious, awe-inspiring. No cartoon characters or slapstick.
4. **Architecture:** a strict SOLID system that scales to high-end graphics and physics (ADRs 0002, 0011–0014).
5. Platform: desktop, Unity 6.6 + HDRP (ADRs 0004, 0006). Single player.

## Where the genre is weak (the opportunity)

- **Visuals:** dated planets, atmospheres, lighting and effects.
- **Physics stability:** wobbling and exploding vehicles from joint-based physics and floating-point error.
- **Onboarding:** orbital mechanics is taught poorly; planning tools and feedback are thin.
- **Performance:** large vehicles crawl.

## Proposed first vertical slice (to confirm in design)

One planet and one moon at true scale, one simple rocket, and the full loop: **launch → orbit → time warp →
transfer → landing** — at the target visual bar. It proves scale, orbits, the rails/physics handoff and the
three render layers; everything else is content on top.

## Mood references

`art-source/reference/mood/` — Astra mood board v1 (2026-11-20), prompts in `prompts/` and beside each frame;
**approved by Ben 2026-11-20** as the visual target:

- `2026-11-20-launch-dusk.png` — a two-stage rocket lifting off from a coastal pad at dusk; the plume lights the
  exhaust clouds, marsh and water.
- `2026-11-20-orbit-limb.png` — the planet limb from low orbit with deep cloud systems and the terminator; a tiny
  sunlit capsule for scale.
- `2026-11-20-lander-surface.png` — a foil-wrapped four-legged lander on a grey airless moon, low sun, the home
  planet in a black sky.
- `2026-11-20-cockpit-instruments.png` — capsule interior: three dark glass displays (orbit, attitude,
  telemetry), guarded switches, hand controller, the planet through the window.

These set mood and material language only. Vehicle designs are our own (the launch frame resembles existing
commercial rockets and is not a design reference).

## Questions for the design session

Settled already: sandbox first, desktop, Unity 6.6/HDRP, pure double-precision simulation, floating origin,
patched conics behind an interface (ADRs 0004, 0006, 0011–0014). To decide:

1. **Setting.** The real Solar System (real bodies, real data), a fictional system, or procedural systems?
   Real scale is assumed; confirm.
2. **Era and technology.** Near-future realistic hardware only, or speculative propulsion too?
3. **Crew.** Are there astronauts? Seen in third person, first person, or not at all (uncrewed/abstract)? This
   drives the largest art and animation cost.
4. **Vehicle construction.** Part-by-part assembly, procedural parts (stretchable tanks), or pre-built vehicles
   in the first slice? How is a vehicle held together — rigid assembly with computed loads vs. simulated joints?
5. **The player's verbs in flight.** Manual piloting, autopilot/guidance programs, manoeuvre planning — what is
   the moment-to-moment loop?
6. **Camera and views.** External chase, cockpit/IVA, map view; how the map and flight views share the screen.
7. **Teaching.** How the sim explains orbital mechanics without a wall of numbers.
8. **Realism dials.** Which effects exist and when: aerodynamics, re-entry heating, life support, communications
   delay, part failure, n-body.
9. **Scope of the sandbox.** What "done" means for the first public build.
10. **Name, business model and distribution.** Is "Spatium" the product name? Premium / early access / store.

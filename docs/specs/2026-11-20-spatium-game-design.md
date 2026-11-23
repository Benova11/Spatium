# Spatium — Game Design

- **Date:** 2026-11-20
- **Status:** v1 — decided with Ben (GM) in the design session of 2026-11-20. Supersedes the
  [vision seed](2026-11-20-spatium-vision-seed.md). Sections marked **Open** are not settled.
- **Decisions:** ADRs [0016](../adr/0016-real-solar-system-at-true-scale.md) (setting),
  [0017](../adr/0017-implied-crew-no-characters.md) (crew), [0018](../adr/0018-rigid-vehicles-with-computed-loads.md)
  (vehicle structure), [0019](../adr/0019-premium-early-access.md) (business); architecture in ADRs 0011–0014.

---

## 1. What Spatium is

A **space-flight sandbox simulation** for desktop. You assemble a vehicle from parts, launch it from Earth, and
fly it — to orbit, to the Moon, and home — in the **real Solar System at true scale**, with honest physics and
photoreal visuals. Sandbox first: no career, currency or missions in the first release; those are later layers.

### Pillars

1. **Honest physics.** Simplified where stated, never falsified. If the sim says a burn costs 3.1 km/s, a
   textbook agrees.
2. **Awe.** It looks and sounds like the real thing: the approved mood board
   (`art-source/reference/mood/`) is the bar — photoreal, grounded, physically lit. Looks good from the first playable.
3. **Legible.** Orbital mechanics is shown, not lectured: you see what a burn will do before you commit.
4. **Stable and fast.** Vehicles do not wobble apart; large vehicles and 100,000× warp stay smooth.
5. **Serious tone.** Instrument language, real hardware, no humour or mascots.

## 2. Setting

- **The real Solar System** ([ADR-0016](../adr/0016-real-solar-system-at-true-scale.md)): real bodies, real sizes,
  masses, orbits and rotation, from public data (JPL/NASA). First slice: **Sun, Earth, Moon**.
- **Era: present and near future.** Hardware that exists or is credibly in development — chemical engines
  (kerolox, methalox, hydrolox, hypergolic, solid), reusable boosters, ion propulsion; nuclear thermal is the far
  end. No speculative drives. Parts are our own designs: no real manufacturer names, logos or exact replicas.
- **Launch site:** one coastal site at low latitude on Earth for the slice (fictional facility, real geography
  class — **Open:** exact location).

## 3. The player's loop

**Assemble → launch → fly → plan → arrive → return.** A session is one flight or one piece of one; the save
keeps the universe, every vehicle in it and the clock.

1. **Assemble** a vehicle from the catalogue (§4).
2. **Launch:** roll to the pad, ignite, fly the ascent through the atmosphere, stage.
3. **Orbit:** circularise; the map shows the orbit.
4. **Plan:** place and drag a manoeuvre on the map; see the resulting trajectory and encounter (§7).
5. **Execute:** burn by hand or let the flight computer run it; **time warp** between events.
6. **Arrive:** capture, descend, land. Later: ascend, return, re-enter, splash down.

Multiple vehicles exist at once (a spent stage in orbit, a lander on the surface); the player switches focus.
Failure is physical and recoverable by design choice: **quicksave/quickload and revert-to-launch** exist in the sandbox.

## 4. Vehicles

### 4.1 Assembly

- **Part-by-part assembly** in a dedicated assembly scene: pick from a catalogue, snap to attach nodes (stack and
  radial), symmetry, staging order, save as a craft file.
- Parts are **data** (ScriptableObject definition + gated mesh): dry mass, dimensions, attach nodes, resources,
  modules (engine, tank, decoupler, command, RCS, gear, heat shield, parachute, power, antenna, life support).
- The assembly view shows live engineering read-outs per stage: mass, thrust-to-weight, **delta-v**, burn time,
  centre of mass / thrust / pressure.
- **First-slice catalogue (target ~25 parts):** a crew capsule with heat shield and parachutes; a service
  module; a lunar lander (descent + ascent) as parts; 2–3 tank sizes in two standard diameters; a booster
  engine, a vacuum engine, a landing engine; decouplers and an interstage; fairing; RCS; landing legs; solar
  panels, battery, antenna; a launch clamp/tower.

### 4.2 Structure ([ADR-0018](../adr/0018-rigid-vehicles-with-computed-loads.md))

- A vehicle is **one rigid body**: no joints, no wobble. Mass properties (mass, centre of mass, inertia tensor)
  are computed from parts and update as propellant drains and stages separate.
- **Loads are computed, not emergent:** each connection carries axial, shear and bending load from thrust, drag,
  gravity and acceleration; exceeding a part's limit breaks the connection and the vehicle splits. Over-stress
  from a too-aggressive manoeuvre or max-Q is therefore real, deterministic and explainable.
- Separation (staging, docking later, breakup) splits or merges rigid bodies with momentum conserved.

### 4.3 Crew ([ADR-0017](../adr/0017-implied-crew-no-characters.md))

Vehicles are crewed in the fiction — capsules have seats, a cockpit view and life-support needs — but **no
character is modelled or animated**. No walking, no spacewalks.

## 5. Flight

- **Control:** manual attitude and throttle, with **attitude-hold modes** (stability, prograde/retrograde,
  normal/radial, manoeuvre, target) and a **flight computer** that can execute a planned burn (orient, wait,
  burn, cut off). The player can always take over. No scripting language in the first release.
- **Time warp:** on-rails warp to 100,000× and beyond; limited physics warp while under thrust or in atmosphere;
  auto-drop to 1× before a planned event, an encounter or atmospheric entry. One key returns to 1×.
- **Input:** keyboard and mouse first; controller later; all bindings remappable.

## 6. Views

1. **External:** orbit/chase camera around the vehicle; free look; the main flight view.
2. **Map:** the system at any scale — bodies, orbits, predicted trajectory, manoeuvres, encounters. Planning
   happens here; flying is possible from here.
3. **Cockpit:** first person from the commander's seat of a crewed capsule, with working displays (orbit,
   attitude, telemetry) and the window view, as in the cockpit mood frame. One interior per crewed capsule.

The HUD is minimal and recedes when nothing needs attention (`ux-designer` spec before build).

## 7. Planning tools — how the sim teaches

No tutorials in the first release: **the tools make the physics visible.**

- The map always shows the **current trajectory**, with apoapsis/periapsis, nodes and sphere-of-influence
  crossings marked.
- A **manoeuvre** is placed on the orbit and dragged along six directions; the **resulting trajectory redraws
  live**, with delta-v cost, burn time and what it achieves (new apsides, encounter, closest approach).
- **Ghosts:** where the target will be when you arrive; the landing point on a rotating body; the entry corridor.
- **Consequence before commitment:** every read-out states a physical outcome ("periapsis 42 km — inside the
  atmosphere"), with unit and reference body.
- A built-in **glossary** explains each term where it appears. Guided missions are a later, game-layer feature.

## 8. What is simulated in the first slice

All chosen by the GM for the slice; delivered in the order of §9. Simplifications are stated, not hidden.

| System | Modelled | Stated simplification |
|---|---|---|
| Gravity | Patched conics: one dominant body, Kepler orbits, spheres of influence | No n-body (Lagrange points, perturbations) until a later model (ADR-0013). Patched conics place the periselene ≈ 500 km from a 3-body result for the same TLI (a 3–5 m/s mid-course correction). The Moon is a point mass: no mascons, low lunar orbits never decay |
| Ephemeris | Sun, Earth and Moon on fixed mean Kepler elements at a real calendar date | No perturbations: positions drift from reality by up to ~3° (Moon) within weeks of the element epoch |
| Atmosphere | Density, pressure and temperature by altitude (standard-atmosphere tables); drag and lift from a per-part reference-area model; dynamic pressure, max-Q | Static US 1976 air, none above 140 km (no orbital decay), no wind or gusts; no CFD — body lift and shadowing approximated; no transonic buffet, afterbody lift, plume effects or ascent heating |
| Engines | Thrust and specific impulse vary with ambient pressure; throttle range; finite restarts; gimbal; spool-up; propellant mass flow by mixture | Ullage/settling is a simple "propellant settled" condition; no nozzle flow separation |
| Re-entry | Convective and radiative heating; per-part temperature, ablation, limits; heat shields; plasma VFX; parachutes | Flux = Sutton–Graves + ½ Tauber–Sutton; shield fails past its qualified flux. "SHIELD %" = ablator left, not margin (no char/bondline; Q* ±50 %). Faces as a 3r nose, sides 0.1×, no wake heating; lumped temps; no canopy swing or buoyancy. Touchdown g is structure g |
| Attitude control | Stage/capsule thrusters as torque from geometry burning their host's MMH/NTO (commanded torque; settled holds as a dead-band limit cycle), gimbals under thrust; commands rate- and acceleration-limited; the capsule's RCS sealed until separation | RCS translation still not modelled (nor ullage); no disturbance torques in a hold |
| Structure | Rigid body with computed connection loads (§4.2) | Limits are failure loads; the player sees the 1.4 design limit too. No flex or pogo; touchdown loads come from the leg and hull contact forces |
| Burns & prediction | Finite burns by node; trajectory events, closest approach, terrain impact | A fixed-direction TLI needs a mid-course correction of ~7–17 m/s. The impact predictor samples terrain every ~0.5–2.7 km along track, first revolution only |
| Landing | Per-leg spring-dampers along the ground normal; friction; hull contact | No strut side loads. Legs are springs that rebound (real landers crush single-use struts) and do not break |
| Life support | Per-crew O₂, water, food and LiOH (NASA BVAD rates) from aggregate pools; a cabin O₂/CO₂ buffer; impairment and crew lost at the CO₂, O₂ and water limits | Two-number cabin: no pressure, humidity, leak or temperature model; consumed mass kept on board |
| Communications | Three ground stations (10° mask), occultation by the Earth and Moon, a minimal link budget in tiers, light time; LOS/AOS in the record | Signal delay shown, not applied to commands yet; nothing gated for a crewed vehicle; no entry blackout |
| Power & thermal | Solar wings (one-axis tracking, deploy/stow, torn off above 0.5 g), batteries on one bus with a floor, loads by mode, cylindrical Earth/Moon shadow; bus dead stops RCS, programs, engines, comms and CO₂ removal | No thermal balance: heaters are a constant load; PTC not required; no degradation or self-shadowing |

## 9. The first slice

**Done when:** in one continuous play session Ben assembles a rocket, **launches from Earth, reaches orbit, flies
to the Moon, lands, launches again, returns, re-enters and splashes down** — at the mood board's visual bar, at
a steady frame rate on the development Mac.

Milestones (each is one or more sprints; each ends in something Ben can fly and judge):

| # | Milestone | Proves |
|---|-----------|--------|
| M1 | **Orbit.** A pre-assembled test vehicle on a true-scale Earth: launch, vacuum flight, orbit, map view, time warp | Double-precision core, clock, patched-conics propagation, floating origin, the three render layers, Earth from pad to orbit |
| M2 | **Atmosphere and engines.** Drag, max-Q, realistic engines, staging, rigid vehicle with computed loads | Off-rails integration, the rails ↔ physics handoff, breakup |
| M3 | **Assembly.** The assembly scene, the first catalogue, craft files, engineering read-outs | Parts as data, the art pipeline end to end |
| M4 | **To the Moon.** Manoeuvre planning, encounters, the Moon at true scale, powered descent and landing, flight computer | Trajectory prediction, sphere-of-influence handoff, terrain and landing contact |
| M5 | **And back.** Lunar ascent, return, re-entry heating and VFX, parachutes, splashdown; cockpit view | Heating model, ocean, the full loop |
| M6 | **Living vehicle.** Life support, power, communications and signal delay; quicksave; polish to the early-access bar | Mission-duration systems, save/load |

Life support and communications are in the slice by the GM's choice but come **last**: they matter only once a
multi-day mission exists.

## 10. Look and sound

- **Photoreal, physically lit** (HDRP): real atmosphere scattering, volumetric clouds, true exposure, one sun.
  The style bible is written from the approved mood board before the first art sprint.
- Earth and Moon from real elevation and imagery data, with procedural detail up close.
- Sound: layered engine audio with distance and atmosphere, structure-borne sound in vacuum, cabin ambience,
  restrained music.

## 11. Business ([ADR-0019](../adr/0019-premium-early-access.md))

**Premium, early access** once the slice is solid, then grown in public. All shipped art and audio must be
commercially clean from the first public build.

## 12. Out of scope for the first release

Career/progression, missions and contracts, currency, research; other planets (Mars is the first addition);
n-body gravity; docking and stations; rovers and surface bases; visible astronauts; multiplayer; mod support;
controller support; Windows build (deferred); guided tutorials.

## 13. Open

1. Product name — is "Spatium" final?
2. Launch-site location and facility design.
3. Reference machine(s) and frame-rate target (proposal: 60 fps at 1440p on the development Mac).
4. Save format versioning and craft-file sharing.
5. Store and early-access timing.

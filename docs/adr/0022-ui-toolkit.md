# ADR-0022: The UI is UI Toolkit

- **Status:** Accepted (producer, under the GM's standing approval of 2026-11-20; GM may overturn)
- **Date:** 2026-11-20
- **Related:** rules §6, UX spec `docs/ux/2026-11-20-flight-hud-and-map.md`

## Context

The HUD, map overlays, assembly screens and cockpit displays are text- and vector-heavy instrument UI. The
project is built largely by agents working on text, with headless verification.

## Decision

Runtime UI is **UI Toolkit**: UXML + USS documents in `Assets/_Project/UI/`, vector drawing (`Painter2D`) for
gauges and the attitude ball's markers, panels rendered to a `RenderTexture` for cockpit displays. Views are
thin `MonoBehaviour`s holding a `UIDocument` and exposing setters; controllers live in `Spatium.UI`. uGUI is
not used for new work.

## Consequences

- **Positive:** layouts are diffable text; one styling language; cockpit screens reuse HUD widgets.
- **Negative:** no built-in blur or tabular-figure switch (the UX spec works around both); world-space UI
  needs render textures.

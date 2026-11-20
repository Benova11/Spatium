# ADR-0004: Desktop first: macOS and Windows

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** [ADR-0006](0006-unity-6-6-engine-and-hdrp.md), `docs/specs/2026-11-20-spatium-vision-seed.md`

## Context

Spatium aims at high-end visuals and heavy physics: true-scale planets, volumetric atmospheres, many-part
vehicles. That needs a desktop GPU and CPU, a keyboard/mouse (and later a controller) and long sessions.

## Decision

We will target **desktop** first: **macOS (Apple Silicon, Metal)** — the development machine — and **Windows
(DX12)**. IL2CPP, 64-bit. Budgets are set for a mid-range discrete GPU and Apple Silicon, with quality tiers
above and below, and measured in a built player. Mobile is not designed for. Consoles are possible later and are
not designed for now.

## Alternatives considered

- **Windows only** — the largest audience, but the project is developed on a Mac and must run there daily. Rejected.
- **Mobile or cross-platform including mobile** — rules out HDRP and the physics budget. Rejected.

## Consequences

- **Positive:** HDRP and a generous CPU budget are available from day one.
- **Negative:** two graphics back ends (Metal, DX12) to keep working; HDRP features differ between them (hardware
  ray tracing is Windows-only), so those features must be optional tiers, never required.
- **Follow-ups:** install the Windows build module (only Mac standalone is installed today); pick reference
  machines; distribution/store decision; platform services live in `Spatium.Platform`.

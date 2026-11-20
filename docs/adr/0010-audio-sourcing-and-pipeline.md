# ADR-0010: Audio sourcing and pipeline

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** Riser ADR-0030 and ADR-0032, Pond ADR-0010

## Context

Sound sells scale and power: engine roar and rumble, staging, structural stress, cabin ambience, radio chatter,
the silence of vacuum, and music. Licences must be clean for a commercial release.

## Decision

Audio comes only from **Sonniss GDC bundles or bought royalty-free libraries, ElevenLabs (paid-plan output), CC0,
or public-domain agency recordings (NASA)**, passes a gate script in `tools/audio/` (loudness, format, length,
loop points), and lands in `Assets/_Project/Audio/` with a provenance entry per clip. Playback goes through
`IAudioService`.

## Alternatives considered

- **Freesound with mixed CC licences** — attribution tracking and non-commercial risk. Rejected (CC0 items allowed).

## Consequences

- **Positive:** clean licences, consistent loudness.
- **Negative:** convincing rocket audio is layered and may need purchased libraries.
- **Follow-ups:** port/adapt Riser's `tools/audio/gate.py` when the first clip arrives.

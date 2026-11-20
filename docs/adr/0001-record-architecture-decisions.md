# ADR-0001: Record architecture decisions

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** `docs/adr/README.md`

## Context

Spatium is a solo project built with several AI agents (Claude, its subagents, Codex) that share no context.
Decisions made in one session are invisible to the next unless they are written down, and an undocumented decision
gets re-litigated.

## Decision

We will record every significant, hard-to-reverse decision as an ADR in `docs/adr/`, numbered, append-only, using
`template.md`. A changed decision gets a new ADR that supersedes the old one. Specs and the status doc link to
ADRs instead of restating them.

## Alternatives considered

- **Decisions in the status doc** — rejected: it is pruned to what is currently true, so rationale would be lost.
- **Commit messages only** — rejected: not discoverable by an agent starting a session.

## Consequences

- **Positive:** settled questions stay settled; every agent reads the same reasons.
- **Negative:** a small writing cost per decision.
- **Follow-ups:** keep the index in `README.md` current.

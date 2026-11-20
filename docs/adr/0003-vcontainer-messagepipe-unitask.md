# ADR-0003: VContainer, MessagePipe and UniTask as the core runtime stack

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** [ADR-0002](0002-interface-first-solid-architecture.md), Riser ADR-0003, Pond ADR-0003

## Context

ADR-0002 needs a DI container, a typed messaging layer and allocation-free async. Riser and Pond run on VContainer
1.19, MessagePipe 1.8.2 and UniTask 2.5.11, and the patterns (preloaded root scope prefab, explicit boot command
list, brokers declared in one place) are proven there.

## Decision

We will use **VContainer** for DI (root scope as a prefab referenced by `VContainerSettings`, preloaded),
**MessagePipe** (+ its VContainer integration) for cross-system events, and **UniTask** for async. Versions are
pinned by git tag in `Packages/manifest.json`.

## Alternatives considered

- **Zenject/Extenject** — heavier, slower, effectively unmaintained. Rejected.
- **Hand-rolled DI / static events** — violates ADR-0002. Rejected.

## Consequences

- **Positive:** same stack and idioms as Riser and Pond; code and habits transfer.
- **Negative:** three git-hosted packages to keep current.

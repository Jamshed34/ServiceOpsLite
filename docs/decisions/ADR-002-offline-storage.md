# ADR-002: Mobile Offline Storage Engine

- **Status:** Accepted
- **Date:** 2026-12-17

## Context
Field technicians (`Technician` role) frequently work in basements, rooftops, and remote solar/maintenance sites with intermittent or no cellular connectivity. The mobile app must allow technicians to view assigned jobs, update `JobStatus`, record `JobNotes`, and queue `JobPhotos` offline, then synchronize reliably when connectivity returns.

## Decision
Use **`expo-sqlite`** with a **custom offline mutation queue** (`PendingMutationsQueue` and `PendingPhotoUploads` tables) paired with TanStack Query for online server state. **Do not introduce WatermelonDB.**

## Alternatives Considered
1. **WatermelonDB:** Rejected due to added native build complexity with Expo managed/prebuild workflows, JSI/decorator overhead, and coupling to a specific sync protocol that is unnecessary for our bounded technician-assigned-job dataset.
2. **AsyncStorage / MMKV only:** Rejected because key-value storage lacks relational querying, transactional safety for ordered FIFO mutation queues, and clean indexing for job/photo sync state.

## Consequences
- **Positive:** First-party Expo support (`expo-sqlite`), zero third-party native sync framework lock-in, full control over per-mutation `IdempotencyKey` handling and partial batch sync results.
- **Negative:** Requires writing and testing custom SQLite schema migrations, queue persistence, and sync engine logic.
- **Mitigation:** Scope offline caching strictly to assigned technician jobs and their related customer/site/note/photo metadata; keep conflict rules simple and deterministic.

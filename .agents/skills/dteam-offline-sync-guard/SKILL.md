---
name: dteam-offline-sync-guard
description: Offline-first mobile persistence, SQLCipher concurrency, SyncOutbox FIFO replay, and sticky LOTO safety watchdog rules for Dteam.Mobile (ADR-004, ADR-006, DT-ARQ-DEP-DOC-001).
---

# `dteam-offline-sync-guard`

Use when editing `src/Dteam.Mobile/` (`Persistence/`, `Outbox/`, `Safety/`, `Lifecycle/`, `MauiProgram.cs`, `App.xaml.cs`).

## 1. SQLCipher Concurrency & Wipe (`ADR-004 §4`)
- Initialize `SQLitePCL.Batteries_V2.Init()`.
- Use `Pooling = false` and enforce strict PRAGMA order on open:
  1. `PRAGMA key = ...;`
  2. `PRAGMA busy_timeout = 5000;`
  3. `PRAGMA journal_mode = WAL;` (**writer connection only**)
  4. `PRAGMA synchronous = NORMAL;`
- Serialize writes through a single `SemaphoreSlim(1, 1)`-guarded writer connection with `IsolationLevel.Serializable` (`BEGIN IMMEDIATE`) and `tx.RollbackAsync(CancellationToken.None)`.
- Coordinate `WipeOnSessionRevokedAsync` with active readers (`_activeReaders`), run `PRAGMA wal_checkpoint(TRUNCATE);` (opening a temporary keyed connection on cold start if `_writerConnection` is `null`), call `SqliteConnection.ClearAllPools()`, clear `SecureStorage` DEK (`ClearDeviceKey()`), and delete `.db`, `-wal`, and `-shm`.

## 2. `SyncOutbox` (`ADR-006`)
- Generate both `Id` and `IdempotencyKey` via `Guid.CreateVersion7()` (`UNIQUE` on `idempotency_key`).
- Normalize `CreatedAtUtc` via `.ToUniversalTime()` before persisting ISO-8601 `"O"` strings so lexicographical `ORDER BY created_at_utc ASC, id ASC` is timezone-invariant.
- Guard `DrainAsync` with `SemaphoreSlim(1, 1)`, drain strictly FIFO, and **never** attach stale `If-Match` headers on offline replay.

## 3. Sticky `loto_watchdog` & Android Lifecycle (`DT-ARQ-DEP-DOC-001 §4`)
- Bind canonical timings: `2s` heartbeat, `30s` grace window, `60m` max offline lease evaluated via monotonic `TimeProvider.GetTimestamp()` (never wall-clock `DateTime.UtcNow`).
- `EmergencyLockout` (`is_locked_out = 1`) is **sticky**: survives app restarts and `RecordHeartbeatAck()`. Only `ConfirmZeroEnergyAndClearLockoutAsync()` may clear it.
- Route `OnSleep` / `OnResume` through `MobileLifecycleCoordinator.EnsureInitializedAsync` (`SemaphoreSlim`-guarded schema init) and treat `Internet | Local | ConstrainedInternet` as reachable.

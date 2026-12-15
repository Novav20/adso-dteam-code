---
name: dteam-db-ef-timescale-sync
description: Code-First EF Core, PostgreSQL 18, TimescaleDB PG18 columnstore syntax, NpgsqlBinaryImporter, and DT-ERD-001.sql parity rules.
---

# `dteam-db-ef-timescale-sync`

Use when adding or modifying module `DbContext`s, EF Core migrations, `NpgsqlBinaryImporter` ingestion, or `Dteam.AppHost` database wiring.

## 1. Module Isolation & Migrations
- Keep each bounded context's `DbContext` `internal` on its dedicated schema (`tax`, `mtto`, `inv`, `vis`, `adm`) with its own `MigrationsHistoryTable("__EFMigrationsHistory", "<schema>")`.
- Wire `Dteam.AppHost` API projects with `.WithHttpHealthCheck("/health")` so `Dteam.Web` and `Dteam.Integration.Tests` wait for startup migrations before querying.

## 2. TimescaleDB PG18 Rules
- `add_columnstore_policy` is a **procedure** with parameter `after =>`:
  - Always use `CALL add_columnstore_policy('vis.telemetry_signals', after => INTERVAL '7 days', if_not_exists => TRUE);`
  - Never use `SELECT add_columnstore_policy(...)` or `compress_after =>`.
- For high-throughput `NpgsqlBinaryImporter` (`COPY ... FROM STDIN (FORMAT BINARY)`), bind `DECIMAL(18,6)` columns strictly with `NpgsqlDbType.Numeric`.

## 3. Concurrency & Parity
- Online mutations enforce optimistic concurrency via PostgreSQL `xmin` (`If-Match`).
- Verify Code-First migrations against real `timescale/timescaledb-ha:pg18` in `Dteam.Integration.Tests` for exact column, constraint, and index parity with `adso-dteam-docs/domain-models/entity-relationship/DT-ERD-001.sql`.

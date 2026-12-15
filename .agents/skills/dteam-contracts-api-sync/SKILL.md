---
name: dteam-contracts-api-sync
description: Contract-first API, enum, Result<T> ProblemDetails, and OpenAPI/Acceptance parity workflow across Dteam.Contracts, Dteam.Shared, Minimal APIs, and adso-dteam-docs.
---

# `dteam-contracts-api-sync`

Use when adding or modifying Minimal API endpoints, DTOs, enums, `Result<T>` / `Error` codes, or `.feature` acceptance specs.

## 1. Generated SSoT Artifacts (Never Hand-Edit)
- Enums in `src/Dteam.Contracts/Enums/*.g.cs` come from `adso-dteam-docs/domain-models/class/DT-DM-DOC-001.md` §4 via `scripts/generate_contracts_enums.py`.
- Acceptance `.feature` files in `tests/Dteam.Acceptance.Tests/` come from `adso-dteam-docs/requirements/data/gherkin.csv` via `scripts/generate_gherkin_features.py`.
- Verify both with `--check --docs-root ../adso-dteam-docs` before committing.

## 2. `Result<T>` & RFC 7807 `ProblemDetails`
- Domain/Application handlers return `Result` / `Result<T>` with typed `Error` codes (`<MODULE>.<ENTITY>.<RULE>`).
- Map endpoints cleanly via `ResultExtensions` and declare explicit `.Produces<T>()`, `.ProducesProblem(...)`, and `.Accepts<T>(...)` metadata so `/openapi/v1.json` stays complete.

## 3. OpenAPI & Endpoint Parity
- Keep `OpenApiAndAcceptanceParityTests.cs` (`Dteam.Architecture.Tests`) green: every new endpoint and DTO must have zero broken `$ref`s and match `Dteam.Contracts` property-for-property.
- Gate development/demo-only endpoints strictly behind `isDevOrTesting` (`Development` / `Testing`).

# DTEAM Automation & Quality Gate Scripts

## SSoT Code Generation & Drift Checks

All generated enums (`src/Dteam.Contracts/Enums/*.g.cs`) and Reqnroll acceptance
feature files (`tests/Dteam.Acceptance.Tests/**/*.feature`) must remain synchronized
with `Novav20/adso-dteam-docs`.

```bash
python3 scripts/generate_contracts_enums.py --check --docs-root ../adso-dteam-docs
python3 scripts/generate_gherkin_features.py --check --docs-root ../adso-dteam-docs
```

To regenerate after approved documentation changes:

```bash
python3 scripts/generate_contracts_enums.py --docs-root ../adso-dteam-docs
python3 scripts/generate_gherkin_features.py --docs-root ../adso-dteam-docs
```

## Code Coverage (Coverlet)

`tests/Dteam.Domain.Tests/Dteam.Domain.Tests.csproj` binds `coverlet.runsettings`
automatically so XPlat coverage targets `Dteam.Shared`, module `Domain`/`Application`
types, `Dteam.Mobile` (`Safety`, `Outbox`, `Lifecycle`, `Persistence`), and `Dteam.Ui`
(`Canvas`, `DteamIconCatalog`), excluding EF migrations and generated enums:

```bash
dotnet test tests/Dteam.Domain.Tests --configuration Release --collect:"XPlat Code Coverage"
```

## Mutation Testing (Stryker.NET)

`dotnet-stryker` (`5.2.0`) is pinned in `.config/dotnet-tools.json`, and
`stryker-config.json` configures mutation targets (`Dteam.Shared`, module `Domain/`,
`Dteam.Mobile` `Safety/` & `Outbox/`, and `Dteam.Ui` `Canvas/`) with thresholds
`high: 80`, `low: 60`, `break: 50`:

```bash
dotnet tool restore
dotnet stryker
```

To target a single project selectively:

```bash
dotnet stryker --project Dteam.Shared.csproj
dotnet stryker --project Dteam.Taxonomy.csproj
dotnet stryker --project Dteam.Visualization.csproj
dotnet stryker --project Dteam.Mobile.csproj
```

## Architecture, OpenAPI Parity & Traceability Gate

`tests/Dteam.Architecture.Tests` boots `Dteam.Api` in-memory via
`WebApplicationFactory<Program>` (`Dteam:SkipMigrations=true`) to verify `/openapi/v1.json`
schema integrity and `Dteam.Contracts` parity, and enforces traceability tags on every
`Feature` and `Scenario` across `tests/Dteam.Acceptance.Tests/**/*.feature`:

```bash
dotnet test tests/Dteam.Architecture.Tests --configuration Release
```

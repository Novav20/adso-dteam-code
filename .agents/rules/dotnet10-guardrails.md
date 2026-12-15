---
trigger: glob
globs: ["**/*.cs", "**/*.csproj"]
---

# .NET 10 / C# 14 Invariants (Non-Roslyn Guardrails)

Only rules that Roslyn / `.editorconfig` / `BannedApiAnalyzers` (`CA2016`, `RS0030`, `IDE0005`, `constants_should_be_pascal_case`) do **not** enforce automatically:

- **Transaction Rollback Token:** Always pass `CancellationToken.None` to `tx.RollbackAsync(CancellationToken.None)` so a cancelled request token never aborts a database rollback.
- **No Hardcoded Secrets or Keys:** Never hardcode SQLCipher DEKs, connection credentials, or JWT signing keys in `src/`. Use `SecureStorage` / configuration / Aspire parameters.
- **Top-Level `Program` Ambiguity:** When adding `WebApplicationFactory` integration or E2E tests referencing multiple hosts (`Dteam.Api`, `Dteam.Web`), use an explicit marker type (`DteamApiEntryPoint`, `Dteam.Web.Components.App`) instead of bare `Program`.
- **Multi-TFM MAUI Restore:** Keep `<RuntimeIdentifiers>android-arm64;android-x64</RuntimeIdentifiers>` unconditional in `Dteam.Mobile.csproj` when targeting `net10.0;net10.0-android` so multi-TFM solution restores never fail with `NETSDK1047`.
- **Architecture Boundaries:** Keep `DbContext`s and domain/infrastructure internals `internal`; never reference `Dteam.Shared`, server modules, EF Core, or Npgsql from `Dteam.Ui`, `Dteam.Web`, or `Dteam.Mobile`.

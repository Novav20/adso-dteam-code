---
name: dteam-blazor-ui-sync
description: Shared Dteam.Ui RCL, --dt-* design tokens, ES module JS interop, InteractiveServer localization, and bUnit/Playwright testing rules.
---

# `dteam-blazor-ui-sync`

Use when editing Razor components, CSS, JS interop, `.resx` resources, or UI/E2E tests in `Dteam.Ui`, `Dteam.Web`, or `Dteam.Mobile`.

## 1. Design Tokens, SVG & Icons (`DT-UI-DS-DOC-001`, `DT-UI-SVG-DOC-001`)
- Use `--dt-*` tokens from `src/Dteam.Ui/wwwroot/css/tokens.css` exclusively (zero Bootstrap classes, zero raw hex/`white`/`black` literals outside `tokens.css` & `icons.svg`).
- Use `<DteamIcon Name="..." />` for icons (registered symbols in `icons.svg` or automatic square-initials fallback).
- On SVG overlays inside `CanvasViewport2D`, keep `.dt-canvas-stage ::deep .dt-layer-anno-text { pointer-events: none; }` so text labels never intercept clicks on `.dt-interactive` equipment hotspots.

## 2. Performance & ES Module JS Interop
- Isolate high-frequency SVG components with `ShouldRender()` and animate `viewBox` pan/zoom directly in JS (`requestAnimationFrame`).
- Dynamically import `_content/Dteam.Ui/js/*.js` ES modules via `IJSObjectReference`; never add classic `<script src="_content/Dteam.Ui/js/*.js">` tags to `App.razor` or `index.html`.

## 3. Localization (`ADR-009`) & Testing
- Never hardcode visible UI strings in `.razor`; inject `IStringLocalizer<AppResources>` with strict `PascalCase` keys in 1:1 parity across `AppResources.resx` and `AppResources.es.resx`.
- Culture switching in `InteractiveServer` must target `/Culture/Set` with `data-enhance-nav="false"` so the `.AspNetCore.Culture` cookie persists across SignalR circuits.
- Keep `UiParityGuardrailTests`, `Dteam.Ui.Tests` (`bUnit` with `.SetVoidResult()`), and `Dteam.E2E.Tests` (`Playwright`) green.

# NULL VECTOR

A complete local bluffing game for 2–6 players, built with .NET. One human faces AI rivals in a game of hidden allegiances, questionable claims, challenges, counteractions, and survival.

The mechanics are original-code implementations of familiar hidden-role card-game rules. The name, setting, role names, action names, currency, interface, and artwork are new and are separated from the mechanics.

## What is included

- Full local game loop against 1–5 AI rivals
- Two hidden cards and 2 credits per player; 15-card deck
- Income, foreign aid, tax, steal, exchange, assassination, and overthrow mechanics
- Challenges, counteractions, and challenges to counteractions
- Card replacement when a challenged player proves a role
- Forced overthrows at 10 credits, eliminations, and winner detection
- AI that chooses actions, bluffs, challenges, blocks, and drafts exchanges using only its own hand plus public information
- Responsive desktop/mobile UI, event log, target picker, and built-in rules
- Two live-switchable themes: **Null Vector** and **Solar Court**
- Offline fonts and assets; no account, server, tracking, or runtime CDN dependency
- Installable WebAssembly PWA
- .NET MAUI Blazor Hybrid shell for Android, iOS, and Mac Catalyst

## Why MAUI + Blazor WebAssembly?

MAUI does **not** target web browsers or Linux. This repository therefore uses:

| Project | Purpose |
| --- | --- |
| `NullVector.Core` | Theme-independent rules, state machine, AI, and theme definitions |
| `NullVector.UI` | Shared Razor components, controller, styles, fonts, and assets |
| `NullVector.Web` | Blazor WebAssembly host for browsers, Linux, and installable desktop PWA |
| `NullVector.Maui` | MAUI Blazor Hybrid host for mobile and supported Apple desktop targets |
| `NullVector.Core.Tests` | Deterministic rules tests and full AI simulations |

The web and mobile apps run the **same UI and game engine**. There is no second mobile implementation and no additional cross-platform desktop UI framework.

## Run the web version

Requires the .NET 11 SDK (`global.json` pins the tested feature band).

```bash
dotnet run --project src/NullVector.Web/NullVector.Web.csproj --urls http://localhost:5080
```

Open <http://localhost:5080>. On Linux, use the browser's **Install app** / **Add to desktop** command for a standalone desktop-style window.

### Publish static web files

```bash
dotnet publish src/NullVector.Web/NullVector.Web.csproj -c Release -o artifacts/web
```

Host `artifacts/web/wwwroot` with any static web server. The published service worker makes the app installable and available offline after its first load. Use HTTPS outside localhost so browser PWA/service-worker features are available.

## Run the MAUI version

The MAUI project is intentionally outside `NullVector.slnx`, so web development and tests do not require mobile workloads.

### Android

Install the Android workload and Android SDK/emulator, then run:

```bash
dotnet workload install maui-android
dotnet build src/NullVector.Maui/NullVector.Maui.csproj -f net11.0-android
# Build, deploy, and run on a connected device/emulator:
dotnet build src/NullVector.Maui/NullVector.Maui.csproj -t:Run -f net11.0-android
```

### iOS / Mac Catalyst

On a Mac with Xcode and the relevant MAUI workloads:

```bash
dotnet workload restore src/NullVector.Maui/NullVector.Maui.csproj
dotnet build src/NullVector.Maui/NullVector.Maui.csproj -f net11.0-ios
dotnet build src/NullVector.Maui/NullVector.Maui.csproj -f net11.0-maccatalyst
```

Apple signing, simulator, and device requirements still apply. The shared solution and browser app have been built and exercised on Linux; native mobile binaries require the platform toolchains above.

## Test

```bash
dotnet test tests/NullVector.Core.Tests/NullVector.Core.Tests.csproj
```

The suite covers setup, income/aid/tax, challenges in both directions, blocks and block challenges, assassination, stealing, exchanges, forced overthrows, targeting validation, eliminations, turn skipping, and complete AI-vs-AI games at multiple player counts.

## Change or add a theme

Edit [`src/NullVector.Core/Themes.cs`](src/NullVector.Core/Themes.cs).

A `GameTheme` defines:

- Game name, universe, tagline, sigil, and entry action
- Currency singular/plural names and symbol
- Influence terminology and player title
- AI rival names
- Every role name and ability summary
- Every action name
- Accent colors and background

Add the new theme to `ThemeCatalog.All`; it then appears in both theme selectors. Existing games can be reskinned live. Mechanical enums such as `RoleType.Regent` and `ActionType.Tax` stay unchanged.

For a deeper reskin, shared visual styling is in [`src/NullVector.UI/wwwroot/app.css`](src/NullVector.UI/wwwroot/app.css), and themed event prose/descriptions are in [`src/NullVector.UI/ThemeText.cs`](src/NullVector.UI/ThemeText.cs).

## Project layout

```text
src/
  NullVector.Core/
    ActionRules.cs       # Costs, role claims, targets, and blocking metadata
    GameSession.cs       # Validated commands and complete reaction state machine
    AiAdvisor.cs         # Hidden-information-aware local AI
    Models.cs            # Mechanical domain types
    Themes.cs            # Replaceable fiction and terminology
  NullVector.UI/
    GameApp.razor        # Setup, table, decisions, dialogs, and rules
    OperativePanel.razor # Player hands and public state
    LocalGameService.cs  # Human/AI turn coordination
    ThemeText.cs         # Themed descriptions and event formatting
    wwwroot/             # Shared CSS, fonts, and licenses
  NullVector.Web/        # WebAssembly + PWA host
  NullVector.Maui/       # Native mobile BlazorWebView host
tests/
  NullVector.Core.Tests/
```

## Current scope

This first pass is local single-player against AI. Online multiplayer, saved matches, additional AI difficulties, and native Windows packaging are not included. The web build is the intended Windows/Linux desktop experience.

Bundled Space Grotesk and DM Mono fonts use the SIL Open Font License; see `src/NullVector.UI/wwwroot/fonts/THIRD_PARTY_LICENSES.md`.

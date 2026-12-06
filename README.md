# Lumivox

Community chat desktop application built with **C# + WPF (.NET 8)**, **ASP.NET Core 8 + SignalR + EF Core (SQLite)**, **WebRTC Voice (SIPSorcery + NAudio)**, and **Gemini Hydrogen** AI integration.

## Architecture

```mermaid
flowchart LR
    WPF["Lumivox (WPF .NET 8 Desktop)\nMVVM + CommunityToolkit.Mvvm\nDPAPI Session + SIPSorcery/NAudio"]
    API["Lumivox.Server (ASP.NET Core 8)\nREST Controllers + JWT + RateLimit\nRBAC + AuditLog"]
    HUB["LumivoxHub (SignalR)\nMessages, Typing, Presence,\nVoice State & WebRTC Signaling"]
    DB["SQLite + EF Core 8\nMigrations + SeedData"]
    AI["GeminiService (IAiAssistant)\nGemini Hydrogen\n@Lumi Stream, Summary, Replies,\nGuardian Flag, Translate"]

    WPF <-->|HTTPS + Bearer JWT| API
    WPF <-->|WebSocket / SSE| HUB
    API --> DB
    HUB --> DB
    API --> AI
    HUB --> AI
```

## Solution Structure

- `Lumivox.sln` — Full .NET 8 solution
- `Lumivox.Shared/` — Shared DTOs, API contracts, enums (`UserDto`, `ServerDto`, `ChannelDto`, `MessageDto`, etc.)
- `Lumivox.Server/` — ASP.NET Core 8 backend, SignalR hub, EF Core SQLite persistence, RBAC, `GeminiService`
- `Lumivox/` — Windows WPF desktop client (`UserControl` views, MVVM ViewModels, DPAPI `SessionStore`, `VoiceService`, `LumivoxApiClient`, `RealtimeService`)
- `Lumivox.Tests/` — xUnit unit tests & `WebApplicationFactory` end-to-end integration tests
- `.github/workflows/ci-release.yml` — Windows CI build, test, and `.exe` GitHub Release pipeline

## Prerequisites & Setup (Windows)

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Run Server + Client Together

```powershell
./run-lumivox.ps1
```

Or run manually in two terminals:

```powershell
dotnet run --project Lumivox.Server/Lumivox.Server.csproj --urls http://localhost:5080
dotnet run --project Lumivox/Lumivox.csproj
```

**Seeded Demo Account**:
- Username: `cryp3d`
- Password: `Lumivox123!`

*(You can also register a new account directly from the sign-in dialog.)*

## Configuration

| Key | Location | Default | Description |
|---|---|---|---|
| `ConnectionStrings:DefaultConnection` | `Lumivox.Server/appsettings.json` | `Data Source=lumivox.db` | SQLite database path |
| `Jwt:SecretKey` | `Lumivox.Server/appsettings.json` / env var | Dev fallback key | 32+ char HMAC-SHA256 signing key |
| `Gemini:ApiKey` | User Secrets / `Gemini__ApiKey` env var | `""` | Gemini API key (never hardcode/commit) |
| `Gemini:Model` | `Lumivox.Server/appsettings.json` | `gemini-hydrogen` | Model identifier |
| `Gemini:Endpoint` | `Lumivox.Server/appsettings.json` | `https://generativelanguage.googleapis.com/v1beta` | Gemini API base URL |
| `Gif:ApiKey` | User Secrets / `Gif__ApiKey` env var | `""` | Optional Tenor API key for GIF picker |
| `Lumivox:ServerUrl` | `Lumivox/appsettings.json` | `http://localhost:5080` | Server base URL for the WPF client |

### Set Gemini API Key Safely

```powershell
dotnet user-secrets set "Gemini:ApiKey" "YOUR_KEY" --project Lumivox.Server
```

## Build & Test

```powershell
dotnet restore Lumivox.sln
dotnet build Lumivox.sln -c Release
dotnet test Lumivox.sln -c Release
```

## Create a Windows `.exe` Release on GitHub

Push this repository to GitHub, then either:
- Push a version tag (`git tag v1.0.0 && git push origin v1.0.0`), **or**
- Open **Actions → Build, Test, and Release Lumivox (.exe) → Run workflow**.

GitHub Actions will compile `Lumivox.sln`, run all xUnit tests, publish a self-contained single-file `Lumivox.exe` (`win-x64`), and attach `Lumivox.exe`, `Lumivox-win-x64.zip`, and `LumivoxServer-win-x64.zip` to the GitHub Release.

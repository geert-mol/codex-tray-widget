# Codex Tray Widget

Native Windows tray app for monitoring multiple Codex accounts in one popup.

Current scope:
- tray icon in Windows notification area
- compact dark popup UI
- multiple isolated Codex logins
- per-account usage left and reset time
- local-only storage

## Requirements

- Windows
- [.NET 8 SDK](https://dotnet.microsoft.com/)
- Codex CLI installed and available on `PATH`

Optional:
- `CODEX_WIDGET_CODEX_PATH`
  Use this if `codex` is not found automatically.
  Example:
  `setx CODEX_WIDGET_CODEX_PATH "C:\nvm4w\nodejs\codex.cmd"`

## Build

From repo root:

```powershell
& "C:\Program Files\dotnet\dotnet.exe" build
```

## Run

Debug run:

```powershell
& "C:\Program Files\dotnet\dotnet.exe" run
```

Run built app directly:

```powershell
.\bin\Debug\net8.0-windows\CodexTrayWidget.exe
```

## Usage

- left click tray icon: toggle popup
- click outside popup: close popup
- `Add`: sign in a new Codex account
- click account row: rename or delete account
- `Refresh`: fetch latest usage

## Local Data

App state and isolated Codex homes live under:

```text
%LocalAppData%\CodexTrayWidget
```

Important paths:
- `state.json`: saved app/account metadata
- `accounts\<id>\codex-home`: isolated Codex login state per account

## Notes

- Built with `WPF` on `net8.0-windows`
- Uses `codex app-server` for login and usage reads
- Startup registration is enabled by app state

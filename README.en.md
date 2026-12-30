# Tokenízate-meter

*[Español](README.md) · English*

Your Claude subscription usage, right in the Windows taskbar.

- **Tray icon** showing the % used in alarm-clock digits that turn from green to orange to red.
- **Popup** (click the icon) with the details: 5-hour session, weekly limit, when each one resets, what you use it for, usage by project and by model, and a mood emoji.
- **Desktop widget**, semi-transparent, living behind your windows like part of the wallpaper, or pinned on top with the 📌 pin.
- **Weekly pace**: tells you whether you are within the daily average (100 % ÷ 7 days) or above it.
- **Windows notifications** at 80 %, 95 % and when you hit the limit, plus one a day if you are over pace.
- **English or Spanish**: right-click the icon → "Idioma / Language".

> Independent project, not affiliated with or endorsed by Anthropic. "Claude" is a trademark of Anthropic.

Developed by: **[Del-Angel Tecnologías Informáticas](https://www.tecnologiasinformaticas.com)**

![Tray icon](docs/bandeja.png)

| Popup | Widget |
|---|---|
| ![Popup](docs/popup-en.png) | ![Widget](docs/widget-en.png) |

*(Screenshots with sample data.)*

## Requirements

- Windows 10 or 11 (64-bit).
- A Claude subscription (Pro, Max, Team or Enterprise). The free plan doesn't expose its limit.
- Claude Code, logged in (the app reads your usage with that login):
  ```powershell
  irm https://claude.ai/install.ps1 | iex
  claude auth login
  ```
  If PowerShell can't find `claude` after installing, add `%USERPROFILE%\.local\bin` to your PATH or run `& "$env:USERPROFILE\.local\bin\claude.exe" auth login`.

## Install

1. Download `Tokenizate.exe` from **Releases** and keep it in a fixed folder (for example `%LOCALAPPDATA%\Tokenizate`).
2. Run it. An icon with two digits appears next to the Windows clock (if you don't see it, look under the ^ hidden-icons arrow and drag it to the taskbar).
3. On first run it turns on **Start with Windows** and adds a Start menu shortcut. You can turn that off from the icon's menu.

No .NET install needed: the `.exe` includes it. Windows SmartScreen may say "Windows protected your PC" because the app isn't digitally signed: click **More info → Run anyway**.

## Use

- **Left click** the icon: open or close the popup.
- **Right click**: open details, refresh, show/hide the widget, pin the widget on top, what to measure (5-hour session or weekly), white widget mode, language, start with Windows, and quit.
- **Widget**: drag it anywhere (it remembers the position). The **pin** in its top-right corner keeps it on top of all windows; click again to send it back. The popup has a transparency slider (0–90 %) and the white mode switch.

### Weekly pace

Will your weekly quota last all 7 days? It is split evenly: **100 % ÷ 7 ≈ 14.3 % per day**. The week starts 7 days before its reset, and **days roll over at the reset time** (e.g. 6:00 AM), not at midnight. **Day N** = full days since the start + 1 (1–7); **allowed so far** = N × 14.3 %. You are **on track** (green) at or below that, **slightly over** (orange) up to 5 points above, and **over pace** (red) beyond. Example: if the week started Saturday 6:00 AM, Monday 10:00 AM is day 3 with 42.9 % allowed: 35 % is on track, 43 % is over. The popup shows it under the weekly bar, and both popup and widget draw a thin white mark on the weekly bar at today's allowance. Turn the daily alert off in the tray menu ("Alert me if I'm over pace"). Pace and by-model tests: `Tokenizate.exe --selftest`.

### By model

The popup shows how your **Claude Code** tokens were split between models (Opus, Sonnet, Haiku…) since your usage week started (weekly reset − 7 days), largest first, up to 4 models + "Other". It counts input + output + cache writes (not cache reads), includes **subagents**, and adds the remote computer if you set one up. By-project figures only count the main conversation, so the two sections may not add up to the same total. It is a share of tokens, **not a % of your quota**: Anthropic doesn't publish how much each model weighs on the limit.

### Usage by project (optional, another computer over SSH)

The popup and widget show today's tokens per Claude Code project (input + output + cache writes, not cache reads), read from `~/.claude/projects` on this PC. To add another computer (for example an Ubuntu box on your Tailscale network), make sure `ssh user@100.x.y.z` works without a password and that it has `python3`, then add `"RemoteHost": "user@100.x.y.z"` (and optionally `"RemoteName": "Ubuntu"`) to `%APPDATA%\Tokenizate\settings.json` and restart the app. It runs [scripts/tokenizate-summary.py](scripts/tokenizate-summary.py) there over stdin every 5 min: nothing is installed and only usage counters are read, never conversation text.

## Settings

Stored in `%APPDATA%\Tokenizate\settings.json`: `Metric` (`"session"`/`"weekly"`), `WidgetVisible`, `WidgetX`, `WidgetY`, `WidgetWhite`, `WidgetTransparency` (0–90), `WidgetPinned`, `PaceAlert`, `Language` (`"es"`/`"en"`, empty = Windows language), `RemoteHost`, `RemoteName`.

## Privacy

- Reads the token from `%USERPROFILE%\.claude\.credentials.json` (or `CLAUDE_CONFIG_DIR`) and sends it **only** to `api.anthropic.com` (and to `platform.claude.com` to renew it when it expires, just like Claude Code).
- Never logs or shows tokens, and sends your data nowhere else.

## Notice

The usage endpoint (`/api/oauth/usage`) isn't officially documented by Anthropic and may change or stop working without notice. It is also rate limited: the app checks every 2 min and, if Anthropic asks it to wait (HTTP 429), backs off up to 30 min while keeping the last reading.

## Build from source

```powershell
cd src\Tokenizate
dotnet publish -c Release -o ..\..\publish
```

UI strings live in [src/Tokenizate/Strings.cs](src/Tokenizate/Strings.cs); adding a language is one more dictionary.

## Credits

- Emoji: [Microsoft Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (MIT). See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

MIT

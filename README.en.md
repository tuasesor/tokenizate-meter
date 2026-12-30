# Tokenízate-meter

*[Español](README.md) · English*

Your Claude subscription usage, always in view on your desktop.

- **Widget** with your 5-hour session, your weekly limit and when each one resets. **Basic** or **full** mode; full also shows what you use it for, by model and by project.
- **Tray icon** showing the % used in alarm-clock digits that turn from green to orange to red.
- **Weekly pace**: tells you whether you are within the daily average (100 % ÷ 7 days) or above it.
- **Make it yours**: any size, reorder sections, hide what you don't want, background image, colors, and your own images by %.
- **Alerts** at 80, 95 and 100 %, plus one a day if you are over pace.
- **English or Spanish.**

> Independent project, not affiliated with or endorsed by Anthropic. "Claude" is a trademark of Anthropic.

Developed by: **[Del-Angel Tecnologías Informáticas](https://www.tecnologiasinformaticas.com)**

![Full mode](docs/v2/completo-en.png)

*(Screenshot with sample data.)*

## Systems

| System | Status |
|---|---|
| Windows 10 or 11 (64-bit) | Tested on Windows 11 |
| 64-bit Linux (Intel or AMD) | Tested on Ubuntu 26.04 with GNOME |
| macOS 14 or newer | **Untested**: the code builds, but there is no Mac download |

Prefer the previous, Windows-only version? See [1.3.0](https://github.com/tuasesor/tokenizate-meter/tree/v1.3.0).

## Requirements

- A Claude subscription (Pro, Max, Team or Enterprise). The free plan doesn't expose its limit.
- [Claude Code](https://claude.com/claude-code), logged in on that computer (`claude auth login`). The app reads your usage with that login.

No .NET install needed: the app includes it.

## Install

**Windows:** download `Tokenizate2.exe` from **[Releases](https://github.com/tuasesor/tokenizate-meter/releases)**, keep it in a fixed folder and run it. The app isn't digitally signed, so Windows may say "Windows protected your PC": click **More info → Run anyway**.

**Linux:**

```sh
tar -xzf tokenizate-meter-2.0.0-linux-x64.tar.gz
cd tokenizate-meter-2.0.0-linux-x64
./instalar.sh
```

It installs for your user only, without `sudo`. To uninstall, run `~/.local/share/tokenizate-meter/desinstalar.sh`.

## Use

- **Click the tray icon** to show or hide the widget; **right-click** it for the menu (what to measure, mode, language, pin on top, Appearance, Settings, quit).
- **Drag** the widget anywhere and **resize** it from any edge or corner.
- **Hide** a section with the eye that appears on hover, or right-click a single item. Bring anything back, or change the order, in Settings → Sections.
- **Start with the system** is off by default; turn it on in Settings → General.

**Weekly pace.** The weekly quota is split evenly: 100 % ÷ 7 ≈ 14.3 % per day, and days roll over at the reset time, not at midnight. Allowed so far = day N × 14.3 %. At or below that you are on track (green), up to 5 points above is slightly over (orange), beyond that is over pace (red). The white mark on the weekly bar is today's allowance.

**By model.** Share of your Claude Code tokens per model since your usage week started: input + output + cache writes, subagents included. It is **not a % of your quota**: Anthropic doesn't publish how much each model weighs on the limit. By-project figures only count the main conversation, so the two sections may not match.

**Another computer over SSH (optional).** Make sure `ssh user@100.x.y.z` works without a password and that it has `python3`. Close the app, add `"RemoteHost": "user@100.x.y.z"` (and optionally `"RemoteName": "Ubuntu"`) to `settings-v2.json`, and open it again. Every 5 min it runs [scripts/tokenizate-summary.py](scripts/tokenizate-summary.py) there over stdin: nothing is installed and only usage counters are read, never conversation text.

## Privacy

- Reads the login from `~/.claude/.credentials.json` (or `CLAUDE_CONFIG_DIR`) and sends it **only** to `api.anthropic.com` (and to `platform.claude.com` to renew it when it expires, just like Claude Code).
- Never logs or shows access tokens, and sends your data nowhere else.
- Settings and the last reading live in `%APPDATA%\Tokenizate` (Windows) or `~/.config/Tokenizate` (Linux).

## Notice

The usage endpoint (`/api/oauth/usage`) isn't officially documented by Anthropic and may change or stop working without notice. It is also rate limited: the app checks every 2 min and, if Anthropic asks it to wait (HTTP 429), backs off while keeping the last reading.

## Build from source

With the .NET 10 SDK:

```powershell
dotnet publish src\Tokenizate.Avalonia -c Release -r win-x64 -o publish\v2
```

## Credits

- UI: [Avalonia](https://avaloniaui.net) (MIT). Emoji: [Microsoft Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (MIT). See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

MIT

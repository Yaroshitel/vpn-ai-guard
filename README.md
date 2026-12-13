# VPN AI Guard (RedShield Edition)

A lightweight, native Windows system-tray kill switch that monitors your **RedShield VPN** connection and automatically shuts down configured AI apps (Antigravity, Claude, Codex, Cursor, ChatGPT, Windsurf, etc.) whenever your VPN disconnects.

## Repository Layout
- `guard/` — Main **VPN AI Guard** system-tray app (`VpnAiGuard.exe`)
- `tester/` — Offline **Dummy AI App** (`DummyAiApp.exe`) for safely testing the kill switch without risking real AI accounts
- `build.ps1` — Builds both apps into `dist/` using Windows' built-in `.NET Framework` C# compiler

## Features
- **RedShield VPN Compatible out of the box**: Detects all RedShield tunnel protocols — **RedLink (`sing-tun Tunnel` / `redlink*`)**, **AmneziaWG / WireGuard (`Wintun`)**, and **OpenVPN (`TAP-Windows`)** — while explicitly ignoring local/LAN virtual adapters such as **Radmin VPN**, **Hyper-V**, and **WSL**.
- **Instant & Continuous Protection**: Reacts to Windows network change events and polls every second. With **Continuous Guard** enabled, any listed AI app launched while VPN is off is closed automatically.
- **Configurable Grace Period**: Defaults to 2 seconds to avoid accidental kills during quick server switches (set to `0` for instant kill).
- **Desktop + CLI AI Coverage**: Closes desktop apps by process name (`Antigravity`, `Claude`, `codex`, `Cursor`, `ChatGPT`, `Windsurf`, etc.) and optionally closes `node.exe` AI CLI sessions (`codex`, `claude-code`).
- **System Tray UI & Activity Log**:
  - **Green Shield**: RedShield VPN connected (AI apps allowed)
  - **Red Shield**: RedShield VPN disconnected (AI apps blocked)
  - **Amber Shield**: Guard paused
- **Run at Windows Startup**: One-click toggle in Settings or the tray menu.

## Build
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
This outputs `dist\VpnAiGuard.exe` and `dist\DummyAiApp.exe`.

## Safe Testing (Without Risking Your AI Accounts)
1. Close your real AI apps (`Antigravity`, `Claude`, `codex`, etc.).
2. Launch `dist\VpnAiGuard.exe` and confirm `DummyAiApp` is checked under **Monitored AI Apps** (enabled by default).
3. Launch `dist\DummyAiApp.exe` — it is 100% offline and touches no accounts.
4. Turn **RedShield VPN OFF** — `DummyAiApp.exe` will close automatically after your grace period, the tray icon will turn **Red**, and the kill will appear in the **Activity Log**.
5. Try launching `dist\DummyAiApp.exe` again while VPN is still off to verify Continuous Guard blocks it immediately.

## Run
Launch `dist\VpnAiGuard.exe`.

- Double-click the tray shield icon to open Settings & Activity Log.
- Closing the window (`X`) minimizes it to the system tray.
- Right-click the tray icon and choose **Exit** to quit.
- Settings are saved automatically to `%APPDATA%\VpnAiGuard\config.json`.

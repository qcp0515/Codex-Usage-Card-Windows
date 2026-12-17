# Codex Usage Card for Windows

[简体中文](README.md) · [Automatic startup](#automatic-startup) · [Troubleshooting](#troubleshooting) · [MIT license](LICENSE) · [Download for Windows](https://github.com/qcp0515/Codex-Usage-Card-Windows/releases)

See your remaining Codex allowance and when it resets. The card shows one or two rings beside your conversation, depending on which limits your account reports, such as the five-hour and weekly limits.

![Light vertical and dark horizontal layouts with the actual Chinese settings menus](docs/images/preview.png)

*All previews use the app’s WPF controls with sample data. Both themes support horizontal, vertical and single-ring layouts.*

This unofficial C# and WPF utility uses a separate overlay. It does not patch the desktop client or open a debugging port. **The app UI is in Simplified Chinese.** The menu translations below cover the main controls.

## Hover details

Move the pointer between the card and the details panel to keep it open. The panel closes when you leave both. It shows the percentage left, local reset time and countdown for each limit. The top right shows activity and refresh frequency. The bottom shows the last successful update. If a query fails, the panel explains the problem and flags stale readings.

![Two limits in light mode and a weekly limit in dark mode with reset times, countdowns and refresh status](docs/images/hover.png)

## Single-ring mode

When the account reports only a weekly limit, the card shows one weekly ring and a single column of hover details. The card and tray menus hide the orientation controls but keep size and position settings. When both limits return, the card restores your preferred layout.

![Weekly usage rings in light and dark modes with the shorter settings menus](docs/images/single-ring.png)

## Requirements

- Windows 11 x64 with .NET Framework 4.8 or later. Local testing covered Windows 11 x64 and desktop package version `26.1212.5555.0` on one machine.
- A signed-in Windows desktop package named `OpenAI.Codex` whose window belongs to `ChatGPT.exe`, with `resources\codex.exe` beside it. The Start menu entry may be labeled ChatGPT. A browser, a standalone CLI or a similarly named app alone will not work.
- An account that returns usage limits through the bundled CLI. Other builds, installation channels, plans and multi-monitor configurations have not been exhaustively tested.

Use a trusted client and run the card without elevation. The card checks process names and paths at runtime without verifying package identity or signatures. On shared PCs another signed-in user can trigger the startup task. See [compatibility notes](docs/compatibility.md).

## Quick start

1. Under [**Releases**](https://github.com/qcp0515/Codex-Usage-Card-Windows/releases) → **Assets**, download `CodexUsageCard-win-x64.zip` and `SHA256SUMS.txt`. The GitHub-generated source archives require a build.
2. In the download folder, run the command below and compare its output with the checksum file. After verifying the source, extract the entire ZIP to a permanent folder you can write to.
3. Open the desktop client, sign in and double-click `CodexUsageCard.exe`. Check the right side of the window and the notification area. **Manual use requires no scripts or scheduled tasks.**

```powershell
Get-FileHash -Algorithm SHA256 .\CodexUsageCard-win-x64.zip
```

This release is unsigned. A matching hash checks file integrity, not publisher identity. If your system blocks the download, verify the source or review and build the code. Keep security protections enabled.

## Controls

Right-click the card or its tray icon. Drag the card to position it manually. Click outside the menu or press Esc to close it and save size changes.

| Label | Action |
| --- | --- |
| 竖排 / 横排 | With two rings, stack them vertically or place them side by side |
| 最大化尺寸 / 窗口尺寸 | Adjust the size from 80% to 200%. Maximized and restored windows remember separate sizes and share the same position. |
| 右侧居中 / 恢复右下角 | Center on the right edge or return to the lower-right corner |
| 立即刷新 | Request an update |
| 隐藏卡片 / 显示卡片 | Pause or resume the card, new requests and session monitoring |
| 退出卡片 | Exit the current instance. This leaves any startup task in place. |

![Examples of continuous color changes from 6 to 100 percent remaining](docs/images/colors.png)

The rings show account allowance, not the conversation’s context length. The card looks for unused space and may hide when space is limited. It also hides when the client is minimized or another foreground window is maximized or full-screen on the same monitor. Smaller foreground windows can cover the card.

## Automatic startup

This is optional. Windows records launch events for some packaged apps. The script looks for a matching event and creates a per-user task that listens for future launches. You do not need to create events or enable system auditing.

Open the client from Start at least once. Keep the extracted folder in its final location, inspect the files under [scripts](scripts), then open PowerShell in the extracted folder. These commands invoke Windows PowerShell 5.1 with a process-only execution policy.

**Check without making changes.** A successful check reports `Prerequisites found`. It does not test write permissions.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Enable-AutoStart.ps1 -CheckOnly
```

**Enable once** if the check succeeds.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Enable-AutoStart.ps1
```

Look for `Enabled` and a task named `CodexUsageCard-Windows-<user SID>` in Task Scheduler Library. It runs as the signed-in user with normal privileges on the next matching launch. If the client is already open, start the EXE manually. Check the tray after the next launch from Start.

**Disable before moving or uninstalling.**

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Disable-AutoStart.ps1
```

Disabling startup leaves the running app and its settings alone. To uninstall, exit from the tray and move the extracted folder to the Recycle Bin. To move the app, enable startup again from the new folder. To update in place, exit the card, preserve `layout.json`, replace the program and scripts, then repeat the check.

## Refresh and privacy

- The card requests an update on startup and when activity begins. It targets 10 seconds while tasks run, even in the background. Concurrent tasks share a query process. About five seconds after the last one ends or is interrupted, the card checks again and releases that process.
- Idle checks run about every 60 seconds and pause while minimized. If monitoring fails, the usual fallback is 30 seconds. Slow requests and retries can extend these intervals.
- Quota requests use the bundled CLI’s `app-server --stdio` and `account/rateLimits/read`. This needs network access and uses the CLI’s login environment. You do not need to paste an API key. If you use multiple accounts, check which one the CLI uses.
- The app reads bytes from recent local JSONL session files under `CODEX_HOME\sessions` or `.codex\sessions` in your profile. It checks line prefixes for task events and turn IDs. The files can contain conversations. The card does not copy or upload the logs.
- The app examines window pixels in memory to find space. It does not save screenshots. While the menu is open, a temporary mouse hook detects outside clicks without logging them. Layout preferences go to `layout.json` beside the EXE. The optional startup scripts inspect local packages, events and tasks. See [compatibility notes](docs/compatibility.md).

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No card | Restore the client, wait for the main interface and check the tray. Try a wider window, a smaller card or the lower-right position. |
| Manual launch works but auto-start fails | Launch from Start and repeat the check. Missing event 201, restricted logs or task permissions can prevent registration. Manual use still works. |
| Scripts are blocked | Continue manually. If you trust and verified the release and policy permits, check the ZIP’s Properties for Unblock before extracting again. Respect managed-device policies. |
| Legacy task warning | An enabled `CodexUsageCard-ChatGPT` task was found. Check its target in Task Scheduler before deciding whether to migrate. The script leaves it alone. |
| Retrying, gray rings or a single ring | Hover to check status. Confirm login, connectivity and proxy settings. Previous readings turn gray after about 90 seconds of failed updates or a reset boundary. A single reported window produces a single ring. |
| Settings do not persist | Choose a user-writable folder. Disable startup before moving the app. |

When reporting a problem, include Windows and client versions, display scaling, reproduction steps and a redacted error. Do not attach credentials, raw session files or unredacted conversations.

## Build and test

From the repository root, run the following commands with the .NET Framework x64 compiler available. The executable is written to `outputs\CodexUsageCard.exe`. Tests use synthetic events and a mock service. They do not register tasks.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\tests\run.ps1
```

## Credits

The ring design draws on [Lorie7813/codex-usage-card](https://github.com/Lorie7813/codex-usage-card). This project uses the [MIT license](LICENSE) and preserves the [upstream MIT notice](src/LICENSE.reference.txt). It is an independent community project with no affiliation with or endorsement by OpenAI.

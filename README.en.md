# Codex Usage Card for Windows

[简体中文](README.md) · [Automatic startup](#automatic-startup) · [Troubleshooting](#troubleshooting) · [MIT license](LICENSE) · [Download for Windows](https://github.com/qcp0515/Codex-Usage-Card-Windows/releases)

See **how much quota remains, when it resets and how much context the current conversation uses**. The card looks for blank space along the right edge of the Codex window and follows it as you move or resize it.

![Light three-ring card with hover details and dark weekly and context rings with the settings menu](docs/images/preview.png)

*The previews use the app’s WPF controls with sample data. The app supports light and dark themes. Its interface is in Simplified Chinese.*

This unofficial C# and WPF utility runs as a separate overlay. It does not modify the desktop client or open a debugging port.

**v1.2.2**

- Fixed an issue where the card could move over a file preview or reappear as you scrolled. It now stays hidden until you close the right panel.
- Fixed an issue where the card could lose its context ring or disappear over a dark image viewer margin. The card keeps the context ring when space allows and avoids navigation arrows.

## Reading the rings and hover panel

- **Quota rings show the percentage left** for the periods your account reports, such as five hours, a week or a month. Their colors shift toward red as the balance falls.
- **The context ring shows the percentage used** in the current local conversation. It sits below the divider and shifts toward red as usage rises. The card follows the page the client records as selected. A background task writing to another log does not switch the reading.

The heading shows the plan reported by the quota request, for example **剩余额度 · Plus**. The card recognizes Free, Go, Plus, Pro, Team, Business, Enterprise and Edu. Missing or unrecognized plans leave the name blank. No extra request is needed.

| Example plan | Example quota rings |
| --- | --- |
| Free, Go | Monthly (月额度) |
| Plus | Five-hour and weekly |
| Pro | Weekly |

The account response determines the number of rings and the exact reset times. Check the countdown for the next monthly reset.

Hover to see local reset times, countdowns, tokens used and the size of the context window. The upper right shows task activity and the quota refresh interval. The footer shows the last successful quota check. If a query fails, the panel explains the problem and flags stale readings. Move the pointer between the card and panel to keep it open. It closes when you leave both.

![Plus with five-hour and weekly rings in light mode and Free with a monthly ring in dark mode](docs/images/hover.png)

New conversations show context usage as soon as the first complete usage record is available. In Settings and Profile the context ring turns gray and shows a dash until you return to the conversation.

The warning dots were inspired by [Context-watching-ball](https://github.com/erdan745-ctrl/Context-watching-ball). This card sets its own advisory levels based on the context window reported by the client. Between 258,400 and 475,000 tokens, the percentages vary linearly and are rounded to one decimal place.

| Context window (tokens) | Yellow · Watch usage | Orange · Consider compacting | Red · Consider a new chat |
| --- | ---: | ---: | ---: |
| 258,400 or fewer | 25% | 40% | 60% |
| 400,000 | 21.7% | 36.7% | 56.7% |
| 475,000 or more | 20% | 35% | 55% |

The dots are advisory. The card never compacts a conversation or starts a new one. The client may compact at a different point.

## Quota only

Right-click the card or tray icon and uncheck **显示上下文** (Show context). If your account reports one quota window, this leaves a single ring. The example below shows a weekly limit. Check the option again to restore the context ring.

![Weekly ring in light and dark themes with Show context turned off](docs/images/single-ring.png)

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
| 显示上下文 | Show or hide context usage in the card and hover panel |
| 最大化尺寸 / 窗口尺寸 | Adjust the size from 80% to 200%. Maximized and restored windows remember separate sizes and share the same position. |
| 右侧居中 / 恢复右下角 | Center on the right edge or return to the lower-right corner |
| 立即刷新 | Request an update |
| 隐藏卡片 / 显示卡片 | Pause or resume the card, new requests and session monitoring |
| 退出卡片 | Exit the current instance. This leaves any startup task in place. |

![Weekly quota ring colors at different remaining percentages](docs/images/colors.png)

In center-right mode the card can move up or down by up to a quarter of the window height to avoid controls such as image navigation arrows. It leaves the bottom 15% clear when moving down.

Opening the right panel in a local conversation hides the card while monitoring and quota checks continue. Switching tabs keeps it hidden until you close the panel.

When space is tight, the card can show only the quota rings and keep context in the hover panel. If even the quota rings do not fit, the card hides. It also hides when the client is minimized or another foreground window is maximized or full-screen on the same monitor. Smaller foreground windows can cover the card.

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

- The card requests an update on startup and when activity begins. It targets 10 seconds while tasks run, even in the background. Concurrent tasks share a query process. The card checks again about 5 and 15 seconds after the last task ends or stops, then releases the process. New activity cancels pending follow-ups. Instant text chats alone do not trigger faster polling.
- Idle checks run about every 60 seconds and pause while minimized. If monitoring fails, the usual fallback is 30 seconds. Slow requests and retries can extend these intervals.
- Quota requests use the bundled CLI’s `app-server --stdio` and `account/rateLimits/read`. This needs network access and uses the CLI’s login environment. You do not need to paste an API key. If you use multiple accounts, check which one the CLI uses.
- The app reads bytes from recent local JSONL session files under `CODEX_HOME\sessions` or `.codex\sessions` in your profile. It checks line prefixes for task events and turn IDs. The files can contain conversations. The card does not copy or upload the logs.
- With Show context enabled and the client visible, the card checks the selected page roughly every half second. It uses Windows SQLite in read-only mode to locate the session, then reads token counts incrementally from its log. This adds no network requests. Turning off Show context stops token reads. The card still checks the selected page and visibility of the right panel to decide when to hide.
- The card reads navigation and Thinking activity events from the desktop client log. It uses Windows UI Automation to read header buttons for profile detection and file previews that the client does not record. Panel detection stays active when the context ring is off. It does not save or upload these logs or UI details.
- The app examines window pixels in memory to find space. It does not save screenshots. While the menu is open, a temporary mouse hook detects outside clicks without logging them. Layout preferences go to `layout.json` beside the EXE. The optional startup scripts inspect local packages, events and tasks. See [compatibility notes](docs/compatibility.md).

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No card | Restore the client, wait for the main interface and check the tray. Try a wider window, a smaller card or the lower-right position. |
| Manual launch works but auto-start fails | Launch from Start and repeat the check. Missing event 201, restricted logs or task permissions can prevent registration. Manual use still works. |
| Scripts are blocked | Continue manually. If you trust and verified the release and policy permits, check the ZIP’s Properties for Unblock before extracting again. Respect managed-device policies. |
| Legacy task warning | An enabled `CodexUsageCard-ChatGPT` task was found. Check its target in Task Scheduler before deciding whether to migrate. The script leaves it alone. |
| Retrying or gray quota rings | Hover to check status. Confirm login, connectivity and proxy settings. Previous readings turn gray after about 90 seconds of failed updates or a reset boundary. |
| Context shows a dash or the wrong conversation | New or compacted conversations need a fresh usage record. Check that the conversation is local. Multiple windows can share one page record. Conflicting account records prevent selection. See [compatibility notes](docs/compatibility.md). |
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

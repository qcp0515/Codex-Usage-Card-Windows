# 兼容性与排查 / Compatibility notes

[中文首页](../README.md) · [English README](../README.en.md)

## 只读检查 / Read-only checks

在解压目录或已构建的仓库根目录执行。Run from the extracted folder or a built checkout.

~~~powershell
Get-AppxPackage -Name OpenAI.Codex | Select-Object Name,Version
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Enable-AutoStart.ps1 -CheckOnly
~~~

## 已验证的范围

本机环境为 Windows 11 x64（26200）、.NET Framework 4.8.1、OpenAI.Codex 26.1212.5555.0。本机实测了双额度加上下文的三环卡片、普通窗口和最大化之间切换后的悬停详情，以及同一窗口切换本地对话时的页面记录。仅返回周额度的情况使用模拟数据，未使用真实 Pro 账号测试。公开源码在含中文和空格的目录中通过构建和模拟测试。未在干净系统实际注册和移除新版任务。旧版 Windows、ARM64、其他渠道和客户端更新后的行为待验证。

**第一条命令没有结果**时，请检查当前 Windows 账号是否安装了目标应用包。卡片仅检查当前会话中的 ChatGPT.exe、路径中的 OpenAI.Codex_ 目录前缀及相邻的 resources\codex.exe。它会运行这个 CLI，未校验进程的包身份或数字签名。请只使用可信安装来源，把卡片放在他人不可写的目录并以普通权限运行。

**第二条命令没有找到事件**时，请完全退出客户端，从开始菜单重新打开后再试。脚本从应用清单取得包族名和应用 ID，在 Microsoft-Windows-AppModel-Runtime/Admin 中查找事件 201，同时匹配 ImageName 和 ApplicationName。历史记录可能已清除、通道不可用或权限不足。无需自行写入事件或开启安全审核。仍找不到时可手动启动。

[Windows 事件触发器](https://learn.microsoft.com/en-us/windows/win32/taskschd/eventtrigger)只监听后续匹配事件。预检发现历史记录并不保证下次启动也写入同一事件。任务以当前登录用户身份运行，但事件没有按用户筛选。多用户同时登录时，其他用户启动相同应用也可能唤起卡片。跟随模式找不到本会话的客户端时通常约三分钟后退出。

**能显示但没有读数**时，核对内置 CLI 的登录账号、网络和代理。查询通过 [Codex App Server](https://developers.openai.com/codex/app-server/) 的 account/rateLimits/read 发出。若未设置 HTTPS_PROXY、ALL_PROXY 和 NO_PROXY，程序会尝试将符合条件的本地回环 HTTP 系统代理传给查询子进程，不改系统设置。客户端能聊天不保证子进程能连接。

**刷新速度和位置可能变化**。程序监听近期会话文件，并约每两分钟重新查找最近十五分钟写入的记录。它从每行开头最多 512 字节中识别任务事件。日志格式改变、延迟写入或长时间没有新记录会影响判断。窗口是否加载、右侧是否空白由像素推断，缩放、主题或布局变化可能导致误判。

### 上下文显示“—”或与当前对话不符

1. 确认打开了“显示上下文”，并且是本地 Codex 对话。卡片通过 Windows 的 `winsqlite3.dll` 只读查询 `CODEX_HOME`（默认是用户目录下的 `.codex`）中的 `.codex-global-state.sqlite` 和 `state_5.sqlite`。前者提供 `desktop-last-route-v1`，后者把本地对话 ID 映射到 `sessions` 下的 `.jsonl` 文件。
2. 等待完整的 `token_count` 记录。上下文占用按 `last_token_usage.total_tokens / model_context_window` 计算。切换时最多扫描文件末尾 2 MiB，随后增量读取。新对话、刚压缩的对话、日志尾部没有完整统计或数据库被锁定时，读数可能暂时为空。压缩归档的 `.jsonl.zst` 不受支持。
3. 多个客户端窗口可能共用同一条页面记录，不能保证分别跟随。若存在多条账号页面记录，卡片会暂停显示上下文读数。客户端升级可能改变这些内部表或日志格式。遇到不兼容时可在右键菜单关闭上下文，继续查看额度。

## English

Local checks covered Windows 11 x64 build 26200, .NET Framework 4.8.1 and OpenAI.Codex 26.1212.5555.0 on one PC. Local checks covered two quota rings plus context, hover labels after restoring and maximizing the client, and page records while switching local conversations within one window. Weekly-only checks used simulated data without a live Pro account. The public sources built and passed mock tests in a path with spaces and Chinese characters. New task registration and removal on a clean PC, older Windows versions, ARM64, other distributions and future updates remain unverified.

**No package result.** Check the installation for your Windows user. The running card looks for ChatGPT.exe in the current session, an OpenAI.Codex_ path prefix and a nearby resources\codex.exe. It runs that CLI without verifying the package identity or signature. Use trusted installations, a folder other users cannot modify and a standard user account.

**No event.** Fully exit the client and launch it from Start. The script derives the app ID from the manifest and matches ImageName and ApplicationName in event 201 of Microsoft-Windows-AppModel-Runtime/Admin. History may have expired or the channel may be disabled or inaccessible. Use manual launch if needed. No synthetic event or security auditing is required.

The Windows event trigger responds to future matches. A past match cannot guarantee a future one. The task runs as the signed-in user, but the event filter does not distinguish users. Another signed-in user can trigger it. Follow mode normally exits after about three minutes without a client in its session.

**Missing readings.** Check the bundled CLI account, network and proxy. The card calls account/rateLimits/read through Codex App Server. If HTTPS_PROXY, ALL_PROXY and NO_PROXY are unset, it can pass a compatible loopback HTTP proxy from Windows to the child process without changing system settings.

**Timing and placement.** The file watcher rescans about every two minutes for sessions updated within fifteen minutes. Activity detection matches event data in up to the first 512 bytes of each line. Delayed writes, long pauses and format changes can affect the result. Pixel checks for readiness and blank space can misread unusual scaling, themes or layouts.


### Missing or unexpected context readings

1. Enable **显示上下文** and open a local Codex conversation. The card uses Windows `winsqlite3.dll` to open two databases read-only under `CODEX_HOME` (by default, `.codex` in your profile). It checks `desktop-last-route-v1` in `.codex-global-state.sqlite`, then looks up the local thread ID in `state_5.sqlite` to find its `.jsonl` file under `sessions`.
2. Wait for a complete `token_count` event. The card calculates usage as `last_token_usage.total_tokens / model_context_window`. When switching conversations, it scans up to the last 2 MiB of the log and then reads new entries incrementally. It may show a dash for a new or recently compacted conversation, a locked database or a log with no recent complete usage record. Compressed `.jsonl.zst` files are unsupported.
3. Multiple windows can share the same page record, so independent tracking per window is unreliable. The card suppresses context readings if it finds more than one account route. Client updates may change the internal tables or log format. If this happens, turn off Show context and keep using the quota rings.

## 设置与个人资料页 / Settings and Profile

程序从客户端应用包的 `LocalCache/Local/Codex/Logs` 目录中定位当前主进程日志。首次最多检查末尾 512 KiB，之后按新增内容读取，识别主窗口的 `ownerRoutePath`。页面状态不会改写“显示上下文”偏好。日志格式、窗口编号或安装渠道不同，可能导致页面识别失效，卡片此时可能沿用上一条对话的读数。

The card locates the current main process log under the app package’s `LocalCache/Local/Codex/Logs`. It reads up to the last 512 KiB initially and checks appended entries for the main window’s `ownerRoutePath`. This leaves your context preference unchanged. Different log formats, window IDs or installation channels can prevent detection, so the previous conversation’s reading may remain visible.

从头像菜单直接打开个人资料时，卡片会通过 Windows UI 自动化检查客户端标题栏中的“编辑个人资料”和“分享个人资料”按钮。只展开头像菜单不会清空读数。检测到设置或个人资料后，上下文显示灰环和横杠。其他语言、不同的窗口结构或独立弹窗可能影响识别。

For direct profile navigation, Windows UI Automation checks for both Edit profile and Share profile in the client header. Opening the avatar menu alone keeps the current reading. On recognized settings and profile pages the context ring is gray and shows a dash. Button names in Simplified Chinese and English are supported. Other languages, separate dialogs or layout changes may prevent detection.

## 右侧面板与共享额度 / Right panel and shared quota

在 OpenAI.Codex 26.1215.2850.0 上，卡片通过当前本地对话的 `thread-tab-routes-v1` 记录核对右侧面板的展开状态（`topology.right.open`）。面板展开时隐藏卡片，收起后即使留有标签记录也会恢复。关闭上下文圆环不影响这项判断。卡片不会把上下文切换到侧聊。

部分临时文件预览展开时，客户端的记录仍显示面板已关闭。卡片还会通过 Windows UI 自动化检查客户端标题栏的“隐藏标签页”按钮，并在移动或缩短卡片前复查。已在简体中文界面验证。代码也匹配英文 Hide tabs，其他语言或标题栏布局变更可能影响识别。

Chat 高级推理的检测依赖本地客户端日志中的 `local-chatgpt` 会话准备和结束事件。每个会话独立计数，结束事件缺失时这条记录最多保留两小时。日志延迟、截断、格式改变或其他设备上的活动都可能导致识别不全。刷新间隔取决于本机识别到的任务，额度读数来自 CLI。

On OpenAI.Codex 26.1215.2850.0, the card checks the current local thread’s `thread-tab-routes-v1` record for `topology.right.open`. The card hides whenever the panel is open, even with the context ring disabled. Saved tabs in a closed panel do not hide the card. Context stays tied to the main conversation.

Some temporary file previews leave the saved panel flag off. The card also checks the client header for the Hide tabs button through Windows UI Automation and checks again before moving or shortening the card. This was tested in Simplified Chinese. The code also matches the English label. Other languages or changes to the header may affect detection.

The card tracks Thinking sessions independently using local `local-chatgpt` start and end events. An unmatched start expires after two hours. Delayed or truncated logs, format changes and activity on other devices can lead to missed tasks. Local activity determines the polling interval. The CLI supplies the actual quota readings.

## 套餐和周期 / Plans and periods

套餐名称取自额度响应中的 `planType`。卡片将 30 天的窗口标为“月额度”，Free 和 Go 还支持 28、29、31 个整天的窗口。其他周期按接口返回的时长显示。重置时间使用 `resetsAt`，不假定每月 1 日重置。Plus 已在本机验证，Free 和 Go 使用模拟数据测试。

The card reads `planType` from the quota response. A 30-day window displays as 月额度. On Free and Go this also covers 28, 29 and 31 whole days. Other periods follow the reported duration. The countdown uses `resetsAt` without assuming a reset on the first of the month. Plus was checked locally. Free and Go were tested with simulated data.

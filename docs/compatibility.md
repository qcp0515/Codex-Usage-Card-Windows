# 兼容性与排查 / Compatibility notes

[中文首页](../README.md) · [English README](../README.en.md)

## 只读检查 / Read-only checks

在解压目录或已构建的仓库根目录执行。Run from the extracted folder or a built checkout.

~~~powershell
Get-AppxPackage -Name OpenAI.Codex | Select-Object Name,Version
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Enable-AutoStart.ps1 -CheckOnly
~~~

## 已验证的范围

本机环境为 Windows 11 x64（26200）、.NET Framework 4.8.1、OpenAI.Codex 26.1212.5555.0。本机实测了双环悬停和右键菜单。单环使用模拟数据验证，未使用真实 Pro 账号测试。公开源码在含中文和空格的目录中通过构建和模拟测试。未在干净系统实际注册和移除新版任务。旧版 Windows、ARM64、其他渠道和客户端更新后的行为待验证。

**第一条命令没有结果**时，请检查当前 Windows 账号是否安装了目标应用包。卡片仅检查当前会话中的 ChatGPT.exe、路径中的 OpenAI.Codex_ 目录前缀及相邻的 resources\codex.exe。它会运行这个 CLI，未校验进程的包身份或数字签名。请只使用可信安装来源，把卡片放在他人不可写的目录并以普通权限运行。

**第二条命令没有找到事件**时，请完全退出客户端，从开始菜单重新打开后再试。脚本从应用清单取得包族名和应用 ID，在 Microsoft-Windows-AppModel-Runtime/Admin 中查找事件 201，同时匹配 ImageName 和 ApplicationName。历史记录可能已清除、通道不可用或权限不足。无需自行写入事件或开启安全审核。仍找不到时可手动启动。

[Windows 事件触发器](https://learn.microsoft.com/en-us/windows/win32/taskschd/eventtrigger)只监听后续匹配事件。预检发现历史记录并不保证下次启动也写入同一事件。任务以当前登录用户身份运行，但事件没有按用户筛选。多用户同时登录时，其他用户启动相同应用也可能唤起卡片。跟随模式找不到本会话的客户端时通常约三分钟后退出。

**能显示但没有读数**时，核对内置 CLI 的登录账号、网络和代理。查询通过 [Codex App Server](https://developers.openai.com/codex/app-server/) 的 account/rateLimits/read 发出。若未设置 HTTPS_PROXY、ALL_PROXY 和 NO_PROXY，程序会尝试将符合条件的本地回环 HTTP 系统代理传给查询子进程，不改系统设置。客户端能聊天不保证子进程能连接。

**刷新速度和位置可能变化**。程序监听近期会话文件，并约每两分钟重新查找最近十五分钟写入的记录。它从每行开头最多 512 字节中识别任务事件。日志格式改变、延迟写入或长时间没有新记录会影响判断。窗口是否加载、右侧是否空白由像素推断，缩放、主题或布局变化可能导致误判。

## English

Local checks covered Windows 11 x64 build 26200, .NET Framework 4.8.1 and OpenAI.Codex 26.1212.5555.0 on one PC. Dual-ring hover and menu interactions were tested locally. Single-ring checks used simulated data without a live Pro account. The public sources built and passed mock tests in a path with spaces and Chinese characters. New task registration and removal on a clean PC, older Windows versions, ARM64, other distributions and future updates remain unverified.

**No package result.** Check the installation for your Windows user. The running card looks for ChatGPT.exe in the current session, an OpenAI.Codex_ path prefix and a nearby resources\codex.exe. It runs that CLI without verifying the package identity or signature. Use trusted installations, a folder other users cannot modify and a standard user account.

**No event.** Fully exit the client and launch it from Start. The script derives the app ID from the manifest and matches ImageName and ApplicationName in event 201 of Microsoft-Windows-AppModel-Runtime/Admin. History may have expired or the channel may be disabled or inaccessible. Use manual launch if needed. No synthetic event or security auditing is required.

The Windows event trigger responds to future matches. A past match cannot guarantee a future one. The task runs as the signed-in user, but the event filter does not distinguish users. Another signed-in user can trigger it. Follow mode normally exits after about three minutes without a client in its session.

**Missing readings.** Check the bundled CLI account, network and proxy. The card calls account/rateLimits/read through Codex App Server. If HTTPS_PROXY, ALL_PROXY and NO_PROXY are unset, it can pass a compatible loopback HTTP proxy from Windows to the child process without changing system settings.

**Timing and placement.** The file watcher rescans about every two minutes for sessions updated within fifteen minutes. Activity detection matches event data in up to the first 512 bytes of each line. Delayed writes, long pauses and format changes can affect the result. Pixel checks for readiness and blank space can misread unusual scaling, themes or layouts.

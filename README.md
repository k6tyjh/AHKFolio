# AHKFolio

<p align="center"><strong>English</strong> · <a href="./README.zh-CN.md" lang="zh-CN">简体中文</a></p>

AHKFolio is a Windows desktop app for launching AutoHotkey v2 scripts with global hotkeys. Assign a shortcut without editing the script, or open the transparent, click-through overlay to see which shortcuts are active while you work in another app.

## Getting started

AHKFolio runs on **Windows x64** and requires the **.NET 10 Windows Desktop Runtime** and **AutoHotkey v2**. AutoHotkey is not bundled. The manager does not require administrator privileges. The desktop interface is in Simplified Chinese; the steps below include the labels you will see.

Use the Windows x64 package `AHKFolio-<version>-win-x64.zip` and its matching `.sha256` file. Compare `Get-FileHash -Algorithm SHA256 <downloaded-zip>` with the checksum, extract the whole ZIP and run `AHKFolio.exe`. The binary is unsigned. To create the ZIP locally, [build from source](#building-from-source), then run `./tools/package.ps1`. Both files are written to `artifacts/release`.

![Script list with active hotkeys and per-script actions, using sample data](./docs/images/script-library.png)

1. **Add a script.** Click **导入** (Import) to add a trusted `.ahk` file, or **新建脚本** (New script) to create one. Importing a file does not run it. If the app cannot find AutoHotkey, open **设置** (Settings) and select the v2 interpreter, such as `v2/AutoHotkey64.exe`, not the launcher.
2. **Assign a global hotkey.** Click the shortcut in the script's row and choose a key combination. If another app has claimed it, release it there and click **重试** (Retry). If you try to replace a working shortcut and the new one fails, the old one stays active. Disabling a hotkey does not stop a running script.
3. **Edit the script.** Choose **⋯ → 编辑脚本** (Edit script). `Ctrl+S` saves to the original file without closing the editor. Returning to the list keeps an unsaved draft for this session. Both the Run button and the hotkey execute the **saved file**, not the draft.
4. **Show the shortcut overlay.** Choose **快捷键速查 → 显示快捷键速查表**. It stays on top and lets clicks pass through to the app underneath. Use **调整速查表位置** to drag it, then lock it again. Under **悬浮窗不透明度**, drag the slider or type a percentage (45–100%). Changes preview live; confirm to save or cancel to revert. The same controls are in the tray menu.
5. **Choose what closing the window does.** Under **设置 → 点击主窗口 × 时**, choose hide to tray (default), minimize to the taskbar, or quit. Hiding and minimizing leave hotkeys and the overlay active. When quitting, AHKFolio warns about unsaved drafts or scripts it launched that are still running. **退出键册** in the tray menu explicitly quits the manager.

## Building from source

Install the **.NET 10 SDK** on Windows x64, then run this in PowerShell from the repository root:

```powershell
./tools/build.ps1
```

The script restores offline (no third-party NuGet packages), builds the solution, runs the core and file tests, and publishes the app to `artifacts/publish/<version>/win-x64/AHKFolio.exe`. Use `-DotNet` to select a specific SDK executable.

Add `-WindowsTests` to run the desktop checks as well. They briefly open test windows, register and release test hotkeys, and run a temporary AutoHotkey script that writes `OK` in an isolated directory. The checks cover registration conflicts, hotkey message delivery, Chinese file paths, the script working directory, editor drafts, and overlay focus and click-through behavior. They do not send keystrokes into your active app. Physical multi-monitor and mixed-DPI setups still need manual testing.

## Files and settings

| What | Where |
| --- | --- |
| Architecture and UI prototype | [Architecture notes (Chinese)](./docs/架构设计.md), [HTML prototype](./docs/prototype/index.html) |
| Application code | [Core](./src/AHKFolio.Core), [Windows desktop app](./src/AHKFolio.Desktop) |
| Tests and build tools | [Tests](./tests/AHKFolio.Tests), [Tools](./tools) |
| Build output, test screenshots, and published app | `artifacts/build`, `artifacts/test-results`, `artifacts/publish` |
| User configuration | `%LOCALAPPDATA%\AHKFolio\workspace.json`, with a `.bak` backup and a sibling `logs` folder |
| Your scripts | New scripts default to `AHKFolio/Scripts` under Documents. Imported files stay in place; removing a script from the list does not delete the file. |

Icons are from Lucide. The [icon license](./src/AHKFolio.Desktop/UI/Assets/Lucide-LICENSE.txt) is included with the app.

## Project resources

[Changelog](./CHANGELOG.md) · [Contributing](./CONTRIBUTING.md) · [Code of conduct](./CODE_OF_CONDUCT.md) · [Report a security issue](./SECURITY.md) · [Third-party notices](./THIRD-PARTY-NOTICES.md)

**Original author:** [k6tyjh](https://github.com/k6tyjh). AHKFolio is licensed under the [MIT License](./LICENSE). Third-party components retain their own notices.

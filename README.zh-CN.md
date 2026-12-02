# 键册 · AHKFolio

<p align="center"><a href="./README.md" lang="en">English</a> · <strong>简体中文</strong></p>

键册让你用全局快捷键启动 Windows 上的 AutoHotkey v2 脚本，不必为了换键而修改脚本。忘了某个组合键时，可以打开透明悬浮速查表，在当前窗口查看已启用的绑定。

## 启动与第一次使用

使用 `AHKFolio-<版本号>-win-x64.zip` 和同名 `.sha256` 文件。用 `Get-FileHash -Algorithm SHA256 <ZIP路径>` 核对哈希，解压整个 ZIP，再运行 `AHKFolio.exe`。要在本地生成这两个文件，按下方「构建和验证」编译，再运行 `./tools/package.ps1`，输出在 `artifacts/release`。程序未签名，需要 Windows x64、.NET 10 **Windows Desktop Runtime** 和 **AutoHotkey v2**；不自带解释器，不需要管理员权限。

![脚本列表、热键状态和操作菜单，使用测试数据](./docs/images/script-library.png)

1. 启动后导入一个自己信任的 `.ahk`，或点「新建脚本」。脚本库初始为空，导入不会运行文件。设置中可以选择真正的 v2 解释器，例如 `v2/AutoHotkey64.exe`，不用选择启动器。
2. 点行内的快捷键，选择修饰键和字母、数字或功能键后应用。已被占用的键显示「注册失败 · 重试」；可在占用解除后点状态重试。改键失败时原来的有效键继续使用。停用只释放热键，不结束已启动的脚本。
3. 点「⋯ → 编辑脚本」，保存写回实际文件。`Ctrl+S` 保存但不关窗口。「返回列表」保留本次草稿；运行按钮和全局快捷键只执行**磁盘上已保存的版本**。
4. 从「快捷键速查 → 显示快捷键速查表」打开透明悬浮窗。默认置顶并让鼠标穿过。选「调整速查表位置」才可拖动；完成后再次锁定。选「悬浮窗不透明度」可拖动横向滑杆或在右侧输入 45–100 的整数。已显示的悬浮窗会实时预览；确定保存，取消恢复。托盘有同一入口。
5. 在「设置 → 点击主窗口 × 时」选择收起到系统托盘（默认）、最小化到任务栏或退出程序。选择立即保存，重启后仍有效。前两种模式保留热键和悬浮窗；选择退出时，若有未保存草稿或仍在运行的脚本会先提醒。托盘和设置里的「退出键册」始终用于真正退出。

## 文件放在哪里

| 内容 | 位置 |
| --- | --- |
| 架构及 HTML 设计稿 | `docs/架构设计.md`、`docs/prototype/index.html` |
| 核心规则、桌面界面与系统集成 | `src/AHKFolio.Core`、`src/AHKFolio.Desktop` |
| 隔离测试、开发工具 | `tests/AHKFolio.Tests`、`tools` |
| 构建、验收截图、可运行发布包 | `artifacts/build`、`artifacts/test-results`、`artifacts/publish` |
| 用户配置和最近有效备份 | `%LOCALAPPDATA%\AHKFolio\workspace.json` 和 `.bak`；运行日志在旁边的 `logs` 目录 |
| 用户脚本 | 新建默认到 Windows「文档」下 `AHKFolio/Scripts`；导入只引用原路径，移除不会删除原文件 |

## 构建和验证

在 Windows x64 的 PowerShell 中从项目根目录运行：

```powershell
./tools/build.ps1
```

这会离线还原（不需要第三方 NuGet 包）、编译、执行核心与文件测试，然后发布桌面程序。可用 `-DotNet` 指定 .NET 10 SDK 的 `dotnet.exe`。加 `-WindowsTests` 还会短暂打开验收窗口、申请并释放测试热键、在临时目录运行一个仅写入 `OK` 的 AHK 脚本。

Windows 验证覆盖系统注册冲突与释放、热键消息分发、中文路径执行、工作目录、草稿及保存、悬浮窗前台焦点和锁定/解锁鼠标命中。消息分发测试不模拟在用户正在使用的键盘上打字。跨进程实际输入、多屏热拔插和不同 DPI 的物理显示器需另行手动验收。

图标：Lucide，许可随桌面项目资源及发布包分发。

## 项目资源

[更新记录](./CHANGELOG.md) · [贡献指南](./CONTRIBUTING.md) · [社区行为准则](./CODE_OF_CONDUCT.md) · [安全问题反馈](./SECURITY.md) · [第三方许可](./THIRD-PARTY-NOTICES.md)

**原作者：** [k6tyjh](https://github.com/k6tyjh)。AHKFolio 采用 [MIT 许可证](./LICENSE)，第三方组件保留各自的许可声明。

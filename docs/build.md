# 构建与安装 Qrow

[项目导航](README.md) · [版本与下载](../README.md#下载与安装) · [平台配置](providers.md) · [测试须知](testing.md)

直接使用 Qrow 可从[官网下载 1.0](https://yolotd.github.io/Qrow/#download)，或从 [GitHub Release](https://github.com/Yolotd/Qrow/releases/tag/v1.0) 获取便携版。下面的构建命令用于 `main` 上的 1.1 开发源码。

## 从源码构建

准备 Windows 11 x64、.NET 8 SDK、Node.js 22 或更高版本和 PowerShell 7。在项目根目录用 PowerShell 7 运行以下命令。

```powershell
npm.cmd ci --prefix src/ui --ignore-scripts --no-audit --no-fund
./tools/build.ps1
./tools/test.ps1
```

首次构建需要联网下载前端依赖和 Microsoft WebView2 SDK。构建脚本校验 SDK 的 SHA-256，编译界面、Windows 宿主、安装器与测试程序。默认测试使用离线样例，检查包内文件和哈希。

## 安装版和便携版

安装时可更改目录，默认勾选「创建桌面快捷方式」。便携版请完整解压，更新时先退出程序。1.0 安装版支持检查更新，便携版没有安装记录。

默认从 `main` 构建的版本一次展示一个平台，不接入官方更新。要对照测试，请解压到独立目录，避免覆盖正在使用的安装版。独立目录仍会使用当前 Windows 用户的本机数据。需要隔离账号时，请使用另一个 Windows 用户。

两种方式均需 Windows 自带的 .NET Framework 4.8 和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。运行主程序无需 Node.js 或 .NET SDK。

| `dist/` 中的文件 | 用途 |
| --- | --- |
| `Qrow-Setup.exe` | 安装到当前用户目录。自行构建的安装器默认未签名。 |
| `Qrow-win-x64.zip` | 完整解压后运行 `Qrow.exe`，保留同目录下的 DLL 和许可文件。 |
| `Qrow-Tester.zip` | 交给测试者的安装器和[测试须知](testing.md)。 |
| `SHA256SUMS.txt` | 上述三个文件的 SHA-256 校验值。 |

默认安装位置为 `%LOCALAPPDATA%\Programs\Qrow`。点「更改」可另选本机目录。安装后可从开始菜单打开 Qrow。手动更新或卸载时，从托盘右键退出 Qrow，再次运行安装器。

1.0 正式安装版默认不开机自启。当前 `main` 构建的安装版首次安装时默认开启，可在设置或托盘右键菜单取消。便携版不会自动注册开机自启。

安装器只安装 Qrow。以 Antigravity 为例，先安装并登录 Google 的 [Antigravity CLI](https://antigravity.google/docs/getting-started/?tab=cli)，再到「我的 AI」刷新。其他平台的登录要求和分区授权见[平台配置](providers.md)。

## 任务栏与刷新

- Qrow 使用独立浮窗，不修改 Windows Explorer。优先适配主屏底部、图标居中的任务栏。全屏、自动隐藏或空间不足时，可从系统托盘打开。
- 每个平台占一行，优先显示 5 小时额度，其次是周额度，再回退到其他可用周期。没有有效上限时不推算百分比。详情按模型组显示可用窗口。
- 刷新间隔可选 1、5、10 或 15 分钟，默认 5 分钟。手动查询至少间隔 12 秒。重置时间早于下次轮询时会提前查询，休眠恢复后会检查是否到期。
- Antigravity 最多提前 12 秒查询，遇到重置则跳过预取。其他平台独立更新。登录失效或账号冲突时，Qrow 会移除对应读数。
- 直接接口限流时优先遵守服务商的 `Retry-After`，未给出等待时间时默认暂停 15 分钟。服务商的统计可能延迟，刷新频率不代表数据精度。
- 支持多账号的版本在设置了独立 `CODEX_HOME` 时，可将默认目录的 Codex 读数单列。未激活账号不会沿用当前账号的额度。

## 可选验证

`./tools/test.ps1 -Live` 会通过当前用户已登录的客户端查询真实额度，并执行隔离的原生交互测试。测试日志和截图可能含有个人信息，请勿作为公开演示资料。

界面回归和 README 配图需要本机安装 Edge，且 Node.js 能加载 `playwright` 模块。两项均使用合成数据，可分别执行。

```powershell
node tests/panel.cjs
node tools/readme.cjs
```

第一项在构建后运行。第二项只读取[官网演示](../website/README.md)，离线生成 `docs/media/qrow-light.png` 和 `docs/media/qrow-dark.png`，无需安装 Qrow。

分发前按[发布检查](release.md)核验安装包和第三方声明。只分发构建产物，避免打包整个工作区或本机运行目录。

## 源码位置

- [src](../src/) 包含原生宿主、平台适配、安装器、页面和资源。
- [tools](../tools/) 和 [tests](../tests/) 存放构建脚本与测试。
- [官网](../website/README.md)和[交互原型](../design/README.md)使用演示数据。

# Qrow 1.0

在 Windows 11 x64 任务栏的天气旁查看 AI 额度和余额。点击平台图标查看详情，点击「+N」打开总览，点弹窗外收起。任务栏空间不足、应用全屏或任务栏自动隐藏时，也可以从系统托盘打开 Qrow。

[支持的平台](#数据源和边界) · [隐私与安全](SECURITY.md) · [源码构建](#从源码构建) · [MIT 许可证](LICENSE)

## 安装与使用

- 在 Windows 11 打开 `Qrow-Setup.exe`，默认安装到 `%LOCALAPPDATA%\Programs\Qrow`。点「更改」选择本机目录，核对最终路径后安装。开始菜单会增加“Qrow”。退出后再次运行安装包可按上次位置更新或卸载。安装包尚未签名。
- 也可将 `Qrow-win-x64.zip` 完整解压后运行 `Qrow.exe`。需要 Windows 自带的 .NET Framework 4.8 和 [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/)。无需 Node.js 或 .NET SDK 即可使用主程序。
- 反重力使用 Google 的 [Antigravity CLI](https://antigravity.google/docs/getting-started/?tab=cli)。已安装用户直接使用。缺失时可在「我的 AI」中查看官方安装指引。安装器只安装 Qrow。Git 仓库和分发包不含 Google 可执行文件。
- 只显示有有效读数的平台，每个平台占一行。首页与任务栏优先显示 5 小时额度，其次每周，再显示其余可用周期。详情按模型组只读展示。没有可用上限时不猜百分比。
- Codex 详情显示脱敏邮箱与套餐。总览取当前账号的 Codex 主额度。支持会话列表的客户端还会列出未激活账号。Qrow 不自动切换登录，不把当前账号额度复制给其他会话。独立设置了 `CODEX_HOME` 时，默认目录的读数在详情单列。
- 点「我的 AI」查看各平台的识别状态和诊断。点刷新按钮可立即查询，连续查询至少间隔 12 秒。右键托盘可退出。不设置开机自启。
- 点击图标、文字或同一格内的留白打开详情，不触发查询。启动后默认每 5 分钟自动刷新，可选 1、5、10 或 15 分钟。重置时间早于下次轮询时会提前查询。休眠后检查是否到期。反重力在常规刷新前最多 12 秒开始查询，结果一到就显示，涉及重置时跳过预取。等待反重力时其他平台可独立刷新。
- 刷新期间保留本次运行中最后一次成功读数，按平台更新。临时连接失败和限流时保留上次时间，任务栏用「≈」标出旧读数。窗口到期后显示「—」，登录失效或账号冲突时撤下该读数。可在「我的 AI」查看原因。
- 收到限流提示会暂停相应来源，直接接口优先按服务端 Retry-After 等待，未给出时本次运行默认暂停 15 分钟。服务商可能延迟更新。本程序不保证秒级实时或任何刷新频率下的账号安全。
- 这是独立浮窗，不修改 Windows Explorer。任务栏适配以主显示器、底部居中排列为主。其他位置和自定义外壳可能只显示托盘。

## 数据源和边界

|平台|当前实现|
|---|---|
|Codex|本机 App Server 查询实际返回的窗口，商店安装和常见 CLI 路径均有检查|
|Antigravity|检测官方 agy 的 usage 命令并查询结构化结果，按模型组拆分小时与周额度，不要求桌面版保持打开|
|GitHub Copilot|已登录的 GitHub CLI 查询额度快照。该接口未公开承诺兼容，缺少有效上限时显示原因|
|Kimi Code、智谱 BigModel 与 Z.ai、MiniMax|国内和海外分别授权，已验证六条路径的未授权响应和额度样例，尚待真实订阅验证。见[配置与参考](docs/providers.md)|
|Claude Code、Grok Build|尝试 CLI 只读查询，部分账号或客户端不会返回可用额度，桌面版已登录也可能没有 CLI 授权。|
|Cursor、Gemini CLI|提供检测或说明|
|DeepSeek|本机授权后查询 API 余额，按人民币或美元分别显示，切换「已用」不改变余额。通过样例验证，未验证真实付费账号|

没有输入额度的表单。程序不调用聊天或生成接口，不提取浏览器 Cookie，不读取会话正文。使用已存在的命令行登录会向相应平台查询。个人设置和可选的分区授权分别加密保存在当前用户的本机目录。打开「我的 AI」进入平台的「本机授权」可连接或断开对应的套餐。分发版不保留额度历史，不含开发用的诊断截图功能。测试用截图和控制台输出可能带有个人额度，禁止作为公开演示资料。

第三方授权、代码出处和品牌使用范围见[许可核查表](docs/licensing.md)。

## 从源码构建

在 Windows 11 x64 上安装 .NET 8 SDK、Node.js 22+、PowerShell 7，然后在项目根目录运行以下命令。

```powershell
npm.cmd ci --prefix src/ui --ignore-scripts --no-audit --no-fund
./tools/build.ps1
./tools/test.ps1
```

构建脚本获取微软 WebView2 SDK 并校验哈希，编译 WinForms、前端、安装器和离线读取器测试。产物位于 `dist/`。外部测试可分发 `Qrow-Tester.zip`，内含安装包和[测试须知](docs/testing.md)。另有便携 ZIP 和 SHA-256 校验文件，勿打包本机整个运行目录。可选的 `./tools/test.ps1 -Live` 使用当前用户已登录的客户端查询真实额度，执行隔离的原生交互测试。测试不会控制第三方窗口。

可选界面回归测试需要 Edge 和 Node.js 可加载的 `playwright` 模块。构建后运行 `node tests/panel.cjs`。该测试只使用合成样例。

## 仓库

- `src/` 存放原生宿主、平台适配、安装器、页面与资源。
- `tools/` 和 `tests/` 存放构建脚本和测试。
- [数据源与参考项目](docs/providers.md)记录取数方式和来源。[安全说明](SECURITY.md)说明隐私与反馈范围。
- [官网](website/README.md)和[交互原型](design/README.md)使用演示数据。[发布检查](docs/release.md)说明分发前的验证步骤。

## 许可

Qrow 自有代码按 [MIT](LICENSE) 分发。第三方组件遵循各自许可，见 [Liquid Glass UI 与前端依赖](src/ui/THIRD-PARTY-NOTICES.txt) 和 [Lobe Icons](src/assets/LICENSE-Lobe.txt)。平台名称与标志仅用于识别服务，MIT 许可不授予第三方商标权。

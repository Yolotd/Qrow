# 发布前检查

1. 在干净的 Windows 11 x64 环境按[构建说明](build.md)构建。运行离线及可选的真实接口测试。确认不依赖任何个人的工作目录、截图、账号文件或本机工具缓存。
2. 在标准用户环境验证未安装 WebView2、缺少 CLI、首次登录、跨版本更新、无网和恢复联网。独立测试不同显示器排列、缩放、任务栏自动隐藏和全屏应用。
3. 安装包及 ZIP 仅使用构建脚本的允许清单。不要直接压缩工作区或整个 dist 目录。对照 SHA256SUMS.txt 检查完整性。复核第三方通知，确认安装器没有附带或下载第三方工具。
4. 使用独立测试账号核实所有标为“样例测试”的平台，遇到不明字段保留未识别状态。不要将未验证的平台列为已实测。
5. 核对应用与安装器版本、签名状态、MIT 及第三方声明，复核图标与名称使用范围。每次提交后重新生成源码包并运行以下检查。自动扫描无法替代人工复核提交者、历史和附件。

## 1.1 官方通道

默认构建为自编译版，不连接官方更新。受信任的维护者在专用 Windows 环境运行 `./tools/build.ps1 -Official` 并执行 `./tools/test.ps1`。只有公钥与本机签名凭据匹配才可签发官方包。发布私钥与买断授权私钥分开保管，不允许上传到 Git、Pages 或通用 CI。

正式版必须把同次构建的 `dist/update-proof.txt` 完整一行附在 Release 正文最后。此签名绑定标签、文件长度和 SHA-256。修改安装器后必须重新生成签名与校验文件。草稿中先核验全部附件和更新路径。缺少签名、签名错误或文件被替换时，1.1 客户端不得执行对应更新。不得用降级方式代替修复版本。发布前请先验证失败重试、断网、旧安装记录迁移和更高版本恢复。

## 发布更新

同步修改 `src/Version.cs`、`src/Qrow.manifest` 与 `tools/test.ps1` 的版本断言。构建并测试后，在 Yolotd/Qrow 的 GitHub Releases 发布稳定版本。标签使用与安装器匹配的版本号，例如 `v1.0.1`，正文写面向用户的更新说明。上传文件名为 `Qrow-Setup.exe` 的安装器，核对 GitHub 提供的 SHA-256 与本机构建一致。草稿、预发布和单独推送 main 均不会触发稳定版提示。

## 测试口径

在交互式 Windows 11 桌面运行以下可选测试。两个诊断程序均不随 Qrow 分发。

- `--exercise` 检查桌面窗口识别，在天气旁短时显示测试条并验证层级恢复。`--switch` 和 `--fullscreen` 需要 Qrow 运行且额度条可见，会切换测试窗或短暂全屏。另用 Win+D 手动检查真实桌面切换。
- GlassProbe 使用模拟额度和空白授权窗。默认检查红蓝底色，`--resize` 检查收起重开、长短面板切换及透色均匀性，`--menu` 检查托盘菜单。测试窗口截图只保存在本机 `build/checks/glass`，勿在测试窗口输入真实信息。

~~~powershell
./tools/build.ps1 -StripProbe
./build/StripProbe.exe --exercise
./build/StripProbe.exe --switch
./build/StripProbe.exe --fullscreen
./tools/build.ps1 -GlassProbe
./build/checks/glass/GlassProbe.exe
./build/checks/glass/GlassProbe.exe --resize
./build/checks/glass/GlassProbe.exe --menu
~~~

提交后运行以下命令。脚本检查可达 Git 历史中的常见敏感文件和密钥格式，并检查安装器及三个 ZIP 中的本机路径。仍需人工复核提交者、提交信息和发布附件。

~~~powershell
git archive --format=zip --prefix=Qrow/ -o dist/Qrow-source.zip HEAD
./tools/check-release.ps1
~~~

隐私测试会在一次性目录校验 Windows 用户权限、加密读写、地区绑定、修改授权、重复授权拦截、断开授权、文件篡改以及子进程环境过滤。还需使用两个真正独立的 Windows 账户做交叉验证。见[测试须知](testing.md)。

离线测试覆盖真实值为零、未提供上限、不同周期共存、缺少重置时间、五小时优先、定时预取、限流等待、旧读数保留和失效、时钟跳变、Kimi 新旧结构、智谱及 MiniMax 的计量差异。安装测试只在临时目录创建快捷方式，复测升级与卸载，不触及用户的实际开始菜单。

真实测试运行相同源代码单独编译的 QuotaDiagnostics.exe，并使用隔离的 WebView2 配置。发布版 Qrow.exe 不编译诊断截图逻辑，自动化测试会检查这一点。记录初始化与首轮取数时间、读数平台数、详情展开、切换用量方向、周期选择、热展开帧间隔和定时刷新。为缩短验证时间，测试会将下一轮到期时刻提前，生产默认间隔仍为 5 分钟。帧间隔是 WebView2 动画回调间隔，不是屏幕呈现保证。

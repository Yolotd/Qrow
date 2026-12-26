# Qrow 项目导航

[https://yolotd.github.io/Qrow/](https://yolotd.github.io/Qrow/)　·　[项目首页](../README.md)　·　[1.0 正式版](https://github.com/Yolotd/Qrow/releases/tag/v1.0)　·　[贡献指南](../CONTRIBUTING.md)

官网提供 1.0 安装包，`main` 是 1.1 开发源码。想对照正式版的行为，可直接查阅 [v1.0 源码](https://github.com/Yolotd/Qrow/tree/v1.0)。账号和更新方式见[下载与安装](../README.md#下载与安装)，开机自启见[安装版和便携版](build.md#安装版和便携版)。

## 使用与排查

| 遇到的情况 | 对应说明 |
| --- | --- |
| 第一次安装，或想用便携版 | [安装位置与运行环境](build.md#安装版和便携版) · [首次连接](../README.md#第一次使用) |
| 已登录，却没有套餐名、额度或重置时间 | [各平台读取条件](coverage.md) · [接口与备用入口](providers.md) |
| 想添加账号、固定展示或停止跟踪 | [账号管理](accounts.md) |
| 图标没有出现，或读数旁带有 ≈ | [任务栏与刷新](build.md#任务栏与刷新) · [读数标记](../README.md#怎么看读数) |
| 想了解本机存储、联网和授权范围 | [隐私与安全](../SECURITY.md) |
| 准备在另一台电脑测试或发布 | [测试须知](testing.md) · [发布检查](release.md) · [许可与来源](licensing.md) |

## 源码分区

从[构建说明](build.md#从源码构建)开始。下面的入口按功能归类，右侧列出改动后可以运行的检查。

| 功能 | 主要文件 | 对应测试 |
| --- | --- | --- |
| 任务栏、托盘和开机自启 | [宿主](../src/Host.cs) · [右键菜单](../src/TrayMenu.cs) · [快捷方式](../src/ShellLinks.cs) | [任务栏探针](../tests/StripProbe.cs) · [启动偏好](../tests/Probe.cs) |
| 额度弹窗和底栏 | [页面](../src/ui/entry.jsx) · [窗口高度](../src/ui/panel-height.js) · [样式](../src/ui/live.css) · [多语言](../src/ui/strings.js) | [Edge 交互](../tests/panel.cjs) · [原生窗口](../tests/GlassProbe.cs) |
| 客户端识别和额度查询 | [检测](../src/Detection.cs) · [查询与解析](../src/Providers.cs) · [进程隔离](../src/QuotaProcess.cs) | [解析与进程样例](../tests/Probe.cs) |
| 独立登录和 API 授权 | [账号](../src/SignIn.cs) · [套餐与余额](../src/Plans.cs) · [授权窗口](../src/PlanDialog.cs) · [本机存储](../src/LocalData.cs) | [登录隔离](../tests/SignInTests.cs) · [隐私与地区](../tests/Privacy.cs) |
| 安装、会员和更新 | [安装器](../src/Setup.cs) · [本机授权](../src/Membership.cs) · [更新校验](../src/Updates.cs) · [更新面板](../src/UpdatePanel.cs) | [会员](../tests/Membership.cs) · [更新](../tests/Updates.cs) · [打包路径](../tests/package-paths.ps1) |

## 目录与产物

| 目录 | 用途 |
| --- | --- |
| [src/](../src/) | Windows 应用与安装器源码。[ui/](../src/ui/) 包含内嵌页面，[assets/](../src/assets/) 存放应用图标和平台标志。 |
| [design/](../design/README.md) | 独立交互原型和应用共用的基础样式。修改 [detail.css](../design/detail.css) 也会影响程序。 |
| [docs/](./) | 使用说明、开发文档和 [README 演示图](media/)。 |
| [tests/](../tests/) | 解析样例、Edge 交互测试和 Windows 原生探针。 |
| [tools/](../tools/) | [构建](../tools/build.ps1) · [离线测试](../tools/test.ps1) · [核对安装包](../tools/verify-payload.ps1) · [发布扫描](../tools/check-release.ps1) |
| [website/](../website/README.md) | 官网源码与演示页面。发布时由 [Windows package checks](../.github/workflows/windows.yml) 核对下载文件。 |

`build/` 是本地构建和验证目录，`dist/` 存放[分发产物](build.md#安装版和便携版)。原型输出到 `preview/`。分享时只取需要的包，真实账号截图、原始响应、日志和本机备份应留在本地。

## 验证窗口动效

在 Windows 11 完成[常规构建](build.md)后，确认 Edge 已安装，Node.js 能加载 `playwright`，再从仓库根目录运行。

```powershell
node tests/panel.cjs
./tools/build.ps1 -GlassProbe -SkipUi
./build/checks/glass/GlassProbe.exe --motion
```

- **Edge 面板**　使用合成数据。等玻璃画布实际绘制后，连续测量「我的 AI」列表和按钮的宽度，检查悬停、点击和显示开关。
- **原生窗口**　检查主视图与底栏的对齐。快速切换不同高度的详情页，再反向切回，观察标题、选中图标和底栏有无跳动。浅色与深色各测一遍。

修改前端后，先运行一次不带 `-SkipUi` 的构建，确保测试使用新的内嵌页面。

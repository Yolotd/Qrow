# Qrow 项目导航

[项目首页](../README.md) · [官网](https://yolotd.github.io/Qrow/) · [贡献指南](../CONTRIBUTING.md)

## 使用与排查

| 需要做什么 | 从这里开始 |
| --- | --- |
| 生成安装包、运行便携版 | [构建与安装](build.md) |
| 检查平台是否能读取账号、套餐或余额 | [覆盖范围](coverage.md) · [读取方式](providers.md) |
| 添加、固定或断开账号 | [账号管理](accounts.md) |
| 了解本机数据、外部请求和更新来源 | [隐私与安全](../SECURITY.md) |
| 交给其他电脑测试 | [测试须知](testing.md) · [发布检查](release.md) |
| 查看依赖和图标的使用条件 | [许可与来源](licensing.md) |

## 源码分区

| 目录 | 入口 |
| --- | --- |
| [src/](../src/) | [Windows 宿主](../src/Host.cs)、[客户端读取](../src/Providers.cs)、[套餐与余额](../src/Plans.cs)、[账号存储](../src/LocalData.cs)、[安装器](../src/Setup.cs) |
| [src/ui/](../src/ui/) | [额度弹窗和底栏](../src/ui/entry.jsx)、[窗口高度](../src/ui/panel-height.js)、[原生样式](../src/ui/live.css)、[界面文案](../src/ui/strings.js) |
| [tests/](../tests/) | [面板交互](../tests/panel.cjs)、[原生窗口](../tests/GlassProbe.cs)、[解析样例](../tests/Probe.cs)、[跨目录打包](../tests/package-paths.ps1) |
| [tools/](../tools/) | [构建](../tools/build.ps1)、[离线验证](../tools/test.ps1)、[载荷比对](../tools/verify-payload.ps1)、[发布扫描](../tools/check-release.ps1) |
| [design/](../design/) | 交互原型和应用共用的基础样式 |
| [website/](../website/) | 产品网站及离线演示，使用示例数据 |

构建产生的临时文件在 `build/`，本机分发包在 `dist/`。请只分享对应的分发包。真实账号测试产生的截图、日志、备份和审查记录应留在本机。

## 验证窗口动效

在 Windows 11 完成[常规构建](build.md)后，从仓库根目录运行以下命令。第一项使用 Edge 检查窄屏菜单、账号状态和滚动位置。后两项打开独立的原生测试窗口，用合成读数检查快速切换时的标题、底栏和选中状态。

```powershell
node tests/panel.cjs
./tools/build.ps1 -GlassProbe -SkipUi
./build/checks/glass/GlassProbe.exe --motion
```

弹窗内容与底栏分别使用同一个 WebView2 环境中的两个视图。底栏只接收显示所需的标签、进度和状态，操作回传到主视图。原生测试检查窗口坐标和按钮状态，检查视觉残影仍需观察浅色、深色和快速反向切换时的连续画面。

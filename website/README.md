# Qrow 中文官网

[打开官网](https://yolotd.github.io/Qrow/)。主分支推送后，Windows 工作流先构建应用、校验分发包并运行面板和网站测试。通过后仅将 `website/public/` 部署到 GitHub Pages。拉取请求只运行测试。

正式部署使用 `./website/build.ps1 -Published` 下载并校验 GitHub 最新稳定版，1.0 校验固定摘要，后续版本验证独立的发布签名。普通本地构建和拉取请求仅测试源码构建产物。下载区的大小与 SHA-256 由对应安装器生成。下载后可在 PowerShell 运行 `Get-FileHash .\Qrow-Setup.exe -Algorithm SHA256` 核对。安装包未签名。

在仓库中直接打开 `website/index.html` 可预览。示例账号、额度、余额、天气和时间均为演示数据。页面不读取账号，不加载外部资源，不含统计脚本。右上角的 [GitHub](https://github.com/Yolotd/Qrow) 链接只在点击后打开仓库。下载按钮使用本地构建的安装器。

## 本地构建

在项目根目录先按[构建说明](../docs/build.md)构建 Windows 软件，再运行以下命令。

~~~powershell
pwsh -NoProfile -File website/build.ps1
~~~

每次重建安装器后都需重新执行。脚本将网页、允许清单里的图标及许可、当前 `dist/Qrow-Setup.exe` 复制到 `website/public/`，验证安装包 SHA-256 一致。网站不需要 Node.js 运行时。交付前检查 public 目录中没有额外文件。构建不发布、不上传任何内容。

已安装 Playwright 与 Microsoft Edge 的环境可运行 `node website/check.cjs` 检查构建后页面。验证宽度 320、390、768、1024、1366 和 1440 像素，覆盖任务栏、面板切换、明暗主题、9 个平台的接入说明、键盘收起、折叠问答、静态图标和下载目标。测试截图只写到 `website/screenshots/`。

## 设计参考

- [Raycast for Windows](https://www.raycast.com/windows) 将软件界面放在 Windows 桌面语境中。这里用独立绘制的蓝色波面和底部任务栏演示天气旁的位置，网页不会改变桌面。把原本可能分散在功能卡片里的介绍收拢成一块可实际点击的额度面板。
- [Files](https://files.community/) 以 Windows 用户的实际问题开篇，主操作清晰。这里将下载紧邻适用系统，平台说明按查询方式组织。
- [Flow Launcher](https://www.flowlauncher.com/) 首屏展示实际窗口并直接说明触发入口。Qrow 允许点任务栏和额度行切换详情，缩窄屏幕后仍保留原有操作。

- [Liquid Glass Card](https://liquidglass.onemorethink.dev/docs/card) 的磨砂与边缘高光用分层半透明背景、模糊和内阴影实现。面板的局部高光随鼠标移动，文字固定，深色模式压低反光。
- [Liquid Glass Tabs](https://liquidglass.onemorethink.dev/docs/tabs) 的滑动选中态用于「剩余／已用」。切换时保留原图标和进度轨道，只更新数字和长度。
- [Liquid Glass Popover](https://liquidglass.onemorethink.dev/docs/popover) 和 [Fluent 2 Popover](https://fluent2.microsoft.design/components/web/react/core/popover/usage) 用于平台接入说明。弹窗从对应按钮上方或下方展开，随可用空间翻转，点击外部、关闭按钮或按 Esc 收起。
- [Magic UI Shine Border](https://magicui.design/docs/components/shine-border) 的边光分离到面板外沿，单程 11 秒。额度条独立流光，周期 8.5 秒。两种动效均尊重系统减少动态效果设置。

以上参考用于信息组织、外观和交互。官网用本地 HTML、CSS、JavaScript 和原创 SVG 实现，没有复制参考站点代码、图片、文案或字体。使用项目自有 Qrow 图标与本地 LobeHub 平台图标，保留 [MIT 许可](../src/assets/LICENSE-Lobe.txt)。品牌标识用于说明兼容性。

## 视觉与交互

宽屏左侧给出下载和交互演示入口，右侧用接近实际弹窗宽度的预览。天气旁的平台和面板行双向高亮。「试试任务栏」展开 Antigravity 详情，再点可切换到 Codex。手机纵向排列，极窄屏优先保留可点击的平台。演示数据不作平台实测承诺。

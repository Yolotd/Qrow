# Qrow 中文官网

[打开官网](https://yolotd.github.io/Qrow/)。主分支推送后，Windows 工作流先构建应用、校验分发包并运行面板和网站测试。通过后仅将 `website/public/` 部署到 GitHub Pages。拉取请求只运行测试。

正式部署使用 `./website/build.ps1 -Published` 下载并校验 GitHub 最新稳定版，1.0 校验固定摘要，后续版本验证独立的发布签名。普通本地构建和拉取请求仅测试源码构建产物。下载区的大小与 SHA-256 由对应安装器生成。下载后可在 PowerShell 运行 `Get-FileHash .\Qrow-Setup.exe -Algorithm SHA256` 核对。安装包未签名。

在仓库中直接打开 `website/index.html` 可预览。示例账号、额度、余额、天气和时间均为演示数据。页面不读取账号，不加载第三方资源，不含统计脚本。源码预览的下载按钮指向本地 `dist/`。正式官网只提供已发布的版本。

## 本地构建

在项目根目录先按[构建说明](../docs/build.md)构建 Windows 软件，再运行以下命令。

~~~powershell
pwsh -NoProfile -File website/build.ps1
~~~

每次重建安装器后都需重新执行。脚本将网页、`media/` 中的背景、封面与短片、允许清单里的图标及许可、当前 `dist/Qrow-Setup.exe` 复制到 `website/public/`，验证安装包 SHA-256 一致。网站不需要 Node.js 运行时。交付前检查 public 目录中没有额外文件。构建不发布、不上传任何内容。

已安装 Playwright 与 Microsoft Edge 的环境可运行 `node website/check.cjs` 检查构建后页面。验证宽度 320、390、768、820、1024、1366 和 1440 像素，覆盖任务栏、面板切换、明暗主题、9 个平台的接入说明、键盘收起、折叠问答、静态图标和下载目标。短片测试包括首次加载、播放、手机横竖屏、关闭和焦点恢复。测试截图只写到 `website/screenshots/`。

## 交互与媒体

点击「交互演示」或天气旁的平台图标可查看详情。选择「剩余」或「已用」会同步更新面板和任务栏，DeepSeek 始终保留原币余额。演示支持切换明暗主题、暂停动效和系统减少动态效果设置。

- `media/dawn.webp` 是首屏和下载区共用的雪山背景。[README 封面生成工具](../tools/readme.cjs)会从本页离线生成明暗两张图。
- `media/qrow.mp4` 是 24 秒的产品演示，包含配乐，没有旁白。点击「观看短片」才会加载，关闭时暂停。重新打开会继续播放，播完后从头播放。
- `media/poster.webp` 是分享预览图。更新短片时同步检查封面、时长和分辨率，并运行 `node website/check.cjs`。

## 设计与来源

[Raycast](https://www.raycast.com/windows)、[Files](https://files.community/) 和 [Flow Launcher](https://www.flowlauncher.com/) 用于参考桌面工具的展示方式。[Liquid Glass](https://liquidglass.onemorethink.dev/docs/card)、[Fluent 2](https://fluent2.microsoft.design/components/web/react/core/popover/usage) 和 [Magic UI](https://magicui.design/docs/components/shine-border) 用于参考透明材质、浮层和边缘高光。

页面使用本地 HTML、CSS 和 JavaScript。背景和配乐为本项目生成，短片使用合成读数。平台标识用于说明兼容性，LobeHub 图标保留 [MIT 许可](../src/assets/LICENSE-Lobe.txt)。

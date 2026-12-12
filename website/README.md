# Qrow 中文官网

在仓库中直接打开 `website/index.html` 可预览。示例账号、额度、余额、天气和时间均为演示数据。页面不读取账号，不加载外部资源，不含统计脚本。右上角的 [GitHub](https://github.com/Yolotd/Qrow) 链接只在点击后打开仓库。下载按钮使用本地构建的安装器。

## 本地构建

在项目根目录先按主 README 构建 Windows 软件，再运行以下命令。

~~~powershell
pwsh -NoProfile -File website/build.ps1
~~~

每次重建安装器后都需重新执行。脚本将网页、允许清单里的图标及许可、当前 `dist/Qrow-Setup.exe` 复制到 `website/public/`，验证安装包 SHA-256 一致。网站不需要 Node.js 运行时。交付前检查 public 目录中没有额外文件。构建不发布、不上传任何内容。

已安装 Playwright 与 Microsoft Edge 的环境可运行 `node website/check.cjs` 检查构建后页面。验证宽度 320、390、768、1024、1366 和 1440 像素，覆盖任务栏、面板切换、明暗主题、折叠问答、静态图标和下载目标。测试截图只写到 `website/screenshots/`。

## 设计参考

- [Raycast for Windows](https://www.raycast.com/windows) 将软件界面放在 Windows 桌面语境中。这里用独立绘制的蓝色波面和底部任务栏演示天气旁的位置，网页不会改变桌面。把原本可能分散在功能卡片里的介绍收拢成一块可实际点击的额度面板。
- [Files](https://files.community/) 以 Windows 用户的实际问题开篇，主操作清晰。这里将下载紧邻适用系统和测试状态，平台说明按查询方式组织。
- [Flow Launcher](https://www.flowlauncher.com/) 首屏展示实际窗口并直接说明触发入口。Qrow 允许点任务栏和额度行切换详情，缩窄屏幕后仍保留原有操作。

仅参考上述站点的信息组织和演示思路。页面没有复制其代码、图片、文案或字体。使用项目自有 Qrow 图标与本地 LobeHub 平台图标，保留 [MIT 许可](../src/assets/LICENSE-Lobe.txt)。品牌标识用于说明兼容性。

## 视觉与交互

正文使用 Segoe UI Variable 和微软雅黑，标志与主标题使用深墨色 #0b1322，辅助说明 #405371，额度强调 #086ddf，浅底 #f5fbff，低额度 #b14b00。宽屏左侧给出下载入口，右侧使用接近实际弹窗宽度的预览，底栏贯穿整屏。手机纵向排列。演示数据不作平台实测承诺。用户开启减少动态效果时不播放流光。

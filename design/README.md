# 额度面板交互原型

在项目根目录安装 README 中的前端依赖，执行 `node tools/build-preview.cjs`。在浏览器里打开 `preview/AI额度-自适应详情.html` 对照总览和详情，或打开 `preview/AI额度-单窗模板.html` 体验模拟任务栏。

支持自动布局、410 / 336 / 260 像素三档宽度、剩余和已用切换、自动优先五小时和周额度、原版 / 磨砂 / 轻透切换、管理平台、模拟超时与重试。示例数值固定，重置时间不走时。关闭页面不会保留操作。页面中的任务栏和弹窗只在浏览器内生效。

安装可供 Node.js 加载的 Playwright 及 Microsoft Edge 后，运行 `node tests/detail.cjs` 检查布局、联动和外部请求。输出位于本地 `preview/`，不进入应用安装包。

<h1 align="center">Qrow</h1>
<p align="center"><strong>Windows 11 任务栏上的 AI 额度与余额</strong></p>
<p align="center">
  <a href="https://yolotd.github.io/Qrow/"><strong>官网</strong></a>　 ·　 <a href="docs/build.md">构建与安装</a>　 ·　 <a href="docs/coverage.md">支持范围</a>　 ·　 <a href="docs/README.md">项目导航</a>　 ·　 <a href="SECURITY.md">隐私与安全</a>
</p>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/media/qrow-dark.png">
  <img width="100%" src="./docs/media/qrow-light.png" alt="Qrow 在 Windows 11 天气旁显示 AI 额度。演示数据中，Codex 的 5 小时额度剩余 76%，每周剩余 38%。">
</picture>

<p align="center"><sub>Windows 11 x64　 ·　 简体中文 / 繁體中文 / English / 日本語 / 한국어　 ·　 <a href="LICENSE">MIT</a></sub></p>

天气旁边，每个平台只占一格。点图标或数字查看各个周期的额度和重置时间，点 **+N** 打开总览，点窗外收起。

图中的数字是演示数据。Codex 还有 **76%** 的 5 小时额度和 **38%** 的周额度。任务栏优先显示 5 小时，缺少该窗口时依次显示每周或其他可用周期。DeepSeek 直接显示余额。

## 第一次用

1. 从[官网下载](https://yolotd.github.io/Qrow/#download)获取安装包，或按[构建与安装](docs/build.md)自行构建。
2. 启动 Qrow，点击右下角托盘图标，进入 **我的 AI**。已登录的客户端会在本机重新检测。
3. 在列表中查看连接状态，按需要登录或授权。打开平台开关即可在首页和任务栏显示。

## 支持的平台

| 平台 | 可以看到什么 |
| --- | --- |
| Codex | 当前账号的额度、套餐和脱敏邮箱。客户端支持时也能列出其他会话，Qrow 不会替你切换账号。 |
| Antigravity | 登录官方 `agy` 后，查看脱敏账号、套餐和各模型组的额度及重置时间。 |
| Claude Code | 仅当官方客户端返回有效额度窗口时显示。 |
| GitHub Copilot、Grok | 通过各自的命令行工具查询，取决于客户端版本和账号权限。 |
| Kimi Code、智谱 BigModel / Z.ai、MiniMax | 国内和海外套餐分别授权。额度解析已用样例验证，付费订阅待实测。 |
| DeepSeek | 授权后按币种显示余额。 |

Grok Build（原 Cursor）、Grok Bot 和 Grok CLI 统一显示为 Grok。Qrow 只查询当前 Grok CLI 账号，不相加不同产品、账号或旧套餐的额度。

## 多账号

进入「我的 AI → 添加账号」。Codex 和 Claude 各支持最多 4 个额外账号，通过官方客户端登录。DeepSeek、Kimi Code、智谱和 MiniMax 可分别保存多份本机授权。多个账号都有读数时，在详情页点人形图标，选择「固定展示」。首页和任务栏随之切换，官方客户端保持原登录。见[账号说明](docs/accounts.md)和[各平台读取条件与备用入口](docs/coverage.md)。

## 刷新与读数

默认每 **5 分钟** 查询一次，切换详情不会重复请求。各平台分别更新，查询期间保留上次的数值。遇到限流时暂停查询对应平台。

| 标记 | 含义 |
| --- | --- |
| **≈** 或 **上次** | 最近一次成功读数。详情中每个账号单独标记时间。 |
| **—** | 读数已过期或固定账号暂时不可用。 |
| **&lt;1%** 或 **&gt;99%** | 接近耗尽或满额。确切的零值与满额才显示 0% 和 100%。 |

## 调整弹窗与检查更新

打开「设置 → 语言」，可以随时切换简体中文、繁體中文、English、日本語和 한국어。默认跟随 Windows 显示语言。安装器和系统确认按钮使用 Windows 的语言，应用内选择保存在本机。

在设置里拖动「透明度」，直接预览当前弹窗。松手后保存到本机。磨砂效果需要开启 Windows 的透明效果。

1.0 保留原来的更新流程。1.1 官方版启动后和每小时检查稳定版，发现已签名的新版时需要更新才能继续使用。自行编译的版本不接入官方更新。

## 会员与激活（1.1 本地预览）

设置首行显示激活状态。免费版可在「我的 AI」切换当前展示的平台，同时显示一个 AI。永久会员解锁添加账号和多平台展示。1.0 安装用户首次使用官方安装包原地升级时自动核对安装记录，符合条件的本机永久免费。

一份授权绑定一台电脑。首次安装 48 小时内 ¥6，之后 ¥10。此版本尚未开放在线收款。价格适用于官方会员服务，源码继续按 MIT 许可提供。详见[本机数据和授权范围](SECURITY.md)。

## 数据留在哪里？

设置和可选授权在当前 Windows 用户的电脑上加密保存。退出后，Qrow 不保留额度历史。查询会通过官方客户端或直接连接相应服务商，数据不经过 Qrow 服务器。详见[隐私与安全](SECURITY.md)。

## 参与开发

[项目目录](docs/README.md)　·　[平台读取方式](docs/providers.md)　·　[测试须知](docs/testing.md)　·　[发布检查](docs/release.md)　·　[贡献指南](CONTRIBUTING.md)

---

Qrow 自有代码采用 [MIT 许可](LICENSE)。[前端依赖](src/ui/THIRD-PARTY-NOTICES.txt)与 [Lobe Icons](src/assets/LICENSE-Lobe.txt) 遵循各自许可。平台名称和标志仅用于识别服务，详见[第三方许可与来源](docs/licensing.md)。

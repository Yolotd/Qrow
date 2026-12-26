<p align="center"><strong>Qrow 官网　<a href="https://yolotd.github.io/Qrow/">https://yolotd.github.io/Qrow/</a></strong></p>

<h1 align="center">Qrow</h1>
<p align="center">在 Windows 11 任务栏看 AI 额度、重置时间和 API 余额</p>

<p align="center">
  <a href="https://yolotd.github.io/Qrow/#download"><strong>下载安装版</strong></a>　·　
  <a href="https://yolotd.github.io/Qrow/media/qrow.mp4">观看 24 秒演示</a>　·　
  <a href="https://github.com/Yolotd/Qrow/releases/download/v1.0/Qrow-win-x64.zip">下载便携版</a>　·　
  <a href="docs/coverage.md">平台支持</a>　·　
  <a href="docs/README.md">项目导航</a>
</p>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/media/qrow-dark.png">
  <img width="100%" src="./docs/media/qrow-light.png" alt="Qrow 演示。天气右侧显示四个平台的图标和读数，弹窗分别列出 5 小时与每周额度、重置时间和 DeepSeek 余额。">
</picture>

<p align="center"><sub>演示数据　 ·　 Windows 11 x64　 ·　 简体中文 / 繁體中文 / English / 日本語 / 한국어</sub></p>

写代码时想知道额度还能用多久，看一眼天气旁的数字就够了。点开某个平台，可以看到**这个数字对应哪个周期、什么时候重置**。平台多了，点 **+N** 查看全部，点窗外收起。

Qrow 优先显示 **5 小时**额度，其次是**每周**，再显示服务商提供的其他周期。DeepSeek 直接显示原币余额。同一平台在任务栏只占一格，详情页分别显示各账号的读数。

## 下载与安装

日常使用推荐 [Qrow 1.0 正式版](https://github.com/Yolotd/Qrow/releases/tag/v1.0)。官网提供的安装包与 GitHub Release 一致。想核对文件，可下载同一版本的 [SHA256SUMS.txt](https://github.com/Yolotd/Qrow/releases/download/v1.0/SHA256SUMS.txt)。

| 获取方式 | 如何运行 | 账号与更新 |
| --- | --- | --- |
| [1.0 安装版](https://yolotd.github.io/Qrow/#download) | 运行 `Qrow-Setup.exe`，点「更改」选择目录，可创建桌面快捷方式 | 支持多平台和添加账号，可在设置里检查更新 |
| [1.0 便携版](https://github.com/Yolotd/Qrow/releases/download/v1.0/Qrow-win-x64.zip) | 完整解压，保留同目录下的 DLL，运行 `Qrow.exe` | 同样支持多平台和添加账号。更新时退出程序，再解压新版 |
| [从 main 构建](docs/build.md#从源码构建) | 当前为 1.1 开发源码，按构建说明生成安装包或便携包 | 默认构建一次展示一个平台，可切换。添加账号和多平台展示受限，更新需自行拉取并重新构建 |

运行需要 .NET Framework 4.8 和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。安装器只安装 Qrow。部分平台还需要各自的官方客户端。

## 第一次使用

1. **打开总览**　点击右下角托盘中的 Qrow 图标，进入「我的 AI」。
2. **连接平台**　查看本机识别结果。需要登录时按指引进入官方客户端，需要 API 授权时选择订阅所在地区。
3. **放到任务栏**　在 1.0 的平台列表里打开显示开关。若天气旁没有空位，可从托盘打开总览，检查「设置 → 任务栏显示」。

同一平台有多个账号时，在详情页点击人形图标，选择「固定展示」。想跟随客户端当前登录，点「跟随当前」。[查看添加与断开账号的步骤](docs/accounts.md)

## 哪些平台能读到什么

| 平台 | 读取条件与显示内容 |
| --- | --- |
| Codex | 从官方客户端读取账号、套餐和额度窗口。只显示实际返回的周期。 |
| Antigravity | 登录官方 `agy` 后，按模型组查看额度和重置时间。客户端提供套餐名时一并显示。 |
| Claude Code | 通过已登录的官方客户端查询。账号可以识别，服务端仍可能不提供用量窗口。 |
| GitHub Copilot | 使用 GitHub CLI 的登录状态查询套餐和各类用量上限。 |
| Grok | 以 Grok CLI 当前账号为准。Build、Bot 和 CLI 共用一个入口。 |
| DeepSeek | 在本机授权 API 后，按币种显示可用余额。 |
| Kimi Code、智谱 BigModel / Z.ai、MiniMax | 国内与海外分别授权。套餐、窗口和积分取决于接口返回，部分字段仅用离线样例验证。 |

**已经登录，仍然看不到额度？** 先在「我的 AI」点开平台，核对登录账号、地区和客户端组件，再点「重新检测」。[逐个平台排查](docs/coverage.md) · [查看读取方式和接口限制](docs/providers.md)

## 怎么看读数

默认每 **5 分钟**自动刷新。切换详情不会额外发起查询。刷新时保留上一笔读数，有新结果再替换。遇到限流，对应平台会暂停查询。

| 标记 | 含义 |
| --- | --- |
| **≈** 或 **上次** | 最近一次成功读数，可在详情里核对时间。 |
| **—** | 读数已过期，或固定账号暂时不可用。 |
| **&lt;1%** / **&gt;99%** | 接近耗尽或满额。只有确切的零值和满额才显示 0% 和 100%。 |

在设置里可切换语言、深浅色和弹窗宽度。拖动「透明度」可直接预览效果。磨砂效果需要开启 Windows 的透明效果。

## 本机数据与联网

偏好和可选的 API 授权加密保存在当前 Windows 用户目录。换电脑后需在新设备上登录或授权。退出 Qrow 后不保留额度历史。

查询通过官方客户端或相应服务商的接口完成，检查更新会访问 GitHub。账号和额度不经过 Qrow 的中转服务器。[隐私与安全](SECURITY.md)

<details>
<summary><strong>1.1 官方版计划与老用户升级</strong></summary>

当前公开下载仍是 1.0。1.1 的会员和签名更新机制已在源码中，尚未作为正式版发布。

计划中的官方版可免费切换单个平台。永久会员按电脑买断，解锁添加账号和同时展示多个平台。预览定价为首次安装 48 小时内 ¥6，之后 ¥10，尚未开放在线收款。

升级时，官方安装器会核对原 Windows 账户下的 1.0 安装记录与安装路径，符合条件的设备可永久免费使用。便携版没有安装记录。官方安装版检测到需要安装且签名有效的更新后，需更新才能继续使用。

</details>

## 参与开发

[项目导航](docs/README.md) · [构建与安装](docs/build.md) · [测试须知](docs/testing.md) · [贡献指南](CONTRIBUTING.md) · [发布检查](docs/release.md)

Qrow 自有代码采用 [MIT 许可](LICENSE)。[前端依赖](src/ui/THIRD-PARTY-NOTICES.txt)和 [Lobe Icons](src/assets/LICENSE-Lobe.txt) 遵循各自许可。平台标志用于识别服务，详见[第三方许可与来源](docs/licensing.md)。

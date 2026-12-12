<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/media/qrow-dark.png">
  <img width="100%" src="./docs/media/qrow-light.png" alt="Qrow 在 Windows 11 天气旁显示 AI 额度。演示数据中，Codex 的 5 小时额度剩余 76%，每周剩余 38%。">
</picture>

<p align="center">
  <a href="docs/build.md"><strong>构建与安装</strong></a>　 ·　 <a href="docs/providers.md">平台接入</a>　 ·　 <a href="SECURITY.md">隐私与安全</a>　 ·　 <a href="LICENSE">MIT</a>
</p>

**Qrow** 把各家 AI 的剩余额度排在 Windows 11 任务栏的天气旁。点任意一格看重置时间，点 **+N** 看全部，点弹窗外收起。

拿图里的 Codex 举例，任务栏上的 **76%** 是这 5 小时还剩的量，**38%** 是这周还剩的量。如果平台只返回周额度，任务栏就显示周额度。DeepSeek 直接显示 API 余额。

## 第一次用

在 Windows 11 x64 上[构建安装包或便携版](docs/build.md)。打开 Qrow 后，从右下角托盘进入「我的 AI」，查看这台电脑上识别到了哪些平台。缺少客户端或授权时，这里也能看到原因。

| 平台 | 可以看到什么 |
| --- | --- |
| Codex | 当前账号的额度、套餐和脱敏邮箱。客户端支持时也能列出其他会话，Qrow 不会替你切换账号。 |
| Antigravity | 登录官方 `agy` 后，查看脱敏账号、套餐和各模型组的额度及重置时间。 |
| Claude Code | 仅当官方客户端返回有效额度窗口时显示。 |
| GitHub Copilot、Grok | 通过各自的命令行工具查询，取决于客户端版本和账号权限。 |
| Kimi Code、智谱 BigModel / Z.ai、MiniMax | 国内和海外套餐分别授权。额度解析已用样例验证，付费订阅待实测。 |
| DeepSeek | 授权后按币种显示余额。 |

Grok Build（原 Cursor）、Grok Bot 和 Grok CLI 统一显示为 Grok。Qrow 只查询当前 Grok CLI 账号，不相加不同产品、账号或旧套餐的额度。

## 其他账号在哪看？

进入「我的 AI → 添加账号」。Codex 和 Claude 各支持最多 4 个额外账号，通过官方客户端登录。DeepSeek、Kimi Code、智谱和 MiniMax 可分别保存多份本机授权。多个账号都有读数时，在详情页点人形图标，选择「固定展示」。首页和任务栏随之切换，官方客户端保持原登录。见[账号说明](docs/accounts.md)和[各平台读取条件与备用入口](docs/coverage.md)。

## 数字多久更新一次？

默认每 **5 分钟** 查询一次。点开详情不会重复请求，想提前查询可以点刷新。等待期间保留上次的数值，各平台查到新结果后分别更新。

## 调整弹窗与检查更新

打开「设置 → 语言」，可以随时切换简体中文、繁體中文、English、日本語和 한국어。默认跟随 Windows 显示语言。安装器和系统确认按钮使用 Windows 的语言，应用内选择保存在本机。

在设置里拖动「透明度」，直接预览当前弹窗。松手后保存到本机。磨砂效果需要开启 Windows 的透明效果。

安装版默认每小时检查一次 GitHub 稳定版。点更新标记查看改动，确认后下载安装。也可以在设置里手动检查或关闭自动检查。

任务栏上的 **≈** 表示上次读数，**—** 表示额度已过期或固定账号暂时不可用。接近两端的数值显示为 **<1%** 或 **>99%**，只有确切的零和满额才显示 0% 和 100%。遇到限流，Qrow 会暂停查询对应平台。

## 数据留在哪里？

设置和可选授权在当前 Windows 用户的电脑上加密保存。退出后，Qrow 不保留额度历史。查询会通过官方客户端或直接连接相应服务商，数据不经过 Qrow 服务器。详见[隐私与安全](SECURITY.md)。

---

Qrow 自有代码采用 [MIT 许可](LICENSE)。[前端依赖](src/ui/THIRD-PARTY-NOTICES.txt)与 [Lobe Icons](src/assets/LICENSE-Lobe.txt) 遵循各自许可。平台名称和标志仅用于识别服务，详见[第三方许可与来源](docs/licensing.md)。

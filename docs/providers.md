# 额度来源和设计参考

## Windows 读取逻辑

- [Codex App Server](https://learn.chatgpt.com/docs/app-server) 使用标准输入输出初始化后只发 `account/rateLimits/read`。先查 Windows 商店包，另查卸载登记、用户目录、npm 常见安装路径和 PATH。保留原始周期，按已用百分比换算剩余。
- [Antigravity CLI](https://antigravity.google/docs/cli/commands/usage/) 通过 `agy usage --json` 获取模型组及窗口。仅处理成功、零轮次的 usage 数据。只采集比例与重置时间。个人用户使用 Google 账号登录，Gemini API Key 模式不可用。未找到客户端时展示安装指引。首次登录始终由用户在官方客户端完成。
- [GitHub CLI](https://cli.github.com/) 使用已登录的 github.com 账号查询 Copilot 的高级请求。企业权限、计费变更或额度上限缺失会使比例不可用。Microsoft Copilot 不等同 GitHub Copilot。
- [Claude Code](https://code.claude.com/docs/en/statusline) 有状态栏的 5 小时和 7 天字段，当前不替用户改写状态栏。商店版 Claude 只做安装检测。Cursor 需专门的订阅授权，当前不从编辑器提取会话。Grok 仅执行 `grok usage --json`，不进入 REPL。Gemini CLI 与 Antigravity 不合并。DeepSeek 的[余额接口](https://api-docs.deepseek.com/api/get-user-balance/)按币种计价，不作为时间窗口。
- 登录失效、接口不支持或超时会在「我的 AI」显示原因。界面采用手选优先、否则 5 小时优先的统一规则。有多个 5 小时窗口时优先 Gemini，否则按提供方顺序。多平台不会把不同来源的余额相加。

## 国产套餐

以下适配通过离线结构样例，未验证付费账号。授权只能来自用户明确配置给本应用的环境变量或官方命令行工具。页面和设置文件不接收密钥或额度。请勿把密钥放在截图、仓库、命令行历史或问题反馈中。

|平台|授权与读取方式|识别规则|
|---|---|---|
|[Kimi Code](https://www.kimi.com/resources/coding-plan)|为当前用户设置 `AIQUOTA_KIMI_KEY`，限定中国区 Kimi Code 密钥。只对 `https://api.kimi.com/coding/v1/usages` 发起 GET|识别新格式 5 小时、周、月总池的比例及旧格式计数。不将月池细分另加到总量|
|[智谱 GLM](https://docs.bigmodel.cn/cn/coding-plan/extension/coding-tool-helper)|为当前用户设置 `AIQUOTA_GLM_KEY`，限定国内个人套餐。只查询 `https://open.bigmodel.cn/api/monitor/usage/quota/limit`|按明确的周期字段识别五小时和周。MCP 另列。团队项目、海外 Z.ai 未适配|
|[MiniMax Token Plan](https://github.com/MiniMax-AI/cli)|安装并登录官方 mmx-cli。识别 mmx.exe 和常见 npm 目录，执行 `mmx quota show --output json`|读取明确的剩余比例，跳过不明确的计数、无限量与未知窗口。未提供可确定比例时显示原因|

Kimi 和 GLM 的请求拒绝跳转，密钥只发给上表各自固定的 HTTPS 域名。Windows 用户环境变量不是加密保险库。应用不访问其他工具的配置密钥。部分套餐查询属于服务端未承诺稳定的接口，接口变更应重新校验。阿里云百炼、火山方舟和百度千帆暂不列入已支持名单。

## 参考清单

以下项目用于原理对照，额度读取器以 C# 独立实现，未拷贝第三方的登录逻辑。

|参考|借鉴范围|
|---|---|
|[nanvon/cc-bar](https://github.com/nanvon/cc-bar)|任务栏并排展示图标和读数、弹窗查看详情的交互思路|
|[steipete/CodexBar](https://github.com/steipete/CodexBar/tree/aca412d5a04c2dc4e944d2ce779b6fa956dc8404/docs) 的 antigravity、kimi、zai、minimax 文档及 [KimiModels.swift](https://github.com/steipete/CodexBar/blob/aca412d5a04c2dc4e944d2ce779b6fa956dc8404/Sources/CodexBarCore/Providers/Kimi/KimiModels.swift)|比较本地与 CLI 路线，Kimi 新旧窗口、智谱字段及缺数据处理|
|[MeIotCOM/CodingPlanQuota](https://github.com/MeIotCOM/CodingPlanQuota/blob/b9fc1670d5e04c1e0935bbb068d8636dc3f98192/services/quota/zhipu.uts)|国内个人智谱套餐请求头与周期识别，避免按重置时间误排|
|[MiniMax-AI/cli](https://github.com/MiniMax-AI/cli/blob/95de8fee916b1f1ae1d96069b31b9d7be05ed391/src/commands/quota/show.ts) 和 [计数解释](https://github.com/MiniMax-AI/cli/blob/95de8fee916b1f1ae1d96069b31b9d7be05ed391/src/utils/quota.ts)|命令行输出、周与短周期，以及历史计数字段的歧义|
|[Lv2dev/agent-juice](https://github.com/Lv2dev/agent-juice)、[MDoots/AIQuotaBar](https://github.com/MDoots/AIQuotaBar)|核对 Windows 获取 Antigravity 额度的候选路径，选择官方命令行结构化输出|
|[AI Limits 0.7.1](https://github.com/napxlexn/ailimits) 的 providers 与 PROVIDERS.md|比较平台识别、Copilot 快照、Cursor 独立授权与未知额度的处理。没有复制其源文件或密钥|
|[Liquid Glass UI](https://github.com/bilalgursen/liquid-glass)、[Lobe Icons](https://github.com/lobehub/lobe-icons)|前者提供实际使用的玻璃组件，后者提供品牌图形，MIT 声明随附。边缘单次流光参考 [Shine Border](https://magicui.design/docs/components/shine-border)，弹层定位参考 [Fluent](https://fluent2.microsoft.design/components/web/react/core/popover/usage)|

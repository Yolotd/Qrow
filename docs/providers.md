# 额度来源和设计参考

## Windows 读取逻辑

- [Codex App Server](https://learn.chatgpt.com/docs/app-server) 使用标准输入输出初始化后只发 `account/rateLimits/read`。先查 Windows 商店包，另查卸载登记、用户目录、npm 常见安装路径和 PATH。保留原始周期，按已用百分比换算剩余。
- [Antigravity CLI](https://antigravity.google/docs/cli/commands/usage/) 通过 `agy usage --json` 获取模型组及窗口。仅处理成功、零轮次的 usage 数据。只采集比例与重置时间。个人用户使用 Google 账号登录，Gemini API Key 模式不可用。未找到客户端时展示安装指引。首次登录始终由用户在官方客户端完成。
- [GitHub CLI](https://cli.github.com/) 使用已登录的 github.com 账号查询 Copilot 的高级请求。企业权限、计费变更或额度上限缺失会使比例不可用。Microsoft Copilot 不等同 GitHub Copilot。
- [Claude Code](https://code.claude.com/docs/en/statusline) 尝试实验性的 `get_usage` 控制请求，识别 5 小时、每周和模型窗口。若返回 `rate_limits_available=false`，显示原因。保持原有状态栏配置。商店版 Claude 只做安装检测。Cursor 需专门的订阅授权，当前不从编辑器提取会话。[Grok Build](https://github.com/xai-org/grok-build/blob/2bdd1d6a6369de0e8c68132ea4539e9abd9e14a8/crates/codegen/xai-grok-shell/src/extensions/billing.rs) 在命令可用时执行 `grok usage --json`，兼容已知的新旧计费字段。仅返回交互查询提示时不继续操作。Gemini CLI 与 Antigravity 不合并。DeepSeek 的[余额接口](https://api-docs.deepseek.com/api/get-user-balance/)按币种计价，不作为时间窗口。
- 登录失效、接口不支持或超时会在「我的 AI」显示原因。界面采用手选优先、否则 5 小时优先的统一规则。有多个 5 小时窗口时优先 Gemini，否则按提供方顺序。多平台不会把不同来源的余额相加。

## 国内与海外套餐

在「我的 AI」中点选服务，可分别打开两地的官方控制台。安装软件、登录桌面客户端、获得套餐查询权限是三个独立步骤。六条接口均已验证未授权响应，并用离线样例检查读数。真实付费订阅仍需验证。

如需直接连接，请在 Windows 搜索「编辑账户的环境变量」，在用户变量中只为已订阅的地区配置下表对应的变量。值为该服务签发且具有套餐查询权限的密钥。重启本程序并刷新。无需输入额度。取消连接时删除对应变量并重启程序。环境变量可被同一用户的其他进程读取，请勿将密钥放进截图、命令行历史、仓库或问题反馈。

|服务|用户变量|只读 GET 地址|
|---|---|---|
|[Kimi 国内](https://www.kimi.com/resources/coding-plan)|`AIQUOTA_KIMI_KEY`|https://api.kimi.com/coding/v1/usages|
|[Kimi 海外](https://www.kimi.ai/help/kimi-code/membership-guide)|`AIQUOTA_KIMI_GLOBAL_KEY`|https://api.kimi.ai/coding/v1/usages|
|[智谱 BigModel](https://docs.bigmodel.cn/cn/coding-plan/extension/coding-tool-helper)|`AIQUOTA_GLM_KEY`|https://open.bigmodel.cn/api/monitor/usage/quota/limit|
|[Z.ai 海外](https://z.ai/manage-apikey/subscription)|`AIQUOTA_ZAI_KEY`|https://api.z.ai/api/monitor/usage/quota/limit|
|[MiniMax 国内](https://platform.minimax.cn/console/usage)|`AIQUOTA_MINIMAX_CN_KEY`|https://api.minimax.cn/v1/token_plan/remains|
|[MiniMax 海外](https://platform.minimax.io/subscribe/token-plan)|`AIQUOTA_MINIMAX_GLOBAL_KEY`|https://api.minimax.io/v1/token_plan/remains|

- 两地可同时启用，首页每个平台仍显示一行。详情按地区分组。一个地区失败时，另一个仍可显示。查询拒绝重定向，失败后不会换区尝试。若同一平台两地密钥相同，暂停该平台查询。
- Kimi 解析新旧结构的小时、周及月总池。智谱与 Z.ai 使用周期字段，MCP 单列。团队套餐尚未验证。
- MiniMax 两地变量均未配置时尝试官方 `mmx quota show --output json`。仅读取明确的剩余比例，跳过含义不明的计数和无限量。地区地址参考 [MiniMax 官方 CLI](https://github.com/MiniMax-AI/cli/blob/95de8fee916b1f1ae1d96069b31b9d7be05ed391/src/client/endpoints.ts)。
- 检测依据是可用命令及实际响应字段。部分接口兼容性未经服务商承诺。阿里云百炼、火山方舟和百度千帆尚未接入。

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

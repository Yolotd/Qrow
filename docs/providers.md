# 额度来源和设计参考

## Windows 读取逻辑

套餐名取自服务商返回的明确字段。Copilot 优先识别免费 SKU `free_limited_copilot`，单独的 `individual` 不足以判定付费等级。智谱和 Z.ai 分别读取各地区的 `data.level`。字段核对参考了 [Copilot 用量示例](https://github.com/Noisemaker111/openusage-opencode/blob/main/docs/providers/copilot.md) 和 [BigModel 用量说明](https://github.com/cshdotcom/zcode-custom-api/blob/main/docs/bigmodel-coding-plan-usage-quota.md)。未提供套餐名时留空。DeepSeek 仅显示 API 余额。

调研过 [Magpie 的多账号设计](https://github.com/yetone/magpie/blob/main/internal/provider/logins.go) 和[命令行列表](https://github.com/yetone/magpie/blob/main/internal/cli/accounts_cli.go)。Magpie 能记录曾经登录的账号。Qrow 使用官方当前会话信息，不导入 Magpie 的登录记录，不依赖它的进程，也没有复制它的源代码。

- [Codex App Server](https://learn.chatgpt.com/docs/app-server) 通过 `account/read` 核对登录和套餐，`account/rateLimits/read` 查询额度，优先使用 `rateLimitsByLimitId.codex`。缺少用量字段、账号发生变化或套餐冲突时不显示未经核实的百分比。仅在识别到主额度时显示其余分组。额外尝试本机接口定义中的 `accountSession/list`，旧版不支持时仅显示当前账号。未激活会话没有独立额度查询参数，不代用户切换。使用自定义本机 `CODEX_HOME` 时优先查询该目录，默认目录独立展示，其他 Windows 用户的目录不参与扫描。
- [Antigravity CLI](https://antigravity.google/docs/cli/commands/usage/) 通过 `agy usage --json` 获取模型组及窗口。仅处理成功、零轮次的 usage 数据。通过 `agy login --status` 在查询前后核对账号。套餐名参考 [agy-cli 的 ACP 字段说明](https://github.com/magpie-community/plugins/blob/main/packages/agy-cli/usage.mjs#L450)，在支持 ACP 时初始化空会话，读取 `_meta.antigravity.tier`。不发送提示词。已核实的套餐名按账号缓存 6 小时。到期仍查不到时留空，至少 30 分钟后最多再试一次。官方客户端可能保留空会话记录。
- [GitHub CLI](https://cli.github.com/) 使用已登录的 github.com 账号分别查询 Copilot 的高级请求、对话与补全额度。没有明确周期时显示「当前周期」，不根据下次重置日期推算。企业权限、计费变更或额度上限缺失会使比例不可用。Microsoft Copilot 不等同 GitHub Copilot。
- [Claude Code](https://code.claude.com/docs/en/statusline) 尝试实验性的 `get_usage` 控制请求，识别 5 小时、每周和模型窗口。用量响应缺少套餐时，额外核对同一进程的初始化账号元数据。只有明确的免费或无订阅信号才标记「未订阅」。空套餐字段或 `rate_limits_available=false` 不能确定订阅状态。保持原有状态栏配置。商店版 Claude 只做安装检测。[Grok Build](https://github.com/xai-org/grok-build/blob/2bdd1d6a6369de0e8c68132ea4539e9abd9e14a8/crates/codegen/xai-grok-shell/src/extensions/billing.rs) 在已签名命令支持时通过本机标准输入输出查询 `_x.ai/billing`，兼容 `grok usage --json`。只读取账单，不启动聊天。Google 只查询 Antigravity。DeepSeek 的[余额接口](https://api-docs.deepseek.com/api/get-user-balance/)按币种计价，不作为时间窗口。
- 登录失效、接口不支持或超时会在「我的 AI」显示原因。界面自动显示 5 小时额度，其次每周，再回退到其他可用周期。有多个 5 小时窗口时优先 Gemini，否则按提供方顺序。多平台不会把不同来源的余额相加。

## Grok 的共享额度

[Cursor 已更名](https://forum.cursor.com/t/cursor-is-now-grok-build/179623)。Grok Build、Bot 和 CLI 在 Qrow 中只有一个入口，数据来自当前 Grok CLI 账号的单次账单响应。[新套餐](https://docs.grok.com/build/agents-window/help/models-and-usage/usage-limits)可共享第一方模型周额度，[旧套餐](https://docs.grok.com/build/agents-window/account/pricing/legacy-cursor-plans)可能保留月额度。未将网页、桌面和 CLI 的登录视为同一账号，也不合并独立消费。官方登录需要明确确认，可能替换 CLI 账号。查询协议随客户端版本变化。

## 套餐名和积分

Kimi 兼容明确的 Free 和 LEVEL_FREE 字段，参照[公开响应样例](https://github.com/steipete/CodexBar/pull/4700)。对不明确的等级不猜套餐。MiniMax 的[官方 SDK](https://github.com/MiniMax-AI/cli/blob/main/SDK.md#L184-L195)区分套餐用量和钱包。[第三方样例](https://github.com/JeffTsuiCUG/dsh-connect-minimaxcode/blob/main/README.en.md#L238-L266)另有会员积分总额。Qrow 仅在已授权的响应明确返回该总额时展示，当前只有样例验证。未接入第三方样例中的非公开查询，不使用客户端登录凭据。

## DeepSeek 余额

「我的 AI」中打开 DeepSeek，选择「本机授权」。程序仅向 `https://api.deepseek.com/user/balance` 发起 GET 请求，读取返回的 `balance_infos[].total_balance`。CNY 和 USD 分开显示，不换算汇率或百分比。缺少授权、查询失败或无法识别的币种不补零。请勿在聊天、问题报告或截图中提供 API 密钥。API 密钥可能具备其他付费调用权限，应用仅使用余额查询。该路径覆盖真实余额查询及合成数据测试。

更多响应格式参考 [Kimi 公开样例](https://github.com/MoonshotAI/kimi-code/issues/3908)、[智谱查询脚本](https://github.com/zai-org/zai-coding-plugins/blob/main/plugins/glm-plan-usage/skills/usage-query-skill/scripts/query-usage.mjs)、[MiniMax CLI 问题记录](https://github.com/MiniMax-AI/cli/issues/173)、[OpenClaw 的 MiniMax 字段讨论](https://github.com/openclaw/openclaw/issues/81156)、[UsageOwl](https://github.com/usageowl/usageowl/blob/main/docs/PROVIDERS.md)、[Pane](https://github.com/ItsJazii/pane/blob/main/docs/providers.md) 和 [OpenUsageCN](https://github.com/cogine-ai/OpenUsageCN/blob/main/docs/providers/zai.md)。这些资料用于核对字段和测试边界，未打包外部项目的代码或登录资料。

## 国内与海外套餐

在「我的 AI」中点选服务，可分别打开两地的官方控制台。安装软件、登录桌面客户端、获得套餐查询权限是三个独立步骤。六条接口均已验证未授权响应，并用离线样例检查读数。真实付费订阅仍需验证。

需要独立 API 授权时，打开「我的 AI」，选择服务并点「本机授权」。在 Windows 原生窗口中选订阅地区，核对目标域名后使用该服务签发的套餐查询密钥。请尽量使用最小权限。密钥只在本机加密保存，刷新时用于对应服务商的查询。在相同窗口可断开该地区授权。切换地区会清空尚未保存的输入，已保存的密钥不会回显。官方客户端自动查询无需此步骤。请勿向测试组织者或开发者提供任何密钥。

旧测试版的 AIQUOTA 密钥环境变量不再使用，也不会自动迁移或删除。请自行在 Windows 账户设置中移除旧变量。如有泄露风险，请在官方控制台撤销并换发。

|服务|地区|只读 GET 地址|
|---|---|---|
|[Kimi 国内](https://www.kimi.com/resources/coding-plan)|`国内`|https://api.kimi.com/coding/v1/usages|
|[Kimi 海外](https://www.kimi.ai/help/kimi-code/membership-guide)|`海外`|https://api.kimi.ai/coding/v1/usages|
|[智谱 BigModel](https://docs.bigmodel.cn/cn/coding-plan/extension/coding-tool-helper)|`国内`|https://open.bigmodel.cn/api/monitor/usage/quota/limit|
|[Z.ai 海外](https://z.ai/manage-apikey/subscription)|`海外`|https://api.z.ai/api/monitor/usage/quota/limit|
|[MiniMax 国内](https://platform.minimax.cn/console/usage)|`国内`|https://api.minimax.cn/v1/token_plan/remains|
|[MiniMax 海外](https://platform.minimax.io/subscribe/token-plan)|`海外`|https://api.minimax.io/v1/token_plan/remains|

- 两地可同时启用，首页每个平台仍显示一行。详情按地区分组。一个地区失败时，另一个仍可显示。查询拒绝重定向，失败后不会换区尝试。若同一平台两地密钥相同，暂停该平台查询。
- Kimi 按[官方会员权益](https://www.kimi.com/code/docs/kimi-code/membership.html)区分新旧套餐，解析实际返回的小时、周及月总池。仅有无周期的 usage 时显示当前周期，不推断为每周或 Free。智谱与 Z.ai 使用周期字段，MCP 单列。团队套餐尚未验证。
- MiniMax 优先使用分区授权。两地都没授权时，可选用本机官方 CLI。npm 脚本和独立 mmx 的来源无法仅靠签名确认，默认不执行。只有在确认安装来源和 PATH 均可信后，将当前用户变量 `AIQUOTA_TRUST_MMX_CLI` 设为 `1` 才会尝试 `mmx quota show --output json`。仅读取明确的剩余比例，跳过含义不明的计数和无限量。地区地址参考 [MiniMax 官方 CLI](https://github.com/MiniMax-AI/cli/blob/95de8fee916b1f1ae1d96069b31b9d7be05ed391/src/client/endpoints.ts)。
- 检测依据是可用命令及实际响应字段。部分接口兼容性未经服务商承诺。阿里云百炼、火山方舟和百度千帆尚未接入。

## 参考清单

额度读取器以 C# 独立实现。实际使用的代码、品牌图形、参考资料与授权边界见仓库 docs/licensing.md。

|参考|借鉴范围|
|---|---|
|[nanvon/cc-bar](https://github.com/nanvon/cc-bar)|任务栏并排展示图标和读数、弹窗查看详情的交互思路|
|[steipete/CodexBar](https://github.com/steipete/CodexBar/tree/aca412d5a04c2dc4e944d2ce779b6fa956dc8404/docs) 的 antigravity、kimi、zai、minimax 文档及 [KimiModels.swift](https://github.com/steipete/CodexBar/blob/aca412d5a04c2dc4e944d2ce779b6fa956dc8404/Sources/CodexBarCore/Providers/Kimi/KimiModels.swift)|比较本地与 CLI 路线，Kimi 新旧窗口、智谱字段及缺数据处理|
|[MeIotCOM/CodingPlanQuota](https://github.com/MeIotCOM/CodingPlanQuota/blob/b9fc1670d5e04c1e0935bbb068d8636dc3f98192/services/quota/zhipu.uts)|国内个人智谱套餐请求头与周期识别，避免按重置时间误排|
|[MiniMax-AI/cli](https://github.com/MiniMax-AI/cli/blob/95de8fee916b1f1ae1d96069b31b9d7be05ed391/src/commands/quota/show.ts) 和 [计数解释](https://github.com/MiniMax-AI/cli/blob/95de8fee916b1f1ae1d96069b31b9d7be05ed391/src/utils/quota.ts)|命令行输出、周与短周期，以及历史计数字段的歧义|
|[Lv2dev/agent-juice](https://github.com/Lv2dev/agent-juice)、[MDoots/AIQuotaBar](https://github.com/MDoots/AIQuotaBar)|核对 Windows 获取 Antigravity 额度的候选路径，选择官方命令行结构化输出|
|[AI Limits 0.7.1](https://github.com/napxlexn/ailimits) 的 providers 与 PROVIDERS.md|比较平台识别、Copilot 快照、Cursor 独立授权与未知额度的处理。没有复制其源文件或密钥|
|[Liquid Glass UI](https://github.com/bilalgursen/liquid-glass)、[Lobe Icons](https://github.com/lobehub/lobe-icons)|前者提供实际使用的玻璃组件，后者提供品牌图形，MIT 声明随附。边缘单次流光参考 [Shine Border](https://magicui.design/docs/components/shine-border)，弹层定位参考 [Fluent](https://fluent2.microsoft.design/components/web/react/core/popover/usage)|

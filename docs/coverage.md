# 读取条件与备用入口

Qrow 1.0 面向 Windows 11 x64。每台电脑使用当前 Windows 用户的本机客户端和授权。安装包不包含提供方的登录信息、历史额度或查询密钥。只装桌面客户端的电脑，可能还需要官方命令行组件。下表说明代码能处理的字段，实际内容取决于服务返回。

|平台|账号与套餐|额度与重置|没有读数时|
|---|---|---|---|
|Codex|官方会话邮箱和 planType。未激活会话单列。|按服务端窗口时长和重置时间展示。|检查 [App Server](https://learn.chatgpt.com/docs/app-server) 是否支持账号和额度读取。仅有会话名时，可独立登录。|
|Antigravity|查询前后核对登录。优先采用用量响应的套餐，缺失时使用 ACP 的 tier。|[官方用量](https://antigravity.google/docs/cli/commands/usage/)按模型组返回 5 小时、每周和重置。|检查官方 agy 登录和 usage 支持。缺 tier 时可只显示额度。Gemini 仅作模型组。|
|Claude|官方登录状态。响应带邮箱或订阅字段时才显示。|仅解析实际返回的窗口和重置。|[官方用量](https://claude.ai/settings/usage)。[状态栏](https://code.claude.com/docs/en/statusline)在符合条件的会话收到首个响应后可能提供数据。Qrow 不改写状态栏，不发送模型请求。|
|GitHub Copilot|账号和明确的套餐字段，例如 Free SKU。|独立显示每类有上限的额度与重置。|检查 GitHub CLI 登录和权限。当前用量接口为客户端内部接口，可能变化。可查看[官方说明](https://docs.github.com/en/copilot/concepts/billing-and-usage/individuals/usage-limits)。|
|Cursor|检测安装。|尚未验证个人套餐的自动查询。|[账号面板](https://cursor.com/dashboard)。团队管理 API 要求单独权限。|
|Grok Build|命令返回身份或套餐字段时解析。|支持 JSON 中的计费周期、已用比例和结束时间。|部分客户端要求运行交互命令 /usage。也可打开[官方用量](https://grok.com/dashboard/usage)。|
|DeepSeek|按本机授权区分。|[余额接口](https://api-docs.deepseek.com/api/get-user-balance/)按币种显示，不推算周期。|检查对应 API 授权和[余额页](https://platform.deepseek.com/)。|
|Kimi Code|地区独立。识别明确的会员等级。|兼容计数与比例两种格式，支持 5 小时、每周、每月。|在本机授权对应订阅，或通过[官方 CLI](https://www.kimi.com/resources/coding-plan) 查看。|
|智谱 / Z.ai|国内和海外分别读取 level。|识别 token、积分和 MCP 窗口及重置。|在对应地区授权或打开[国内](https://bigmodel.cn/console/overview) / [海外](https://z.ai/manage-apikey/subscription)控制台。|
|MiniMax|国内和海外分别读取套餐字段。|识别模型、周期与周额度，未知方向的计数不换算。|在对应地区授权或查看[国内](https://platform.minimaxi.com/subscribe/token-plan) / [海外](https://platform.minimax.io/subscribe/token-plan)控制台。|

## 验证边界

离线测试使用合成响应，覆盖 5 类命令行查询、4 类授权查询、35 个授权位置、不同地区和重复授权、切号、空目录、授权替换、重置和错误状态。Cursor 仅验证入口。未得到同一账号的可靠读数时，不推断 Free、百分比或重置时间。官方页面由用户主动打开，Qrow 不读取浏览器会话。

[Magpie 插件列表](https://github.com/magpie-community/plugins)区分旧版 Antigravity 接入和 agy-cli，并对旧路径标明封号风险。Qrow 使用官方客户端，未接入旧路径。ACP 套餐字段和部分客户端接口可能变化，无法保证长期可用或账号零风险。更多接入条件见[数据来源](providers.md)。

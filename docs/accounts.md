# 账号管理

在「我的 AI」里选择平台查看登录状态。通过「添加账号」选择 Codex 或 Claude，在官方客户端完成独立登录。每个平台最多添加 4 个账号，登录前后核对隔离目录，保留原客户端当前会话。若安装的版本不支持隔离，Qrow 会停止添加。

DeepSeek、Kimi Code、智谱和 MiniMax 在「本机授权」里选择地区和账号，分别保存和断开。每个地区可使用主账号和 4 个额外授权。已有密钥不会自动转到其他地区。账号之间不相加。

Antigravity、Copilot、Gemini 和 Grok Build 目前提供官方登录指引。Qrow 不会切换官方客户端的活动账号。Cursor 只检测安装。

## 在哪里看账号

|平台|Qrow 能确认的信息|需要留意|
|---|---|---|
|Codex|当前账号、套餐和对应额度。支持会话列表时，另列未激活账号。|其他会话没有独立读数时留空。|
|Claude|官方客户端的登录状态和实际返回的额度窗口。|账号已登录仍可能缺少额度数据。没有窗口时不能据此判定未订阅。|
|Gemini|当前 Windows 用户的 Gemini 账号列表，邮箱脱敏。若与 Antigravity 的已核实账号完全匹配，还可显示该账号的 Google AI 会员名。|本机账号记录无法证明登录有效。会员名不表示 Gemini CLI 有独立额度，详见 [Google 说明](https://developers.google.com/gemini-code-assist/docs/deprecations/code-assist-individuals)。|
|Antigravity|官方命令分别报告账号和额度。|其中的 Gemini 属于模型组，不能套用独立 Gemini 的账号或剩余量。|
|Copilot、Grok Build|从对应客户端获取可识别的额度。|客户端未返回身份时，Qrow 不会给读数附上其他应用的账号。|
|Kimi Code、智谱、MiniMax、DeepSeek|通过本机授权查询对应服务。|地区分开查询。DeepSeek 显示余额，不推算百分比。|

# 第三方许可核查与分发边界

核查日期为 2026-12-12。范围包括本地源码、锁定的依赖、构建和安装脚本、程序内的图标以及项目记录的参考仓库。可省略自愿的感谢名单。分发源码、安装包或便携包时仍须按各组件许可保留要求的声明。本文记录工程核查结果，无法替代商标检索、服务条款审查或法律意见。

## 实际随软件分发

|材料|核实结果|源码及安装包保留项|
|---|---|---|
|[Liquid Glass UI](https://github.com/bilalgursen/liquid-glass/blob/main/LICENSE)|MIT，使用了组件与引擎源码|保留 [vendor/LICENSE](../src/ui/vendor/LICENSE) 与 [THIRD-PARTY-NOTICES.txt](../src/ui/THIRD-PARTY-NOTICES.txt) 中的版权及许可证全文|
|[Lobe Icons](https://github.com/lobehub/lobe-icons/blob/master/LICENSE)|MIT，平台识别图形|保留 [LICENSE-Lobe.txt](../src/assets/LICENSE-Lobe.txt)。商标与第三方图形成果需要独立核实|
|React 和 React DOM 19.3.1、scheduler 0.28.0、Tailwind CSS 4.3.5|各自的 npm 包提供 MIT 许可|使用锁文件固定版本，版权及许可全文已收入第三方声明|
|[@ui-sdk/core 与 @ui-sdk/react](https://github.com/vercel-labs/ui/blob/main/LICENSE) 0.1.0-beta.13|[Apache 2.0](https://www.apache.org/licenses/LICENSE-2.0) 第 4、6 条。两个已安装包未发现单独的 NOTICE|随附许可证全文，保留适用声明。原包以依赖形式使用，修改上游文件时要在文件中显著标记修改。如新版带 NOTICE，保留适用部分|
|[WebView2 SDK 1.0.4370.26](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4370.26)|本地核对 NuGet 包内 LICENSE.txt 为 BSD 三条款|随主程序 DLL 分发 WebView2-LICENSE.txt 和 WebView2-NOTICE.txt。Runtime 由系统或微软提供，不将 Runtime 打入本包|

玻璃引擎源码还注明了 [Glisse](https://github.com/0kzh/glisse/blob/main/LICENSE)、[Glass HQ](https://github.com/Glass-HQ/liquid-glass/blob/main/LICENSE)、[Liquid Glass Studio](https://github.com/iyinchao/liquid-glass-studio/blob/main/LICENSE) 的光学参数来源。这三项上游均为 MIT，额外保留其声明。没有将这三套应用或库单独装入客户端。

## 设计、命令与响应结构参考

依据 [providers.md](providers.md) 的来源记录和本次源码检查分类。下表列的是上游背景，不能据此推断当前程序包含对方源代码。若后续复制文件、素材、文档段落或实质性代码片段，应对照复制版本重新核查。

|来源|实际边界及直接复制的条件|
|---|---|
|[cc-bar](https://github.com/nanvon/cc-bar/blob/main/LICENSE)、[CodexBar](https://github.com/steipete/CodexBar/blob/aca412d5a04c2dc4e944d2ce779b6fa956dc8404/LICENSE)、[AIQuotaBar](https://github.com/MDoots/AIQuotaBar/blob/main/LICENSE)|MIT。对照并排显示、模型窗口和查询方案。若复制受许可覆盖的代码，带上对应版权和 MIT 全文|
|[CodingPlanQuota](https://github.com/MeIotCOM/CodingPlanQuota/blob/b9fc1670d5e04c1e0935bbb068d8636dc3f98192/LICENSE)|BSD 三条款。参考智谱字段。若分发代码，源码保留版权、条件、免责声明，二进制附带文件中同样保留，不能借原作者名义背书|
|[Grok Build](https://github.com/xai-org/grok-build/blob/2bdd1d6a6369de0e8c68132ea4539e9abd9e14a8/LICENSE)|Apache 2.0。核对计费字段，调用用户已安装的 CLI，不捆绑该可执行文件|
|[AI Limits v0.7.1](https://github.com/napxlexn/ailimits/blob/v0.7.1/LICENSE)|GPLv3。仅对照产品行为、文档和数据含义。不得把其代码当作宽松许可代码直接并入。本软件若构成受 GPL 约束的组合作品，分发应满足 GPL 第 4 至 6 条，包括相应源码及整体许可要求。只研究思路并独立实现，不会仅因阅读源码而自动适用 GPL|
|[agent-juice](https://github.com/Lv2dev/agent-juice)|本次未找到明确的仓库级代码许可证。只记录路线，不将公开可读当作复制或再分发授权|
|[MiniMax CLI](https://github.com/MiniMax-AI/cli/blob/95de8fee916b1f1ae1d96069b31b9d7be05ed391/README.md)|文档声明 MIT，但该提交根目录常见 LICENSE 路径未核到完整许可文本。仅对照输出并按用户设置调用本机工具，不复制其实现或分发 CLI|
|[Magic UI](https://github.com/magicuidesign/magicui/blob/main/LICENSE.md)、[Fluent UI](https://github.com/microsoft/fluentui/blob/master/LICENSE)|两个代码仓库均为 MIT，当前只参考交互动效与定位。设计网站截图、商标和单独发布的素材仍需单独判断|

## 正式发布前

1. 仓库维护人选择并加入自有代码的 LICENSE，明确排除第三方代码、品牌标志和另有许可的材料。仅将仓库设为公开不会自动授予开源使用权，见 [GitHub 许可说明](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/licensing-a-repository)。
2. 区分库代码许可、商标使用与服务条款。自有应用图标独立制作。平台名称和标志只用于识别服务，不宣称官方关系。公开宣传和公开包需逐项核对品牌规范，例如 [OpenAI](https://openai.com/brand/) 和 [GitHub](https://brand.github.com/foundations/logo)。未获覆盖的标志可换为中性文字标识。
3. 不随包再分发第三方 CLI、登录数据、授权、截图或未审查的文件。安装器仅安装 Qrow。使用 Google 官方 CLI 需遵守[服务条款](https://antigravity.google/terms/)。仅用户授权后查询官方服务。服务商的 API 条款、接口稳定性和账户资格独立于客户端开源许可。
4. 用 tools/test.ps1 和 tools/check-release.ps1 核验各发布件。源码和程序目录应当都能找到第三方声明。不要单独抽出 Qrow.exe、panel.html 或预览 HTML 作为分发包。安装包与测试 ZIP 内含完整应用及其声明。

# SpaceTranslate 空格翻译

<img src="source/src/Assets/logo.svg" alt="空格翻译 Logo" width="128" />

Windows 后台输入翻译工具。写完中文，快速按两次空格，通过本机 Ollama 翻译；也支持选区中英互译。适用于日常聊天、商务沟通，不自动发送消息。

当前版本 **1.1.4**，构建标识 `ST-20261220-V114-Daily`。作者为方赋海（Linthon）。

**[下载空格翻译 1.1.4 · Windows x64 ZIP](https://github.com/fangfuhai/empty-space-translation/raw/refs/heads/main/downloads/SpaceTranslate-1.1.4-win-x64.zip)** · [项目历程](#项目历程) · [更新说明](docs/RELEASE-1.1.4.md) · [历史下载与版本对比](docs/CHANGELOG.md#历史版本下载)

## 项目历程

做外贸时，我常常需要一边核对价格和交期，一边回复客户。每写完一句话就切到翻译窗口，再把译文粘回来，很容易打断思路。我想把这个过程缩短到两次空格，同时把最后的发送决定留给自己。

这是我的第一个开源项目。我负责从日常外贸沟通中整理需求、设计交互和试用验收，与 GPT 一起开发。一次试用中，我发现“还有货”被译成了问句。现在，回归测试会同时检查“还有货”和“还有货吗？”，还会检查带否定或附加条件的句子，防止短语词库改变长句的意思。

| 首次上传 | 版本 | 这一版解决的问题 | 原始提交 |
| --- | --- | --- | --- |
| 2026-10-02 | [1.0.15](docs/RELEASE-1.0.15.md) | 把翻译放回输入框。切窗或继续打字时，译文转交剪贴板，避免覆盖新内容。 | [`454d45d`](https://github.com/fangfuhai/empty-space-translation/commit/454d45df120cd50d2e2e2c25071aac28445581d5) |
| 2026-10-02 | [1.1.0 Preview](docs/RELEASE-1.1.0-preview.md) | 让使用者从 TXT 导入行业术语，试用七种新增目标语言，并导出诊断日志。 | [`454d45d`](https://github.com/fangfuhai/empty-space-translation/commit/454d45df120cd50d2e2e2c25071aac28445581d5) |
| 2026-10-13 | [1.1.1](docs/RELEASE-1.1.1.md) | 按外贸报价和包装要求修正金额、季度区间与多行排版，增加常用快速回复。 | [`c7ec0a7`](https://github.com/fangfuhai/empty-space-translation/commit/c7ec0a7e4ecbad6290dbc698ce7eaf0cabb362e9) |
| 2026-11-09 | [1.1.2](docs/RELEASE-1.1.2.md) | 区分“我会的”和“我会游泳”，并让开机启动的程序自动等待本地模型就绪。 | [`e1560bb`](https://github.com/fangfuhai/empty-space-translation/commit/e1560bbebe06ba33f798c05935ac00f901d1fcb0) |
| 2026-12-06 | [1.1.3](docs/RELEASE-1.1.3.md) | 只复用人工确认过的短句。双退格可以标记错译，避免重复使用。 | [`c0faf0d`](https://github.com/fangfuhai/empty-space-translation/commit/c0faf0db2bf1f0e18d1a944012bb3f6dabb55c56) |
| 2026-12-20 | [1.1.4](docs/RELEASE-1.1.4.md) | 改善 3D 打印长句和询价中的主客体判断。模型准备期间也能使用本地短句。 | [`67ce2e5`](https://github.com/fangfuhai/empty-space-translation/commit/67ce2e5e0fed7a416bdf3517af466dd858851e84) |

[下载六个历史版本并比较源码变化](docs/CHANGELOG.md#历史版本下载)

日期按北京时间列出 Windows 包首次进入仓库的时间。前两版的[开发记录](docs/CHANGELOG.md)为 10 月 1 日，10 月 2 日同批上传。1.0.15 保留了原版 Windows 包，该次提交的源码对应 1.1.0 Preview。

### 怎样验证改动

1.1.4 的 112 项自动化测试全部通过。在同一台电脑、同一个本地模型上，一条含 3D 打印的长句在 1.1.3 中约 6.1 秒后校验失败，在 1.1.4 中约 3.8 秒返回译文。这个对照只反映一条样例。22 条日常样例均返回译文，其中 10 条直接在本地匹配，语义仍需逐条核对。

[查看测试记录与限制](docs/RELEASE-1.1.4.md) · [查看硬件与模型选择](docs/ENVIRONMENT.md) · [查看历次代码变更](https://github.com/fangfuhai/empty-space-translation/commits/main/)

## 1.1.4 日常翻译与启动恢复

- **长句和日期**。改善含 3D 打印的长句翻译，保留推测语气。两位年份按原文保留，例如“27年一月”译为 `January ’27`。
- **日常回复**。区分“还有货”和“还有货吗？”，检查询价时谁在帮谁。部分库存、询价、产品信息和发货日期表达无需等待模型。
- **启动和纠错**。模型准备期间仍可使用已确认短句、内置短语和整词命中的自定义词库。管理窗口支持搜索和撤销标错。开机启动仍指向旧版时，可在主窗口更新路径。

自定义词库支持 TXT 导入。法、土、泰、日、俄、西、韩仍属试用方向，仅交付剪贴板。详见 [功能说明](docs/FEATURES-1.1.md) 和 [词库模板](docs/glossary-example.txt)。

## 下载

- [推荐下载 1.1.4 Windows x64 ZIP](https://github.com/fangfuhai/empty-space-translation/raw/refs/heads/main/downloads/SpaceTranslate-1.1.4-win-x64.zip)
- [上一版 1.1.3 Windows x64 ZIP](https://github.com/fangfuhai/empty-space-translation/raw/refs/heads/main/downloads/SpaceTranslate-1.1.3-win-x64.zip)
- [全部六版下载、校验值和代码对比](docs/CHANGELOG.md#历史版本下载)

完整解压后运行 `SpaceTranslate.exe`，保留全部配套文件。需要 .NET 8 Windows Desktop Runtime x64 和本地 Ollama 模型。

**升级时请从托盘退出旧版，再运行新版。** 如果开机启动仍指向其他版本，在 1.1.4 主窗口点击「改用当前版本」即可更新路径。

## 使用方式

| 操作 | 默认行为 |
| --- | --- |
| 快速双空格 | 读取当前输入框全文，译成所选目标语言（默认英文） |
| Ctrl+Alt+E | 将选中文字译成英文 |
| Ctrl+Alt+Z | 将选中文字译成简体中文 |
| Ctrl+Alt+P | 暂停 / 恢复翻译 |
| 留在原输入框且未编辑 | 完成后核对原文，再原位替换 |
| 捕获完成后切窗或继续输入 | 翻译继续，结果交付剪贴板，手动 Ctrl+V 粘贴 |

双空格默认间隔 450 ms；中文输入法选词结束后再触发。快捷键翻译需要先选中文字。程序不会代按发送键。

## 开始使用

1. 使用 Windows 10 / 11 x64，安装并启动 [Ollama](https://ollama.com/download/windows)。下载模型需要网络，已准备好的本地模型可用于离线翻译。
2. 当前用户验证配置为 `qwen2.5:7b`；全新配置的源码默认值仍为 `qwen3:4b`。程序按配置使用模型，已有用户保留原配置即可，不会自动换成更大的模型。
3. 下载上方 Windows x64 ZIP 并完整解压。安装 .NET 8 Windows Desktop Runtime x64，保留同目录中的 EXE、DLL、deps.json 和 runtimeconfig.json 四个文件。
4. 双击 SpaceTranslate.exe，程序自动连接/启动 Ollama 并预热已有模型，等待“准备好了”。首次缺少模型时才需要点击“准备模型”下载配置中指定的模型；日常启动无需重复点击。
5. 先用记事本测试双空格；英文译中文请选中文字后按 Ctrl+Alt+Z。升级时从托盘退出旧程序，再启动新版，避免同时运行多个版本。
6. 需要开机启动时，勾选主窗口底部「登录 Windows 后自动启动（后台运行）」。默认关闭。已有启动项指向其他位置时，点击「改用当前版本」。

## 配置与资源

配置位于 `%LOCALAPPDATA%\SpaceTranslate\settings.json`。通过主窗口“编辑配置”打开，保存后重启程序。可设置模型、快捷键、Prompt、超时、双空格间隔；不要上传完整个人配置。

当前验证使用 qwen2.5:7b，每个请求独立，不保留聊天上下文。生成参数：temperature 0.1、num_ctx 8192、num_predict 2048、repeat_penalty 1.05，keep_alive 为 15 分钟。校验失败最多修复重试一次，共享原任务超时。默认超时 30 秒、输入上限 4000 字符。

内置少量整句精确匹配，如“稍等”“没问题”“请等待一下”“你可以放心”“那我就拭目以待吧”，命中时无需模型请求。不会将短语替换进长句。速度取决于模型加载、文本长度、GPU/CPU 和内存；本轮未更换用户模型或增加内存参数。模型资源占用与客户端体积不同。作者当前环境是 i7-11700K、GTX 1660 6 GB、约 32 GB 内存；详细测量、模型选择理由和限制见 [环境与模型](docs/ENVIRONMENT.md)。

## 翻译原则与边界

- 保留情绪、拒绝强度、不确定性、疑问和承诺，不擅自添加保证、问候或销售话术。
- 金额和币种整体保护，不做汇率换算；保护数字、型号和日期，恢复后交付。
- 支持中文数字日期、省略“日”和 ISO 日期。例如“二〇二六年九月二十九日” → 2026-09-29，“十月二十七” → Oct 27；没有年份就不补年份。
- “好几千块钱”保留为 several thousand CNY，不能猜具体数；`20rmb` 和 `27Q4-28Q1` 整体保护，未指定币种的价格不添加币种。QTA 在作者业务中指加急样品，默认译为 expedited sample，自定义词库优先。
- 多行文档按非空行完整请求和校验，恢复空行；最多 80 个非空行。
- 空译文、缺失/重复/损坏的保护信息会被拒绝。英文中文残留会触发检查，中文专名可能因此需要人工处理。
- JSON 有效、长度正常和数字齐全都不能证明语义完整，重要内容请核对后发送。
- 复制粘贴受 Windows 焦点、输入活动和控件行为影响，不能保证所有应用完全一致。

## 隐私和排错

只接受本机 Ollama HTTP 地址。每次模型请求只包含本次待译内容和系统提示。开启短句记忆后，符合条件的候选、确认译文和主动标错的样本以明文保存在本机，可在管理窗口清空。个人配置、记忆、日志和模型不随源码发布。诊断日志记录任务阶段、数量和错误信息，分享前仍应检查并去除个人路径或意外敏感内容。

剪贴板不需要预先有文字。捕获失败时保留原文；剪贴板交付失败时保留当前结果，供托盘重试复制。复现问题时记录版本、快捷键、翻译方向、界面提示、是否切窗/继续输入和去隐私后的测试文字即可，勿公开私人聊天或完整配置。

## 开发和测试

C# / .NET 8 WinForms。需要 Windows 和 .NET 8 SDK。入口为 [App.cs](source/src/App.cs)，翻译核心为 [Core.cs](source/src/Core.cs)，Windows 接口为 [Native.cs](source/src/Native.cs)。

```powershell
# 仓库根目录；两组测试无需真实桌面或 Ollama
dotnet run --project source/tests/Tests.csproj
dotnet run --project source/regression/Regression.csproj

# 当前源码为 1.1.4
dotnet build source/src/SpaceTranslate.csproj -c Release -p:SelfContained=false -p:PublishSingleFile=false -o release-v1.1.4

# 可选自包含发布，体积更大
dotnet publish source/src/SpaceTranslate.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o release-self-contained

# 可选真实模型测试，读取个人配置并占用模型资源
dotnet run --project source/regression/Regression.csproj -- live-feedback
dotnet run --project source/regression/Regression.csproj -- live-october
dotnet run --project source/regression/Regression.csproj -- live-november
dotnet run --project source/regression/Regression.csproj -- live-daily
```

1.1.4 的基础测试 55 项和定向测试 57 项全部通过。初步试用确认长句能返回译文。不同输入框、登录启动和长时间运行仍需更多验证。见 [1.1.4 验证记录](docs/RELEASE-1.1.4.md) 和 [1.1.3 发布说明](docs/RELEASE-1.1.3.md)。

1.1.2 历史验证：基础测试 **52 PASS**、定向测试 **39 PASS**，均 **0 FAIL / 0 SKIP**；真实模型 7 条样本返回，并人工审阅意愿、能力、否定、条件和不确定性。构建 0 警告 / 0 错误。实际注销/登录后的完整自启动仍待用户验收；模拟服务测试和样本返回不能证明所有场景与语义均正确。见 [详细验证说明](docs/RELEASE-1.1.2.md)。

详细要求见 [需求与验收记录](docs/REQUIREMENTS.md)，更新见 [更新记录](docs/CHANGELOG.md)。源码采用 [MIT](LICENSE.txt)；外部模型和运行时遵循各自许可，见 [贡献与依赖](CREDITS.md)。

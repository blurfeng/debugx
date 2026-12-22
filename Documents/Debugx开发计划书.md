# Debugx 开发计划书

> 由 `CLAUDE.md` 的“仓库结构”指入，所有开发者共用。**开工先读“当前进度”**，再读要做的那一项的详情。

## 简介

- 需求单号：无
- 目标：已知的 bug 已在 P1 修完并随 3.0.0 发布；P2 在此基础上补功能。
- 范围：Debugx 插件（DLL 核心、Unity 运行时、编辑器工具、两个 Console）与它的测试、文档。2026-11-21 的全仓审查已随 2.5.0 发布，不在本计划里。
- 仓库 / 模块：本仓库 `blurfeng/debugx`；`Assets/Plugins/Debugx/`、`DebugxDll~/`、`Assets/Tests/`。
- 相关文档：[2026-12-12 审查报告](开发记录/Audit_2026-12-12.md)（问题与修法、新功能建议）、[手动验证清单](开发记录/手动验证清单.md)、[CHANGELOG](../Assets/Plugins/Debugx/CHANGELOG.md)（定下的行为）、三语 README（用法）。已完成的项各有一份归档，在 `开发记录/<编号>/Debugx-<编号>-归档.md`。

本计划特有的规则：

- **编号**：阶段用 P1、P2、P3…，不用字母；项写“阶段号-项号”（P2-5），前缀就是它所在的阶段，号码顺序就是开发先后。插在两项之间的加后缀（P2-3 之后插 P2-3a、P2-3b），收尾审查写 P2-R。**用过的编号不再用**，项做完、取消或挪走后也不让给别的项（2026-12-23 重排时破例一次，新旧对照见“决策记录”）。P2 加在末尾的新项从 P2-19 起（P2-8 ~ P2-18 是旧编号，其中 P2-14 已完成，P2-11、P2-15、P2-16 已取消），P3 的从 P3-10 起。
- **阶段**：切不切阶段由用户定。当前阶段写到可以开工的项与完成定义；后面的阶段只列目标与已知的项，进入时再细化。
- **发布**：破坏性变更集中在大版本发布；未发布的改动都记进 CHANGELOG 的 `## [Unreleased]`。
- **模型与思考深度**：总览里标的是建议，由用户开会话时选。每一项按“错了要返工多少”从可用的模型和深度里选，不限定用哪一个模型；现用 Opus 5.6、Sonnet 5.6、Haiku 5.5，换代时改这一处。拿不准就往高一档；做到一半发现比标的难，AI 停下说明，由用户决定换不换。
  - Opus · High 至 Max：错了会连带返工别处，或伤到用户的数据与设置 —— DLL 的公开 API、多线程、写日志文件、改用户的构建设置、反射 Unity 内部的代码。最高的 Max 只留给发布后收不回的公开接口。
  - Sonnet · Medium 至 High：错了只返工这一项 —— 编辑器工具、界面、脚本。逻辑复杂的用 Opus · High。
  - Sonnet · Low 或 Haiku：做法已经定死，几乎不会错 —— 机械替换、文案、文档整理。
- **分工**：一项一个会话，大的项可以分几个会话，或开几个子会话并行（按文件分工，两个会话不改同一个文件；`CHANGELOG.md` 与三语 README 这类公用文件放到最后改、改前重读）。负责人由用户定，写在总览“模型”列的后面（`模型 · 深度 · 名字`）；写着别人名字的项要动先问。
- **开工**：先读 `CLAUDE.md`、本文件的“当前进度”、这一项的详情，以及它点到的审查报告条目。改了 `DebugxDll~/` 的，照 `CLAUDE.md` 的 DLL 工作流重建并拷回，本机用 VS 18 的 MSBuild 加 `-t:Rebuild`（与仓库里的 DLL 逐字节一致，2022 与 2019 版不一致）；DLL 版本号一个未发布周期只升一次，之后的改动追加到该版本的更新日志。用户看得到的变化，在同一项里更新 CHANGELOG 与三语 README。
- **验证**：能自动测的补进 `Assets/Tests/`（EditMode ／ PlayMode）；编译与跑测用 `Tools~/compile-and-test.ps1`，它在仓库外的临时工程里跑（用法见脚本开头），用户的编辑器开着本工程时不对仓库跑 batchmode；用 UnityMCP 在用户的编辑器里跑过 PlayMode 测试后，查 `git status`，还原被改写的 `ProjectSettings/EditorSettings.asset`；只能手动确认的界面行为，写出操作步骤与预期结果交给用户。
- **git**：照 `CLAUDE.md`，AI 不主动提交、推送、切分支，都在 `dev` 上做；用户在会话里明确要求时才提交，只提交这一项的改动。

## 总览

估算是会话数，不含用户实测，开工前再细估。

### P1 审查修复与验证（已完成）

| 进度 | 开发项 | 内容 | 模型 | 估算 |
|---|---|---|---|---|
| ✅ | P1-1 ~ P1-10 | 已完成折叠（审查修复与验证）：P1-1 修审查第 1–4 条；P1-2 修第 5–10、12、13 条；P1-3 折叠按成员区分；P1-4 `showNetTag` 默认值；P1-5 修第 15–20 条；P1-6 修附录 A1–A13；P1-7 独立审查与测试；P1-8 修 P1-7 发现的问题；P1-9 手动验证；P1-9a 旧偏好迁移；P1-9b 发布前审查；P1-10 发布。已随 3.0.0 发布（2026-12-13）。归档：[P1-1](开发记录/P1-1/Debugx-P1-1-归档.md)、[P1-2](开发记录/P1-2/Debugx-P1-2-归档.md)、[P1-3](开发记录/P1-3/Debugx-P1-3-归档.md)、[P1-4](开发记录/P1-4/Debugx-P1-4-归档.md)、[P1-5](开发记录/P1-5/Debugx-P1-5-归档.md)、[P1-6](开发记录/P1-6/Debugx-P1-6-归档.md)、[P1-7](开发记录/P1-7/Debugx-P1-7-归档.md)、[P1-8](开发记录/P1-8/Debugx-P1-8-归档.md)、[P1-9](开发记录/P1-9/Debugx-P1-9-归档.md)、[P1-9a](开发记录/P1-9a/Debugx-P1-9a-归档.md)、[P1-9b](开发记录/P1-9b/Debugx-P1-9b-归档.md)、[P1-10](开发记录/P1-10/Debugx-P1-10-归档.md) | — | — |

### P2 功能优化（当前阶段）

**P2 的完成定义**：P2-1 ~ P2-7 都经用户验收，2022.3 与 Unity 6 编译零错误、测试全过，P2-R 通过并发布。

| 进度 | 开发项 | 内容 | 模型 | 估算 |
|---|---|---|---|---|
| ✅ | P2-14 | 代码生成器写只读文件时失败。归档：[P2-14](开发记录/P2-14/Debugx-P2-14-归档.md) | Opus · Medium | — |
| 🔍 | P2-1 | 本机一键编译与跑测脚本（2022.3 与 Unity 6）。归档：[P2-1](开发记录/P2-1/Debugx-P2-1-归档.md) | Sonnet · High | 1 |
| 🔍 | P2-2 | 写日志文件失败的报告进不了 Debugx Console。归档：[P2-2](开发记录/P2-2/Debugx-P2-2-归档.md) | Opus · High | 1 |
| 🔍 | P2-3 | 日志文件增强：文件头信息、大小上限、游戏内显示路径。归档：[P2-3](开发记录/P2-3/Debugx-P2-3-归档.md) | Opus · High | 1 |
| 🔍 | P2-4 | 日志支持 context，在 Editor Console 单击日志高亮对应物体。归档：[P2-4](开发记录/P2-4/Debugx-P2-4-归档.md) | Opus · Max | 2 |
| 🔍 | P2-5 | 生成成员 Key 常量。归档：[P2-5](开发记录/P2-5/Debugx-P2-5-归档.md) | Sonnet · Medium | 1 |
| 🔍 | P2-6 | 搜索选项：正则、区分大小写、搜索堆栈。归档：[P2-6](开发记录/P2-6/Debugx-P2-6-归档.md) | Opus · High | 1 |
| 🔍 | P2-7 | Editor Console 补齐小功能：日志文件入口、成员条数、网络标签过滤、丢弃数、分栏高度。归档：[P2-7](开发记录/P2-7/Debugx-P2-7-归档.md) | Sonnet · Medium | 1 |
| 🔍 | P2-R | P2 收尾审查与折叠。归档：[P2-R](开发记录/P2-R/Debugx-P2-R-归档.md) | Opus · High | 1 |

### P3 功能扩展

P2 发布后进入，届时再细化。2026-12-23 对照 P2 完成后的代码重新审查过，查明的约束写在各项详情里；做不做、先后怎么排的建议在“待确认”，等用户定。

| 进度 | 开发项 | 内容 | 模型 | 估算 |
|---|---|---|---|---|
| ⬜ | P3-1 | 游戏内 Console 的手机界面：最大化、安全区、错误数、新日志提示 | Sonnet · High | 2 |
| ⬜ | P3-2 | 游戏内 Console 支持运行中启用，提供 `IsVisible` 与可见性事件 | Opus · High | 1 |
| ⬜ | P3-3 | 非 Debugx 日志按规则归入成员 | Opus · High | 2 |
| ⬜ | P3-4 | Editor Console 每行显示多行、显示帧号 | Sonnet · High | 1 |
| ⬜ | P3-5 | 真机日志在编辑器的 Debugx Console 里显示，并按成员过滤 | Opus · High | 1 ~ 3，看开工前的实测 |
| ⬜ | P3-6 | 每个成员单独设置最低日志级别 | Opus · High | 2 |
| ⬜ | P3-7 | 日志限流 | Opus · High | 2 |
| ⬜ | P3-8 | 在 CI 上编译并跑测试 | Sonnet · Medium | 1 |
| ⬜ | P3-9 | `Resources/Debugx` 不进正式包 | Opus · High | 1 |

## 当前进度

（每次整节覆盖，不追加；几个人或几个会话同时在做的，写上谁）

最后更新 2026-12-23。当前阶段：**P2 功能优化**，P2-1 ~ P2-7 与 P2-R 的审查都已做完，各提交一次，停在 🔍 等用户验收；没有推送，没有发布。

- 正在做：无。
- 下一步：用户按 [P2 验收清单](开发记录/P2-验收清单.md)验收；通过后把各项打勾、详情移进归档、折叠 P2，再发布 3.1.0。P3 的内容已重新审查，做哪些、怎么排的建议在“待确认”，进 P3 前先定。
- 阻塞 / 等待：用户验收。
- 开新会话：按 `Documents/Debugx开发计划书.md` 给 P2 收尾：验收已通过，打勾、归档、折叠

## 开发项详情

没有另写回滚办法的，都是还原该项的提交；改了 DLL 的，要连同 `DebugxLog.dll` ／ `.xml` 一起还原。

P2 的各项已写到可以开工，“开发时定”的细节开工前逐条问用户。

### P2-1 本机一键编译与跑测脚本

- **现状**：P1 各项都在仓库外手工搭临时工程来编译和跑测，做法没有写进仓库，每个会话都要重搭一遍。
- **改法**：写一个 PowerShell 脚本，在指定的仓库外目录建临时工程，在 2022.3.62f3 与 6000.3.28f1 上各跑：定义与不定义 `DEBUG_X` 的编译、EditMode、PlayMode；最后打印汇总，有失败就返回非零。用法写进 `CLAUDE.md`“测试 / 运行”。
- **已知的做法与坑**：
  - 拷入 `Assets/Plugins/Debugx`、`Assets/DebugxSettings`、`Assets/Tests`（连同 `.meta`），用 `Assets/csc.rsp` 写 `-define:DEBUG_X`。
  - 先放好 `ProjectSettings/ProjectVersion.txt`，否则 Unity 当成新工程，改写 `manifest.json`。
  - manifest 只列需要的模块；不写 `com.unity.modules.textrendering`，Unity 6 没有它。test-framework 在 2022.3 用 1.1.33，Unity 6 内置 1.6.0。
  - 编译用 `-batchmode -quit`，在日志里查 `error CS` 与 `warning CS`；跑测不能加 `-quit`，退出码 2 表示有失败，看结果 xml。
- **文件**：新增脚本，位置在包外（推荐仓库根目录的 `Tools~/`）；`CLAUDE.md`。
- **测试**：在当前代码上跑通；故意改坏一个测试，确认脚本返回非零。

### P2-2 写日志文件失败的报告进不了 Debugx Console

- **现状**：P1-7 测试发现的原有问题（用户定挪到 P2，2026-12-12）。写入失败多半发生在日志回调里（如磁盘写满），回调里打的报告不会传给托管的订阅者，两个 Debugx Console 都看不到，只在原生 Console 与 Editor.log、Player.log 里。
- **改法**：把报告推迟到回调之外再发。推荐在 `RecordStart`（主线程）记下 `SynchronizationContext.Current`，`LogCallBack` 里失败时用它 `Post` 报告，下一帧在主线程打出，**不用给 DLL 加公开入口**；拿不到时照旧直接报告。`Flush` 与 `RecordOver` 本来就在回调之外，不改。
- **不可取**：“在回调里报告时不记为已报告”会让每次失败都再报一次，退回审查第 6 条修过的问题。
- **文件**：`LogOutput.cs`（DLL）。DLL 版本在这一项升到 2.5.0.0，P2-3、P2-4 的 DLL 改动追加到同一版本的更新日志。
- **测试**：`LogOutputTests` 补“回调里失败，下一帧能被 `logMessageReceivedThreaded` 订阅者收到，且只有一条”。推荐做法还没试过，先写这条测试；不成立再退回加公开入口。

### P2-3 日志文件增强

- **现状**：文件里没有版本与设备信息；一次运行的文件没有大小上限；存档最多留 20 个。
- **改法**：
  - 文件头写 App 版本、Unity 版本、设备型号、系统、内存、分辨率。在 `RecordStart`（主线程）取好，**写第一条日志时才一起写进去**：现在空文件会被删掉而不存档，先写头会让每次没有日志的运行都留下一个存档。
  - 单个文件超过上限就存档并换新文件，新文件也带文件头。上限用常量，与 `MaxArchivedLogs` 同样写法，不加设置项。滚动出来的文件也占 20 个的名额，换文件时也要清理旧存档。
  - 游戏内 Console 的设置弹层显示日志目录，并给一个复制按钮。
  - 顺带修（P2-2 发现）：上一次没走 `RecordOver` 且写入流已坏时，`RecordStart` 里的 `_writer.Dispose()` 会抛异常，这次录制起不来。
- **不含**：JSON Lines 与系统分享（已定不做，见“决策记录”）。
- **文件**：`LogOutput.cs`（DLL）；`DebugxRuntimeConsole.Source.cs`。与 P2-2 改同一个 DLL 文件，排在它后面做。
- **测试**：`LogOutputTests` 补文件头、没有日志时不留文件、超限滚动、滚动时写入失败只报一次；手动看游戏内的路径显示。
- **已定**（用户，2026-12-23）：单个文件上限 20 MB，连同 20 个存档，一个目录最多约 420 MB。

### P2-4 日志支持 context

- **现状**：原生 `Debug.Log(msg, obj)` 单击日志会高亮对应物体，Debugx 没有。而且 `Debugx.Log(1, msg, obj)`、`DebugxLogger.LogBlur(msg, obj)` 现在能编译：`UnityEngine.Object` 会隐式转成 `bool`，被当成 `showTime` 传进去，迁移时出错也不报。
- **改法**：
  - DLL 的 `Log` ／ `LogWarning` ／ `LogError`（key 与 signature 两族）各加一个带 `UnityEngine.Object context` 的重载，透传给 `unityLogger.Log(type, message, context)`，这样原生 Console 也能高亮。加了重载后，上面的误传会自动变成正确用法。
  - `DebugxRawLog` 加 `Context` 字段（`UnityEngine.Object` 引用，没有时为 null），保留现有的两个构造函数。采集器把引用随条目带到主线程，`Pump` 取走条目时换成 ID 存进 `DebugxLogEntry` 并放掉引用，Console 不长期引用物体；Editor Console 的持久化条目同步加字段。
  - 生成器给每个成员的三个方法各加一个重载，默认值与 DLL 一致。
  - Editor Console 单击条目时 `EditorGUIUtility.PingObject`，物体已销毁就什么都不做。
- **约束**：
  - `GetInstanceID()` 只能在主线程调（2022.3 与 6000.3 都会检查），所以 DLL 不取 ID，由主线程的 `Pump` 取；后台线程打的日志不能抛异常，单击也要能高亮。
  - `EditorUtility.InstanceIDToObject(int)` 在 6000.3 已标过时（改用 `EntityIdToObject`），用到时按版本分开写；`EditorGUIUtility.PingObject(int)` 与 `GetInstanceID()` 在两个版本都没有过时。
  - 游戏内 Console 不做：`PingObject` 只有编辑器里有。
  - 普通 `Debug.Log(msg, obj)` 的物体拿不到（日志回调不带 context），不在范围内。
- **文件**：`Debugx.cs`、`DebugxRawLog.cs`（DLL）；`DebugxLogCollector.cs`、`DebugxLogEntry.cs`；`DebugxConsoleWindow.cs`、`.Persistence.cs`；`DebugxLoggerCodeGenerator.cs`。
- **测试**：自动测重载选择、`showTime` 不受影响、后台线程带 context 不抛异常且能换到 ID、生成的代码；手动测单击高亮、物体销毁后单击、域重载后单击。
- **已定**（用户，2026-12-23）：`DebugxRawLog` 带物体引用，不带 instanceID；后台线程的日志因此也能高亮。

### P2-5 生成成员 Key 常量

- **改法**：生成器多输出一个嵌套静态类，可以写 `Debugx.SetMemberEnable(DebugxLogger.Keys.Blur, false)`，不用再写魔法数字。常量名沿用该成员去重后的方法后缀，两边一致。
- **约束**：常量名没有 `Log` 前缀，会遇到方法名没有的问题：签名是 C# 关键字（如 `class`）时要加 `@`；签名是 `Keys` 时会与外层类同名，编译不过，要改名。
- **文件**：`DebugxLoggerCodeGenerator.cs`。与 P2-4 改同一个文件，排在它后面做。
- **测试**：`LoggerCodeGeneratorTests` 补正常、关键字、`Keys`、重名四种签名；在临时工程里确认生成的文件能编译。

### P2-6 搜索选项

- **现状**：`LogFilter` 已支持三个选项，但不只差界面：`ConsoleListUtil.FindHits` 遇到正则直接返回 null，**正则搜索没有命中高亮**；正则写错时悄悄退回普通搜索，没有提示；正则也没有超时，写得不好的表达式会卡住编辑器或游戏。
- **改法**：
  - Editor 搜索框加下拉菜单，游戏内搜索行加紧凑的开关；选项与其他工具栏状态一样持久化。
  - 正则写错或超时时搜索框变色并提示，仍按普通文本搜索。`LogFilter` 重新给出错误状态（附录 A11 删掉的 `SearchRegexError`）。
  - `FindHits` 支持正则：命中长度不再固定等于搜索词长度，返回值要带上每处的长度，两个 Console 的高亮跟着改。
- **文件**：`LogFilter.cs`、`ConsoleListUtil.cs`；`DebugxConsoleWindow.cs`；`DebugxRuntimeConsole.View.cs`、`.Persistence.cs`。
- **测试**：`LogFilterTests`、`ConsoleListUtilTests` 补正则命中、长度为零的命中（如 `a*`）、写错、超时；手动看两个 Console 的开关、高亮与提示。

### P2-7 Editor Console 补齐小功能

- **日志文件入口**：打开 Debugx 日志所在的文件夹。`LogOutput.DirectoryPath` 要进过 Play 才有值，编辑器里的路径算法现在写在 `DebugxManager.StartLogging` 里，抽出来共用。
- **Members 菜单显示各成员条数**：用现成的 `LogStatistics.CountForMember`，与游戏内一致。
- **网络标签过滤**：用现成的 `LogFilterCriteria.NetTagMode`，照游戏内的循环按钮做，并持久化。
- **显示“已丢弃 N 条”**：`LogRingBuffer.DroppedCount`（缓冲淘汰）加 `DebugxLogStore.DroppedByBackpressure`（队列满）。两者在 Clear 后都不归零，界面上从上次 Clear 起算。
- **分栏高度跨重载保留**：给 `TwoPaneSplitView` 设 `viewDataKey`。
- **文件**：`DebugxConsoleWindow.cs`、`.Controls.cs`、`DebugxManager.cs`。
- **测试**：都是界面，手动逐项验证；窗口变窄时工具栏的收起规则也要看。

### P2-R P2 收尾审查与折叠

跨开发项的整体审查；更新三语 README；整理“遗留与新需求”；查各项归档齐全，用户确认后折叠。

以下是 P3 的项，只写目标与已查明的约束，进入 P3 时再细化。

### P3-1 游戏内 Console 的手机界面

- 现在面板固定占屏幕宽高各 66%，按物理尺寸缩放，高 DPI 手机横屏时列表只剩一两行。移动端默认全屏，桌面端可一键最大化。
- 面板与悬浮按钮避开 `Screen.safeArea`，屏幕旋转后重算。
- 悬浮按钮显示错误数，出错时变色。面板隐藏时列表不重建、统计也不更新，要另外计数。
- 往上翻时提示“+N 条新日志”，点一下回到底部。
- 面板窄的时候工具栏会折成 4 行（330 像素宽，见 [P2-6](开发记录/P2-6/Debugx-P2-6-归档.md) 的截图），P2-6 又在搜索行加了三个按钮，留给列表的高度更少。改成全屏后要重新看折行。
- 安全区与旋转可以先用编辑器自带的 Device Simulator 看，最后再上真机。

要真机实测；验证清单第 26 项一起测。

### P3-2 运行中启用与可见性接口

- 现在 `RuntimeConsoleEnabled` 只在启动时读一次，且打包版默认关闭，真机上运行中打开要重启才生效。改成运行中可以启用；启用前的日志没有采集，README 写明。
- 提供 `IsVisible` 与可见性变化事件，方便游戏屏蔽输入。程序集只在 `DEBUG_X` 下编译，调用处要包 `#if DEBUG_X`，与 `SetVisible` 相同。
- `RuntimeConsoleEnabled` 在 `Debugx` 程序集里，引用不到 Console 的界面程序集，不能在属性里直接创建。推荐：没有运行时调用 `DebugxRuntimeConsole.SetVisible(true)` 就创建并显示，`RuntimeConsoleEnabled` 仍只决定启动时要不要创建。

### P3-3 非 Debugx 日志按规则归入成员

按命名空间、程序集或文本前缀匹配，在共享层归类，规则放在项目设置里。已查明的约束：

- 命名空间与程序集规则要看堆栈；关掉堆栈的构建里只有文本前缀规则有效。
- 采集在打日志的线程上进行，不能在那里逐条解析堆栈；改在主线程归类，或先用便宜的条件筛掉。
- `DebugxLog.Console` 程序集不引用 `Debugx` 程序集，读不到 `DebugxProjectSettingsAsset`；规则要由外面传入，或放进 DLL 的 `DebugxProjectSettings`。
- 只影响 Console 里的显示与过滤；成员的打印开关和日志文件管不到这些日志，README 要写明。
- 归类要在条目进缓冲之前做完：P2-6 起每条日志会记住搜索结果，结果里用到签名与 header，事后再改就对不上。采集器的 `Pump` 在主线程上、又在进缓冲之前，正合适（P2-4 在那里把物体换成 ID）。
- 编译消息不参与归类，否则会被成员过滤藏掉。
- P3-5 也要在同一个地方“从文本还原成员”，两项挨着做，共用这一步。

细化时定：“仅 Debugx”打开时，归入成员的日志显不显示。

### P3-4 每行显示多行、显示帧号

- 多行：列表行高固定，行文字是自绘的，截断、搜索高亮与徽标都按单行写，要一起改；行数做成选项，默认一行。
- 帧号：附录 A11 删掉的 `DebugxLogEntry.FrameCount` 要重新加上，涉及采集器与持久化。`Time.frameCount` 只能在主线程读，后台线程的日志与镜像来的条目没有帧号，显示为 `-`（日志文件里已是这个写法）。在 MonoBehaviour 的构造函数与字段初始化器里，主线程上读它也会抛异常（P2-R 修过日志文件里的同一个问题），同样写 `-`。
- 加字段照 P2-4 的 `ContextId` 做：条目、留存的日志、旧存档读回时的默认值都要顾到，构造函数用新增重载，不改原有签名。

### P3-5 真机日志在编辑器里按成员显示

目标是在编辑器里看到真机日志，并能按成员过滤。

读 Unity 编辑器的程序集得出的（没有实测）：

- 2022.3：编辑器收到真机日志后，在文本前面加上 `<i>设备类型 "名字"</i> `，再用 `Debug.unityLogger` 打一遍。所以它会经日志回调进 Debugx Console，归在“未分类”，只差还原成员。
- 6000.3：除了上面这条路，还有一条成批的路，直接写进原生 Console 的存储，不经日志回调。这些行带脚本标志，而现有的镜像会跳过脚本行（以为它们一定经过了回调）。所以 **Debugx Console 里很可能看不到这些日志**；开着“替代原生 Console”时，就没有地方能看。这一点比按成员过滤更要紧。

**开工前先实测**：Windows 的 Development Build 就能测，不用等真机。看两个版本上日志有没有进来、文本与堆栈是否完整。按结果选做法：

- A（推荐，1 ~ 2 个会话）：从文本里的 `[Debugx]`、`[Sig: …]` 还原成员，不新开通道；6000.3 上让镜像把这些行读进来。关了“打印签名”的成员认不出来。
- B（约 3 个会话）：真机端用 `PlayerConnection` 发结构化日志，编辑器端用 `EditorConnection` 接收，Console 加“来源：编辑器 ／ 某台设备”的选择。要与 A 说的那些行去重。

两种都只在 Development Build 里可用。B 会把条目的字段定成传输格式，要放在 P3-3、P3-4（都会改条目字段）之后。最后要真机实测。

### P3-6 每个成员单独设置最低日志级别

例如某个成员只打印警告及以上。已查明的约束：

- 要改 DLL：`DebugxMemberInfo` 加字段，运行时开关表现在只存 `bool`。`ApplyTo` 在 Play 中重新应用设置时会保留运行时开关，级别也要一起保留。
- 旧资源没有这个字段，默认值必须等于“全部打印”。
- `LogType` 的数值不按严重程度排（Error 0、Assert 1、Warning 2、Log 3、Exception 4），不能直接比大小。
- 现有的 `SetMemberEnable`、`MemberIsEnable` 与成员开关的含义不变，级别用新增的接口设置。
- 这是打印开关，界面放在 Preferences、项目设置与运行时开关处；不放进 Console 的 Members 菜单，那里是显示过滤，两者混在一起会分不清日志是没打还是被藏了。
- 不含 Verbose 级（已定不做，见“决策记录”）。

### P3-7 日志限流

防止 Update 里的日志刷爆 Console 与日志文件。要保护日志文件就得在 DLL 里限，所以只管得到 Debugx 日志。会丢日志，必须默认关闭，且不限错误。按什么限，细化时由用户定：

- A（推荐）：按成员，每秒超过 N 条就抑制。最简单，内容带变化数字的刷屏也能限住；代价是同一成员的其他日志会一起被抑制。
- B：按相同文本。不误伤，但限不住带变化数字的日志。
- C：按调用点。最准，但每条日志都要取堆栈，或给公开方法加调用方信息参数，代价大。

“已抑制 N 条”要在下一条日志或下一秒补报，刷屏停下后也要能报出来。

P2 之后，这一项的必要性变小了：日志文件有了单个 20 MB、最多 20 个存档的上限（P2-3），刷屏不会再写满磁盘；Editor Console 会显示丢弃了多少条（P2-7）。剩下的坏处是有用的日志会被挤掉。

### P3-8 在 CI 上编译并跑测试

审查第 15 条留下的。用 GameCI 在 2022.3 与 Unity 6 上各编译一次、跑 EditMode ／ PlayMode。放在 P2-1 之后，沿用它的精简工程与 manifest；不直接用仓库的 `Packages/manifest.json`，那里有跟着 `main` 走的 unity-mcp 和固定的 test-framework 1.1.33。

- `Tools~/compile-and-test.ps1` 只能在 Windows 上跑（路径与结束进程的写法），而 GameCI 默认用 Linux 容器：能沿用的是精简工程与 manifest，或者改用 Windows 运行器。
- 有几条测试依赖 Windows 的文件锁（日志文件改不了名、被另一个实例占用的那几条），在 Linux 上可能失败，要标明平台。
- 要加一次打包：脚本和测试编译不到 `#if !UNITY_EDITOR` 的代码，P2-R 真打包、真运行之后才查出几个问题。这一步也可以先加进本机脚本，不必等 CI。

需要用户本人把 Unity 许可证与账号存进 GitHub Secrets。

### P3-9 `Resources/Debugx` 不进正式包

审查第 18 条留下的。不定义 `DEBUG_X` 的包里，`Resources/Debugx` 仍有约 630 KB（主要是主题引入的 UI Toolkit 默认主题与字体），现在写在 README 里。

可行的做法是把资源移出 `Resources`，构建时若定义了 `DEBUG_X` 就临时加进 PlayerSettings 的 Preloaded Assets，构建后还原。要确认构建中断时也能还原，并保留用户在自己的 `Resources/Debugx/Console` 放 PanelSettings 的用法。收益只有包体，优先级低。

不定义 `DEBUG_X` 的包里已经没有 Console 的代码（P2-R 实测只剩 `Debugx.dll` 与 `DebugxLog.dll`），剩下的只是这些资源。风险比收益大：要在构建时改用户的 PlayerSettings，构建中断就会把改动留在用户的工程里。

## 其他

### 决策记录

| 日期 | 决定 | 谁定 |
|---|---|---|
| 2026-12-23 | 计划书改用 dev-plan 的结构，沿用 P1、P2 编号，用过的编号不再用；归档改为每项一个文件，审查报告与手动验证清单移到 `开发记录/` | 用户 |
| 2026-12-23 | P2 只做 7 项（P2-1 ~ P2-7），做完就发布；其余 9 项挪到 P3（P3-1 ~ P3-9） | 用户 |
| 2026-12-23 | 没开工的项按开发先后重排编号，前缀跟着阶段走。旧 → 新：P2-18 → P2-1、P2-17 → P2-2、P2-4 → P2-3、P2-1 → P2-4、P2-10 → P2-5、P2-5 → P2-6、P2-9 → P2-7；P2-6 → P3-1、P2-6a → P3-2、P2-3 → P3-3、P2-9a → P3-4、P2-2 → P3-5、P2-7 → P3-6、P2-8 → P3-7、P2-12 → P3-8、P2-13 → P3-9。审查报告与归档里写的 P2-13、P2-17 是旧编号 | 用户 |
| 2026-12-23 | 取消 P2-11（游戏内调试命令 ／ 开关面板）：会把插件的定位从“日志”扩大到“调试工具箱”，真要做更适合另开一个包 | 用户 |
| 2026-12-23 | 取消 P2-15、P2-16：没有遇到过实际案例，修不彻底或收益很小；作为已知限制写在 [P1-2](开发记录/P1-2/Debugx-P1-2-归档.md)、[P1-5](开发记录/P1-5/Debugx-P1-5-归档.md) 的归档里，碰到再改 | 用户 |
| 2026-12-23 | 日志文件不做 JSON Lines（写文件时只有文本，拿不到成员信息，要在 DLL 里再做一套配对）与系统分享（Unity 没有内置接口，两个平台都要写原生插件，用显示路径加复制代替） | 用户 |
| 2026-12-23 | 不加 Verbose 级：Unity 的 `LogType` 没有这一级，要改动公开 API 和两个 Console 的级别过滤；可以单建一个默认关闭的成员代替 | 用户 |
| 2026-12-23 | P2 无人值守连续开发：每项开一个子会话（模型与深度照总览），主会话核对后每项提交一次，不推送；P2 做完后重新审查 P3 的内容 | 用户 |
| 2026-12-23 | `DebugxRawLog` 带物体引用，不带 instanceID：ID 在主线程的 `Pump` 里换，后台线程的日志也能高亮；Unity 以后改 ID 接口时只改 Unity 侧源码，不用重建 DLL | 用户 |
| 2026-12-23 | P2 的 DLL 改动合用一个版本：2.4.0.3 → 2.5.0.0，因为 P2-4 是新功能 | AI，开工前已告知用户 |

### 遗留与新需求

- **普通 `Debug.Log(msg, obj)` 在 Debugx Console 里单击不能高亮**（P2-4 发现）：日志回调不带物体；开着“替代原生 Console”时就没有地方能高亮它。Unity 自己的日志存储里有主线程日志的物体 ID，可以按文本配对找回来，建议单列一项。
- **Editor Console 多选后详情会跳行**（P2-4 发现，原有问题）：选一行、加选一行，列表刷新后再加选，详情会跳到最上面的选中行。

### 待确认

- **P3 做哪些、怎么排**（2026-12-23 重新审查后的建议，进入 P3 时定）：
  - 新增 P3-10“Editor Console 遗留修补”，放在最前面：做“遗留与新需求”里的两条（普通 `Debug.Log(msg, obj)` 单击高亮、多选后详情跳行）。都在同一个窗口里，约 1 个会话；要反射 Unity 内部的日志存储，用 Opus · High。
  - P3-5 提前，与 P3-3 挨着做：Unity 6 上很可能看不到真机日志。
  - 取消 P3-7（日志限流）：P2 之后主要的坏处已经没有了，而它会丢日志，还要改 DLL。
  - 取消 P3-9（`Resources/Debugx` 不进正式包）：只省约 630 KB，却要在构建时改用户的设置；README 已写了手动删除的办法。
  - 其余先后：P3-10 → P3-1 → P3-2 → P3-5 → P3-3 → P3-4 → P3-6 → P3-8。打包检查可以先加进本机脚本，不等 P3-8。
- **P2 验收**：要手动看的步骤、AI 按推荐定下的、要用户动手的，都在 [P2 验收清单](开发记录/P2-验收清单.md)。
- **3.0.0 还没实测的**：[手动验证清单](开发记录/手动验证清单.md)第 26 项（移动端切到后台时写盘，要真机，与 P3-1 一起测）；导出的 `.unitypackage` 没有在新工程里试装。第 27 项（装在只读目录的 Windows 包）已在 P2-R 里实测通过。

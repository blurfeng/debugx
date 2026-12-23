# Debugx 开发计划书

> 由 `CLAUDE.md` 的“仓库结构”指入，所有开发者共用。**开工先读“当前进度”**，再读要做的那一项的详情。

## 简介

- 需求单号：无
- 目标：已知的 bug 已在 P1 修完并随 3.0.0 发布；P2、P3 在此基础上补功能，P4 整体优化界面与使用体验。
- 范围：Debugx 插件（DLL 核心、Unity 运行时、编辑器工具、两个 Console）与它的测试、文档。2026-11-21 的全仓审查已随 2.5.0 发布，不在本计划里。
- 仓库 / 模块：本仓库 `blurfeng/debugx`；`Assets/Plugins/Debugx/`、`DebugxDll~/`、`Assets/Tests/`。
- 相关文档：[界面设计书](Debugx界面设计书.md)（四处界面的样子与规则）、[2026-12-12 审查报告](开发记录/Audit_2026-12-12.md)（问题与修法、新功能建议）、[手动验证清单](开发记录/手动验证清单.md)、[CHANGELOG](../Assets/Plugins/Debugx/CHANGELOG.md)（定下的行为）、三语 README（用法）。已完成的项各有一份归档，在 `开发记录/<编号>/Debugx-<编号>-归档.md`。

本计划特有的规则：

- **编号**：阶段用 P1、P2、P3…，不用字母；项写“阶段号-项号”（P2-5），前缀就是它所在的阶段，号码顺序就是开发先后（P3 例外，以总览的行序为准）。插在两项之间的加后缀（P2-3 之后插 P2-3a、P2-3b），收尾审查写 P2-R。**用过的编号不再用**，项做完、取消或挪走后也不让给别的项（2026-12-23 重排时破例一次，新旧对照见“决策记录”）。P2 加在末尾的新项从 P2-19 起（P2-8 ~ P2-18 是旧编号，其中 P2-14 已完成，P2-11、P2-15、P2-16 已取消），P3 的从 P3-10 起。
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

### P2 功能优化（已做完，等验收）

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

### P3 功能扩展（已做完，等验收）

**P3 的完成定义**：下表各项都经用户验收，2022.3 与 Unity 6 编译零错误、测试与打包检查全过，P3-R 通过并发布。

开发先后看行序，不看号码。

| 进度 | 开发项 | 内容 | 模型 | 估算 |
|---|---|---|---|---|
| 🔍 | P3-11 | 测试脚本加打包检查：真打 Windows 包并运行。归档：[P3-11](开发记录/P3-11/Debugx-P3-11-归档.md) | Sonnet · High | 1 |
| 🔍 | P3-10 | Editor Console 遗留修补：普通 `Debug.Log(msg, 物体)` 单击高亮，多选后详情不跳行。归档：[P3-10](开发记录/P3-10/Debugx-P3-10-归档.md) | Opus · High | 1 |
| 🔍 | P3-1 | 游戏内 Console 的手机界面：最大化、安全区、窄屏工具栏、错误数、新日志提示。归档：[P3-1](开发记录/P3-1/Debugx-P3-1-归档.md) | Sonnet · High | 2 |
| 🔍 | P3-2 | 游戏内 Console 支持运行中启用，提供 `IsVisible` 与可见性事件。归档：[P3-2](开发记录/P3-2/Debugx-P3-2-归档.md) | Opus · High | 1 |
| 🔍 | P3-5 | 真机日志在编辑器的 Debugx Console 里显示，并按成员过滤。归档：[P3-5](开发记录/P3-5/Debugx-P3-5-归档.md) | Opus · High | 1 ~ 3 |
| 🔍 | P3-3 | 非 Debugx 日志按规则归入成员。归档：[P3-3](开发记录/P3-3/Debugx-P3-3-归档.md) | Opus · High | 2 |
| 🔍 | P3-4 | Editor Console 每行显示多行、显示帧号。归档：[P3-4](开发记录/P3-4/Debugx-P3-4-归档.md) | Sonnet · High | 1 |
| 🔍 | P3-6 | 每个成员单独设置最低日志级别。归档：[P3-6](开发记录/P3-6/Debugx-P3-6-归档.md) | Opus · High | 2 |
| 🔍 | P3-8 | 在 CI 上编译并跑测试。归档：[P3-8](开发记录/P3-8/Debugx-P3-8-归档.md) | Sonnet · Medium | 1 |
| 🔍 | P3-R | P3 收尾审查与折叠。归档：[P3-R](开发记录/P3-R/Debugx-P3-R-归档.md) | Opus · High | 1 |

### P4 界面与体验优化（进行中）

**P4 的完成定义**：Editor Console、游戏内 Console、Project Settings、Preferences 四处界面都按用户选定的设计改完，并经用户验收；从 3.0.0 升级后，公开接口、项目设置与个人偏好都照旧可用；深色与浅色皮肤、中文与英文、2022.3 与 Unity 6 都看过；编译零错误、测试与打包检查全过，P4-R 通过并发布。

| 进度 | 开发项 | 内容 | 模型 | 估算 |
|---|---|---|---|---|
| ✅ | P4-1 | 界面设计：出样稿，由用户选方向，再写成设计书。产出：[设计书](Debugx界面设计书.md)。归档：[P4-1](开发记录/P4-1/Debugx-P4-1-归档.md) | Opus · High | 1 ~ 2 |
| ⬜ | P4-2 | 四处界面统一语言设置、名称与配色 | Sonnet · High | 1 |
| ⬜ | P4-3 | 第一次使用：缺 `DEBUG_X` 时直接提示并能一键添加，Console 与设置页能互相打开 | Opus · High | 1 |
| ⬜ | P4-4 | Editor Console 的工具栏与选项：拆开 Editor 面板，窗口窄时不再丢控件 | Sonnet · High | 2 |
| ⬜ | P4-5 | Editor Console 的列表与详情：成员标签、收起内部堆栈、右键菜单、快捷键 | Opus · High | 2 |
| ⬜ | P4-6 | 游戏内 Console：深色控件、列表行、弹层，桌面上能拖动和缩放 | Opus · High | 2 |
| ⬜ | P4-7 | 设置页：成员改成表格，字段名看得懂，标出个人设置与项目默认的差别 | Opus · High | 2 |
| ⬜ | P4-R | P4 收尾审查：四处界面一致、升级兼容、README 重写与重截图、折叠 | Opus · High | 1 ~ 2 |

## 当前进度

（每次整节覆盖，不追加；几个人或几个会话同时在做的，写上谁）

最后更新 2026-12-23。**P2 与 P3 已由一个子会话在编辑器里代为验收：21 步里 19 步通过、2 步部分通过，真机的 8 步没做。P4（界面与体验优化）进行中：P4-1 已通过，接下来做 P4-2。** P2、P3 每项停在 🔍；都在 `dev` 上，没有发布。

- 验收查出的问题（经过见 [P2](开发记录/P2-验收清单.md)、[P3](开发记录/P3-验收清单.md) 清单开头的“实测结果”）：一次异常在 Debugx Console 里显示两行，是 P3-5 的回归，已修，见 [P3-5 归档](开发记录/P3-5/Debugx-P3-5-归档.md)的“验收后修正”；展开再收起 Editor 面板后详情被压扁，放在 P4-4 修。
- 下一步：
  1. 做 P4-2，样子与数值照[设计书](Debugx界面设计书.md)。
  2. 用户看过实测结果后，P2、P3 通过的项打勾，详情移进它的归档；一个阶段全部通过后折叠。
- 阻塞 / 等待：用户看实测结果；发布顺序（见“待确认”）；两份清单“要你动手的”一节。P4 会改界面，所以真机的 8 步与 README 重新截图，建议等 P4 做完只做一次。只想先发布 P2 时，从提交 `df516c8` 定版，它之后都是 P3 的改动。
- 开新会话：按 `Documents/Debugx开发计划书.md` 执行 P4-2

## 开发项详情

没有另写回滚办法的，都是还原该项的提交；改了 DLL 的，要连同 `DebugxLog.dll` ／ `.xml` 一起还原。

P2 与 P3 的各项都已做完，详情留在这里，用户验收通过后逐项移进归档。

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

以下是 P3 的项。没写是谁定的“已定”，都是 AI 按推荐定的，做完后放进 P3 验收清单请用户过目。

### P3-11 测试脚本加打包检查

- **现状**：脚本和测试都编译不到 `#if !UNITY_EDITOR` 的代码，P2-R 真打包、真运行之后才查出几个问题。
- **改法**：`compile-and-test.ps1` 加开关 `-Build`，不加时照旧，约 1 分钟跑完。加上后，每个 Unity 版本给定义与不定义 `DEBUG_X` 的两个工程各打一个 Windows 包，并运行一次。
  - 包里带一个冒烟脚本，只由测试脚本拷进临时工程：打几条成员日志（含带物体的、后台线程的）、确认游戏内 Console 能显示，然后退出。
  - 判定：打包零错误、插件零警告；退出码为 0，`Player.log` 里没有异常；定义了宏的包写出日志文件，打的日志都在；不定义的包不写日志文件，`Player.log` 里没有 `debugx` 字样。
  - 默认打 Mono，可以指定 IL2CPP（慢，收尾审查时用）。
- **文件**：`Tools~/` 下的脚本。
- **测试**：两个版本都跑通；故意改坏一处 `#if !UNITY_EDITOR` 的代码，确认脚本返回非零。

### P3-10 Editor Console 遗留修补

- **现状**：
  - 普通 `Debug.Log(msg, obj)` 在 Debugx Console 里单击不能高亮：日志回调不带物体。开着“替代原生 Console”时就没有地方能高亮它。Unity 自己的日志存储里有主线程日志的物体 ID。
  - 多选后详情会跳行：选一行、加选一行，列表刷新后再加选，详情会跳到最上面的选中行。游戏内 Console 用的是同一套选中逻辑。
- **改法**：
  - 单击一条没有物体 ID 的非 Debugx 日志时，才去 Unity 的日志存储里找同一条，用它的物体 ID 高亮，平时没有额外开销。文字相同的有好几条时，按“从新到旧第几条”对应。找不到就什么都不做。
  - 刷新后恢复选中时，把主选中行放回原来的位置（选中列表的第一个），两个 Console 一起修。
- **约束**：读取走 `EditorLogEntriesMirror` 现成的入口，它会临时解除并还原原生 Console 的过滤；物体 ID 的字段名在各版本不同，反射拿不到就不高亮。
- **文件**：`EditorLogEntriesMirror.cs`、`DebugxConsoleWindow*.cs`、`ConsoleListUtil.cs`、`DebugxRuntimeConsole.View.cs`。
- **测试**：自动测查找与配对（重复文字、已折叠、原生存储被清空）、主选中行的恢复；在编辑器里实点。

### P3-1 游戏内 Console 的手机界面

- **现状**：面板固定占屏幕宽高各 66%，按物理尺寸缩放。高 DPI 手机的逻辑尺寸很小（1080 × 2400、420 dpi 约为 247 × 549），工具栏会折成好几行（330 宽时 4 行，见 [P2-6](开发记录/P2-6/Debugx-P2-6-归档.md) 的截图），横屏时列表只剩一两行。没有避开刘海与圆角。面板关着时看不出有没有报错；往上翻时不知道来了多少新日志。
- **改法**：
  - **最大化**：右上角关闭按钮左边加最大化 ／ 还原按钮。手机默认最大化，桌面默认不最大化，选择与其他工具栏状态一样留存。
  - **安全区**：悬浮按钮与面板都放在安全区内，旋转或尺寸变化时重算。
  - **窄面板的工具栏**：放不下时只留一行常用的（Clear、Copy、三个计数、“更多”），其余收在“更多”里，点开才占地方。
  - **矮面板的详情**：面板很矮时（如手机横屏），没有选中日志就不显示详情，高度让给列表。
  - **悬浮按钮**：显示面板关着期间新来的错误数并变红，打开面板后清零。
  - **新日志提示**：往上翻时，列表底部居中显示“+N”，N 是离开底部之后新来的、符合当前过滤的条数；点一下回到底部。
- **约束**：面板关着、列表上翻时都不重建列表，两个数要另外计，不能为此重建。读屏幕与平台用 `UnityEngine.Device` 下的类，编辑器自带的 Device Simulator 才能模拟。
- **文件**：`Runtime/ConsoleUI/` 下的各文件。
- **测试**：PlayMode 测最大化的留存、两个计数、窄与矮两种布局；用 Device Simulator 看手机竖屏与横屏并截图。真机留给用户，验证清单第 26 项一起测。

### P3-2 运行中启用与可见性接口

- **现状**：`RuntimeConsoleEnabled` 只在启动时读一次，打包版默认关闭，真机上运行中打开要重启才生效；Console 没创建时 `SetVisible` 什么都不做；游戏不知道面板开没开，没法屏蔽自己的输入。
- **改法**：都加在 `DebugxRuntimeConsole` 上，是公开接口，发布后收不回。
  - `SetVisible(true)`：还没有 Console 时先创建再显示。`RuntimeConsoleEnabled` 仍只决定启动时要不要自动创建。启用之前的日志没有采集，README 写明。
  - `static bool IsVisible`：面板是否开着。
  - `static event Action<bool> VisibilityChanged`：只在真的变化时触发；Console 被停用或销毁也算关上。订阅者抛异常不能影响 Console。
- **约束**：`RuntimeConsoleEnabled` 在 `Debugx` 程序集里，引用不到 Console 的界面程序集，不能在它的 setter 里创建。关闭域重载时，静态事件与状态不能带进下一次运行。这个程序集只在 `DEBUG_X` 下编译，示例代码要包 `#if DEBUG_X`。
- **文件**：`DebugxRuntimeConsole.cs`；三语 README。
- **测试**：PlayMode 测运行中创建、事件次数与参数、停用与销毁、订阅者抛异常、找不到 PanelSettings。

### P3-5 真机日志在编辑器里按成员显示

目标是在编辑器里看到真机日志，并能按成员过滤。

读 Unity 编辑器的程序集得出的（没有实测）：

- 2022.3：编辑器收到真机日志后，在文本前面加上 `<i>设备类型 "名字"</i> `，再用 `Debug.unityLogger` 打一遍。所以它会经日志回调进 Debugx Console，归在“未分类”，只差还原成员。
- 6000.3：除了上面这条路，还有一条成批的路，直接写进原生 Console 的存储，不经日志回调。这些行带脚本标志，而现有的镜像会跳过脚本行（以为它们一定经过了回调）。所以 **Debugx Console 里很可能看不到这些日志**；开着“替代原生 Console”时，就没有地方能看。这一点比按成员过滤更要紧。

- **先实测**：Windows 的 Development Build 就能测，不用等真机。看两个版本上日志有没有进来、文本与堆栈是否完整。结果与上面不符时以实测为准，目标不变。
- **改法**（已定）：
  - 从文本里的 `[Debugx]`、网络标签、时间、`[Sig: …]` 还原成员，不新开通道。放在采集器的 `Pump` 里、进缓冲之前；P3-3 也用这一步。关了“打印签名”的成员认不出来，仍归“未分类”，README 写明。
  - 6000.3 上让镜像把真机的行读进来，不与经过回调的重复。
- **不做**：真机端用 `PlayerConnection` 发结构化日志、编辑器端单独接收并按设备选择来源。约 3 个会话，还会把条目的字段定成传输格式；上面的做法不够用时再考虑。
- **文件**：`DebugxLogCollector.cs`、`EditorLogEntriesMirror.cs`、`DebugxConsoleWindow.NativeMirror.cs`。
- **测试**：自动测文本还原（各种成员设置、嵌着 `[Debugx]` 的外部日志、多行）；两个版本各用 Windows Development Build 实测。真机留给用户。

### P3-3 非 Debugx 日志按规则归入成员

- **现状**：第三方插件、引擎与裸 `Debug.Log` 的日志都归在“未分类”，只能一起显示或一起隐藏。
- **改法**：
  - 项目设置里加一张规则表，随项目提交：每条是“类型 + 匹配内容 + 成员”，从上往下第一条匹配的生效。类型有三种：文本开头、命名空间（含子命名空间）、程序集名。后两种看的是调用 `Debug.Log` 的那一帧。
  - 在采集器的 `Pump` 里、进缓冲之前归类（P3-5 的那一步），条目换上成员的 key、签名、颜色与 header，文本不改。
  - 规则由外面传给采集器：Editor 窗口与游戏内 Console 各自从 `DebugxProjectSettingsAsset` 读，不改 DLL。没有规则时没有额外开销。
- **已定**：打开“仅 Debugx”时，归入成员的日志照样显示，开关的说明跟着改；修改规则只影响之后的日志。
- **约束**：
  - 命名空间与程序集规则要看堆栈；关掉堆栈的构建里只有文本规则有效。堆栈文字里没有程序集名，要用类型名去查（`StackTraceParser` 里有现成的查法），结果要缓存。
  - 采集在打日志的线程上进行，不能在那里解析堆栈。
  - 只影响 Console 里的显示与过滤；成员的打印开关和日志文件管不到这些日志，README 写明。
  - 每条日志会记住搜索结果，里面用到签名与 header，所以必须在进缓冲之前归类完。
  - 编译消息不参与归类，否则会被成员过滤藏掉。
  - 原生镜像靠“未分类 + 文字相同”认出已经送达的日志，归类后要仍然认得出，否则会多出一条。
- **文件**：`DebugxLogCollector.cs`、`LogFilter.cs`；`DebugxProjectSettingsAsset.cs`、`DebugxProjectSettingsProvider.cs`；两个 Console 的接线；三语 README。
- **测试**：自动测三种规则、先后、没有堆栈、成员已删除、与镜像配对、编译消息不受影响；在设置页实际增删改。

### P3-4 每行显示多行、显示帧号

- **多行**：Editor 面板的 View 里加“每行行数”，1 ~ 5，默认 1。多于一行时保留消息里的换行，显示前几行，不自动折行。列表行高固定，行文字是自绘的，截断、搜索高亮与徽标都按单行写，要一起改。
- **帧号**：View 里加“显示帧号”，默认关，显示在时间后面。`DebugxLogEntry` 加回 `FrameCount`（附录 A11 删掉的）。
  - `Time.frameCount` 只能在主线程读，在 MonoBehaviour 的构造函数与字段初始化器里读也会抛异常（P2-R 修过日志文件里的同一个问题）。取不到的、后台线程的、镜像来的条目都显示 `-`，与日志文件的写法一致。
  - 加字段照 P2-4 的 `ContextId` 做：条目、留存的日志、旧存档读回时的默认值都要顾到；构造函数用新增重载，不改原有签名。
- **文件**：`DebugxLogEntry.cs`、`DebugxLogCollector.cs`、`ConsoleListUtil.cs`；`DebugxConsoleWindow*.cs`；三语 README。
- **测试**：自动测多行文本与命中位置、帧号的取得与留存；在编辑器里看 1、3、5 行的显示并截图。

### P3-6 每个成员单独设置最低日志级别

例如某个成员只打印警告及以上。

- **公开接口**（DLL，发布后收不回）：
  - `enum DebugxLogLevel { Log = 0, Warning = 1, Error = 2 }`，表示“打印这一级及以上”。不用 `LogType`：它的数值不按严重程度排，而且 0 是 Error，旧资源没有这个字段，读出来会变成只打印错误。
  - `Debugx.SetMemberMinLevel(int key, DebugxLogLevel level)`（带 `[Conditional("DEBUG_X")]`）、`Debugx.MemberMinLevel(int key)`，与 `SetMemberEnable`、`MemberIsEnable` 对应；`DebugxMemberInfo.minLevelDefault`。
- **在哪里设**：项目设置的成员详情（随项目提交）；Preferences 的成员列表（个人覆盖，只在编辑器里生效，与成员开关一样）；游戏内 Console 的 Settings 弹层（运行时）。不放进 Console 的 Members 菜单：那里是显示过滤，两者混在一起会分不清日志是没打还是被藏了。
- **约束**：
  - 现有的成员开关含义不变：开关关着就什么都不打，开着再看级别。`LogAdm` 与未注册成员不受影响。
  - `ApplyTo` 在 Play 中重新应用设置时会保留运行时开关，级别也要一起保留。
  - 级别与开关一样会被后台线程读，用同一把锁。
  - 不含 Verbose 级（已定不做，见“决策记录”）。
- **文件**：`Debugx.cs`、`DebugxMemberInfo.cs`（DLL，追加到 2.5.0.0 的更新日志；P2 若已先发布则升新版本）；`DebugxMemberInfoAsset.cs`、`DebugxProjectSettingsAsset.cs`、`DebugxStaticData.cs`；两个设置页；`DebugxRuntimeConsole.Source.cs`；三语 README。
- **测试**：自动测各级别的打印与丢弃、旧资源读出来是全部打印、Play 中重新应用设置后保留、个人覆盖与重置；手动看两个设置页与弹层。

### P3-8 在 CI 上编译并跑测试

审查第 15 条留下的。用 GameCI 在 2022.3 与 Unity 6 上各编译一次、跑 EditMode ／ PlayMode、打一次包。

- 沿用 `Tools~/compile-and-test.ps1` 的精简工程与 manifest，不直接用仓库的 `Packages/manifest.json`：那里有跟着 `main` 走的 unity-mcp 和固定的 test-framework 1.1.33。脚本本身只能在 Windows 上跑，而 GameCI 默认用 Linux 容器。
- 有几条测试依赖 Windows 的文件锁（日志文件改不了名、被另一个实例占用的那几条），要标明平台，在 Linux 上跳过。
- **已定**：没有配置密钥时自动跳过，不报失败。
- **要用户做**：把 Unity 许可证与账号存进 GitHub Secrets，再推送。AI 不能代填，也不推送，所以这一项只能写好并做静态检查，真正跑通要等用户。

### P3-R P3 收尾审查与折叠

跨开发项的整体审查；真打包（Mono 与 IL2CPP）并运行；核对三语 README；整理“遗留与新需求”；查各项归档齐全；写 P3 验收清单。用户确认后折叠。

### P4 各项共同的约束

- **只改界面，不改日志**：不动 DLL。日志文本里的 `[Debugx][Sig: 签名]` 是原生 Console、日志文件与真机日志归类的依据，只能在显示时换样子；复制、搜索、日志文件里的内容不变。
- **公开接口只增不减**：界面代码里有不少是公开的（`DebugxConsoleStyle`、`LangWidth`、`GUILayoutEx`、`GUIStyleEx`、`FadeArea`、`ColorDispenser`、`DebugxStaticData.ToolTip*`），不再用的也留着，否则要升 4.0.0。
- **用户的东西不丢**：项目设置资源与已有的偏好键照旧读得出来，键改名的要迁移。
- **不变慢、不变大**：十万条日志时的刷新与滚动不比现在慢；`Resources/Debugx` 会打进正式包，不往里加字体和大图。
- **都要看过**：2022.3 与 6000.3、深色与浅色皮肤、中文与英文、缩放大于 100% 的屏幕。
- **重要的话不能只写在 tooltip 里**：Unity 默认在 Play 中不显示编辑器的 tooltip，而 Console 多半在 Play 中用。状态与出错原因要直接写在界面上。
- 测试里按字段名或控件名找界面元素（如 `_searchField`、`_netButton`、`debugx-more`、`min-level-<key>`），改名时一起改。

P4-2 ~ P4-7 的样子、名称与数值都在[设计书](Debugx界面设计书.md)里，下面只写怎么改；两处说法不同时以设计书为准。先后：P4-2、P4-3 按顺序做；之后 P4-7 与 P4-4 ~ P4-6 没有共同的代码文件，可以同时做，`CHANGELOG.md` 与 README 放到最后改；P4-4、P4-5、P4-6 按顺序做。旧控件的去处照 [P4-1 归档](开发记录/P4-1/Debugx-P4-1-归档.md)的“功能对照”逐个核对。README 的正文在每一项里改，截图留到 P4-R 一起重截。

### P4-2 统一语言、名称与配色

- **现状**：
  - 语言有三套：Editor Console 有自己的开关，默认英文，放在 Editor 面板最下面；设置页跟随系统语言，但只翻译说明文字，字段名一直是英文；游戏内 Console 只有英文。
  - 设置页有 11 条 tooltip 只有中文（9 个 `DebugxStaticData.ToolTip*`，加成员的 `Header` 与 `Color`），英文系统上看到的也是中文，README 却让用户靠 tooltip 了解字段。
  - 名称不统一：菜单写 `DebugxConsole`，窗口标题写 `Debugx Console`；游戏内的 `Members` 弹层只管显示，`Settings` 弹层里的 `Members` 管真正的打印，都是一排勾选框，分不出来；最低级别在游戏内写 `Log+` ／ `Warn+` ／ `Error`，设置页写 `Log` ／ `Warning` ／ `Error`。
  - 语言按钮只写 `EN`，分不清是当前语言，还是点了要切到的语言。
  - 普通日志的图标是近白色，浅色皮肤下几乎看不见（P4-1 发现）。
  - Editor Console 每次关窗都会存下语言，没选过的人也存着“英文”，分不清是不是用户选的（P4-1 发现）。
- **前置**：无（P4-1 已通过）。
- **改法**：
  - **语言**：在编辑器程序集里加一个内部的语言设置（跟随系统 ／ 中文 ／ English），存在本机的偏好里，三处界面都读它，改了立即重画。`DebugxStaticData.IsChineseSimplified` 是公开的只读字段，留着不动，界面代码不再用它。
  - **迁移**：读到旧键 `LangChinese` 为真时设成中文，否则跟随系统；只迁移一次，旧键留着。
  - **文字表**：三处编辑器界面的文字集中到一个内部的双语表，照设计书第 6 节；每条中英文都要有。`DebugxStaticData.ToolTip*` 是公开常量，留着不再用。
  - **配色**：共享层 `Runtime/Console/` 加一个公开的静态类放两个 Console 共用的颜色与成员颜色换算（设计书第 3 节）。两个 Console 与设置页的旧样式常量，能指过来的指过来。
  - **语言入口**：Preferences 加“界面”一组。Console 现有的语言按钮先换成下拉，P4-4 再挪进齿轮。
  - 这一项只换名称、语言与颜色，不动布局。工具栏固定宽度放不下新名称时，先加宽，P4-4 会换成按文字量宽度。
- **文件**：新增语言与文字表（`Editor/`）、共用颜色（`Runtime/Console/`）；`DebugxConsoleWindow*.cs`、`DebugxConsoleStyle.cs`、`DebugxRuntimeConsoleStyle.cs`、`DebugxProjectSettingsProvider.cs`、`DebugxPreferencesProvider.cs`、`DebugxStaticDataEditor.cs`、`GUILayoutEx.cs`、`DebugxProjectSettingsAssetIns.cs`；CHANGELOG 与三语 README。
- **测试**：
  - 自动：文字表每条都有中英文；旧偏好的三种情况（真、假、没有）迁移正确且只迁移一次；成员颜色换算后的对比度，遍历全部色相，标签不低于 5、正文不低于 4.5。
  - 要跟着改：`ConsoleSmallFeaturesTests`、`ConsoleSearchOptionsTests` 里调用 `ToggleLanguage` 与比较英文、中文字样的几条；`ConsoleWindowTestBase` 的偏好键列表。
  - 手动：两种语言、两种皮肤下四处界面各看一遍，字段名不截断。
- **开发时定**：普通日志图标调深用 `Image.tintColor`，两个版本都要看过。

### P4-3 第一次使用与互相打开

- **现状**：
  - 没有定义 `DEBUG_X` 时插件什么都不打印。只有两个设置页会提示，而且要用户自己去 Player 设置里加；Debugx Console 里没有任何说明。
  - 成员在 Project Settings 里配，自己的开关在 Preferences，运行中的开关在 Console 的 Editor 面板，三处之间没有入口，只能靠 README 知道去哪。
- **前置**：P4-2。
- **改法**：
  - **提示条**：Console 用 UI Toolkit、两个设置页用 IMGUI 各画一条，文字与按钮的动作共用。是否缺宏照旧用 `#if !DEBUG_X` 判断，它反映的是真正的编译结果，不受宏写在哪里影响。
  - **添加**：点按钮先弹确认，写明平台、会改的文件、会重新编译。确认后重新读一遍当前的宏，没有才加在末尾，用 `PlayerSettings.GetScriptingDefineSymbols` ／ `SetScriptingDefineSymbols(NamedBuildTarget)`，专用服务器平台要取 `NamedBuildTarget.Server`。
  - **Unity 6 的 Build Profile**：当前启用的配置有自己的宏时，确认框写明只加到共用的 Player 设置，不改那个配置。
  - **已经有宏却还没生效**（正在编译，或编译出错没有重载）时，不显示添加按钮，改写“已添加，等编译完成”。
  - **还没有日志**：照设计书 8.7。
  - **入口**：照设计书 10.3。Console 的两个入口先放在 Editor 面板，P4-4 挪进齿轮。
- **约束**：不自动添加，只在用户点了之后改；只改当前平台，原有的宏与顺序不变。
- **文件**：新增缺宏提示与添加（`Editor/`）；`GUILayoutEx.cs`（公开的 `DebugxDefineMissingWarning` 留着，改成调用新的）、`DebugxConsoleWindow.cs`、两个设置页；CHANGELOG 与三语 README 的快速开始。
- **测试**：
  - 自动：把“算出新的宏列表”写成纯函数，测空列表、已有别的宏、已经有 `DEBUG_X`、前后有空格。不在测试里改本工程的 PlayerSettings。
  - 临时工程里，两个 Unity 版本各做一遍：添加后原有的宏都在、不重复，取消后什么都不改；Unity 6 再试一次启用了带宏的 Build Profile。
- **回滚**：还原提交即可；已经加进工程的 `DEBUG_X` 不受影响。

### P4-4 Editor Console 的工具栏与选项

- **现状**：
  - `Editor` 按钮看名字不知道是什么。点开是一块约 390 像素高的面板，16 个控件混在一起：过滤、显示选项、长期设置、只在 Play 中可用的开关、测试打印、语言。面板不能滚动，还把列表往下挤，窗口高约 500 时列表只剩两三行，而窗口最小高度只有 320。勾选框有的对齐成一列，有的跟在文字后面；进 Play 或重编译后，面板会自己收起。
  - 窗口高约 500 时，展开再收起这块面板，详情从 140 像素被压到十几像素，几乎看不见，要拖分隔线或重开窗口才恢复（验收问题 2；分栏控件自带的行为，P2-7 的已知限制）。
  - 窗口窄时控件直接消失，也没有“更多”可点：英文约 564 像素以下、中文约 504 以下没有搜索框；再窄时先是 `Members` 与 `Net`，然后 `Editor` 与 `Error Pause` 也没了。藏起来的过滤仍然生效，看着像丢了日志。
  - 成员过滤或 `Debugx Only` 生效时，工具栏上没有标志，三个计数也仍是总数：实测显示 15 ／ 4 ／ 2，列表里只有 2 行，像是丢了日志。
  - `Members` 是系统菜单，每点一项就关掉，要改几个成员得反复打开；点 `All` 只能全选，没有全不选，也没有“只看这一个”。游戏内的弹层有 `All` ／ `None`，也不会自己关。
  - 三个搜索选项藏在放大镜里，开着哪些看不出来；正则写错时只有文字变红，原因写在 tooltip 里，Play 中默认看不到。游戏内是三个按钮加一行红字。
  - 把 `Buffer Capacity` 改小会立刻丢掉旧日志，事先没有提示。
  - `Collapse`、`Error Pause`、`Members`、`Editor` 与三个计数都没有 tooltip。
  - 成员过滤不保存，关窗或重编译后回到全部，而 `Debugx Only` 与 `Net` 会保存（P4-1 发现）。
  - 运行中关掉打印总开关，或只打印某个 Key 后，日志不再出现，界面上没有说明（P4-1 发现）。
- **前置**：P4-2、P4-3。
- **改法**（样子照设计书 8.1 ~ 8.4）：
  - **工具栏**：两条 `Toolbar`，宽时只用第一条；换行与收起按各控件的实际宽度算，不再用 `LangWidth`。搜索框换成 `ToolbarSearchField` 加三个按钮。
  - **下拉窗**：成员、显示、齿轮三个 `PopupWindowContent`，内容用 UI Toolkit；2022.3 在 `OnOpen` 里建，6000.3 可以用 `CreateGUI`。删掉 Editor 面板与 `RefreshEditorPanel`。
  - **提示条**：缺宏、打印被关、过滤、正则出错、丢弃五种，照设计书 8.2。
  - **计数**：重建列表时顺带数出经过成员、只看 Debugx、网络、搜索的条数，再按级别过滤，不另外遍历一次；列表暂停刷新时也要更新。
  - **成员过滤保存**：存隐藏了哪些 Key，按工程存（键里带工程路径，与 `DebugxStaticData` 的做法一样）。
  - **容量改小**：先写会丢几条，确认后才设。
  - **分栏高度**：记住用户拖的值；窗口、提示条改变高度后，放得下就恢复它。
- **约束**：现有的偏好键照旧读写；`_store` 的过滤结果不变，只是多数一份条数。
- **文件**：`DebugxConsoleWindow.cs`、`.Controls.cs`、`.ViewOptions.cs`、`DebugxConsoleStyle.cs`，三个下拉窗各一个新文件；计数在 `Runtime/Console/` 的 `DebugxLogStore.cs`、`LogFilter.cs`；CHANGELOG 与三语 README 的工具栏、Editor 面板两节。
- **测试**：
  - 自动：宽 280 ~ 1200 每隔 20、中英文各一遍，每个功能要么在工具栏上，要么在开着的菜单里，互不重叠；成员过滤关窗再开还在，新增的成员默认可见；计数与列表一致；分栏高度在窗口变矮再变高后恢复；改小容量，取消时一条不丢。
  - 要跟着改：`ConsoleSearchOptionsTests`（搜索框类型、菜单、tooltip）；`ConsoleSmallFeaturesTests` 的 `NetButton_*`、`MemberMenu_*`、`DroppedCount_*`；`ConsoleRowLinesTests` 只核对。
  - 性能：十万条日志、开着搜索时的重建耗时与改之前比较，记进归档。
  - 手动：在 796 × 498 的停靠窗口里反复开关三个下拉窗，进出 Play 各一次。
- **开发时定**：恢复分栏高度时怎么改 `TwoPaneSplitView`，两个版本都要试；做不到就改用自己写的分隔线。

### P4-5 Editor Console 的列表与详情

- **现状**：
  - 成员日志每行都原样显示 `[Debugx][Sig: Blur]`，约占 110 像素，正文被往后挤；是谁打的只能读文字，不能点。
  - 选中一条成员日志后，详情里先是 5 行 Unity 与 Debugx 的内部调用，然后才是自己的代码。“堆栈：仅脚本”能去掉它们，但默认关着，放在 Editor 面板里。
  - 详情里没有时间与帧号，也没有复制按钮。
  - 右键菜单只有两种复制；快捷键只有复制，没有 Ctrl+F、Esc、跳到下一条错误。
  - 往上翻以后没有“有新日志”的提示，游戏内 Console 有 `+N`。
  - 行里有粗体时，搜索高亮会偏几个像素（P2-6 的已知限制）。
  - 开着“搜索堆栈”时，只在堆栈里命中的行没有任何说明，看不出为什么被搜到；两个 Console 都这样。
  - `Lines per Row` 设为 3 时，只有一行的日志也占三行高；从 3 改到 5，选中的行会被挤出视野。
  - 浅色皮肤下看不清成员日志：颜色按创建者的皮肤算，Normal 的白字对比度只有约 1.7（P4-1 发现）。
- **前置**：P4-4。
- **改法**（样子照设计书 8.5 ~ 8.8）：
  - **去前缀**：在共享层写一个函数，输入一条日志，给出去掉前缀后的富文本与去掉了哪几段；逐段从开头核对，对不上就返回原文。两个 Console 都用它，所以要考虑设备名与 `showTime`。
  - **标签**：用 UI Toolkit 的 `Label` 放在 IMGUI 正文前面，能点；点标签时拦下事件，不改变选中，也不触发高亮物体。
  - **搜索高亮**：过滤仍按原文；高亮在去掉前缀后的文字上重新找，命中只落在前缀里的给标签加亮边。粗体的宽度用带富文本的样式量，修掉偏移。
  - **详情**：标题行用 UI Toolkit，正文仍是一整块 IMGUI 可选文字，“还有 N 行”单独一行。没有源文件的帧算内部调用；一帧源文件都没有时全部显示。
  - **旧选项**：`StackScriptOnly` 每次都会存，分不清是不是用户选的，所以换新键“显示内部调用”，默认关；旧键留着不读。
  - **成员颜色**：正文按 P4-2 的换算显示。
  - 右键菜单、快捷键、“↓ N 条新日志”、“命中堆栈”、改行数时的滚动、单击编译消息高亮脚本。
- **约束**：折叠、原生镜像的配对、留存、复制都用原文，不受影响；去前缀的结果只在绑定行时算，不提前算十万条。
- **文件**：`DebugxConsoleWindow.cs`、`.Copy.cs`、`.ViewOptions.cs`、`.CompileMirror.cs`；共享层 `ConsoleTextUtil.cs`、`ConsoleListUtil.cs`；CHANGELOG 与三语 README 的列表与详情一节。
- **测试**：
  - 自动：去前缀覆盖有无签名、时间、网络标签、Header、设备名、未登记、规则归入的普通日志、工程自己在前面加的文字、签名里有 `]` 或富文本标签；截断后标签仍闭合；高亮位置；全是无源文件的帧时不收起；复制的内容与改之前逐字相同。
  - 要跟着改：`ConsoleContextPingTests`（点标签不高亮物体、不改变选中）、`ConsoleRowLinesTests`（选中行留在视野里）、`ConsoleSmallFeaturesTests` 的 `Reload_LeavesNoDetailTextOfTheOldSelection`。
  - 性能：十万条日志滚动与刷新的耗时与改之前比较，记进归档。
  - 手动：两种皮肤各看一遍；快捷键各按一次，进出 Play 时也试。
- **开发时定**：`F8` 与常用编辑器快捷键有没有冲突，有就换，并改设计书 8.8。

### P4-6 游戏内 Console

- **现状**：
  - 输入框、勾选框、滚动条用的是 Unity 默认主题，在深色面板上是一块块白色；按钮、勾选框、计数三种样式混着用。
  - 手机竖屏上，图标、时间与前缀约占六成行宽，正文只剩二十来个字符。
  - 面板较大时（如桌面），没选中日志，下面 35% 也一直是空的详情区。
  - `Clear` 要按住 1 秒才清空，界面上没有提示，只写在 README 里。
  - 弹层只能点 `X` 或再点一次按钮才关，点外面不关；它的 `X` 与关掉整个 Console 的 `X` 一模一样，横屏时还挨在一起。
  - 级别按钮写着 `Log+`、`Warn+`，看不懂；关着的搜索选项是半透明的，像是不能点，开着又只亮一点。
  - `Copy Path` 点了没有任何反馈。
  - 窄面板上长日志在边缘直接截断，没有 `…`；展开 `More` 后工具栏加搜索占五行，列表只剩五六行。
  - 桌面上面板固定在左上角、占 66%，不能拖动和缩放，会挡住游戏画面；手机上还原后又太小（横屏约 362 × 163，P3-1 的遗留）。
  - 详情里也先是内部调用；成员过滤重启后不保留（P4-1 发现）。
- **前置**：P4-5（共用去前缀、标签颜色与“命中堆栈”）。
- **改法**（样子照设计书第 9 节）：
  - **主题**：`DebugxRuntimeTheme.tss` 补深色的输入框、勾选框、滚动条，选择器限在 Debugx 的面板下；写在代码里的颜色与尺寸能移进主题的移进去。
  - **工具栏**：按 640 与 420 两个界限排成一行、一行、两行；`More` 从展开工具栏改成弹层。
  - **列表与详情**：标签、去前缀、网络标签用 P4-5 的共享函数，长日志加 `…`；没选中就没有详情；矮的面板详情放右边；上边缘能拖，保存高度；内部调用的规则与编辑器一致，但打包后的堆栈通常没有源文件，那时全部显示。
  - **弹层**：下面铺一层透明的遮罩接住外面的点击；标题行右边是 `Done`，去掉 `X`。
  - **按钮反馈**：`Clear` 的按住提示；三处复制都写 `Copied`；最低级别换成三个图标。
  - **移动与缩放**：桌面拖把手移动、拖右下角缩放；存成相对安全区的比例，读出来后收回安全区内；手机还原后不小于 320 × 220。
  - 成员过滤保存隐藏了哪些 Key，与编辑器一致。
- **约束**：不用 `TwoPaneSplitView`，它的光标在运行时会刷屏警告；按钮不比现在小；安全区、软键盘、旋转、追新的行为不变（P3-1、P3-R 修过的不能退回去）；工程自己换了主题的不受影响；`DebugxRuntimeConsole` 的公开接口不变；`Resources/Debugx` 不加字体与图片。
- **文件**：`DebugxRuntimeConsole*.cs`、`DebugxRuntimeConsoleStyle.cs`、`Resources/Debugx/DebugxRuntimeTheme.tss`；CHANGELOG 与三语 README 的游戏内一节。
- **测试**：
  - 自动，`DebugxRuntimeConsoleMobileTests` 改动最多：
    - 重写：`Portrait_FoldsTheToolbarIntoMore`、`Narrow_MoreButton_*`、`TinyPanel_PopupCloseButton_*`（改成点外面与 `Done` 能关）、`Portrait_SettingsPopup_*`（按钮文字换成图标）、`Landscape_*`（详情在右边）、`Desktop_LooksAsBefore_*`、`Maximized_*`（还原后的最小尺寸）。
    - 新增：拖动、缩放、换分辨率后仍在屏幕内、详情高度保存、247 ~ 900 宽 `999+` 时不重叠。
    - 不改就要通过：安全区、追新、停用组件、错误计数、`+N` 几条。
  - `DebugxRuntimeConsoleTests` 里搜索与设置弹层的几条跟着改。
  - 竖屏、横屏、桌面三种尺寸截图；真打包（Mono 与 IL2CPP）运行，比较包体大小。
  - 真机与 P3 验收清单的 8 步一起，由用户做。
- **开发时定**：游戏内要不要中文。先查真机的默认字体能不能显示中文；不能就保持英文，不往包里加字体。

### P4-7 设置页

- **现状**：
  - 字段名直接用代码里的名字，中文系统上也是英文，长的还显示不全（`LogThisKeyMemberOnly D`）。
  - 成员是一张张竖排的卡片，每张 7 行，十个成员要翻好几屏；收起后看不到颜色与开关，也不能排序。
  - 三个重置（`Reset to Default`、`Reset Members Part Config`、`Reset Default Members`）看名字分不清各管什么；红、绿、黄的大按钮与 Unity 自己的设置页差别很大。
  - 没开自动保存时，改完页面底部的规则，要滚回顶部才能点 `Save Asset`；成员越多，滚得越远。
  - 成员规则一点 `+`，还没填内容就整行标红，并出现警告。
  - Preferences 的成员列表，`Members Enable` 标题重复两次，级别与开关两列没有列标题。
  - 2022.3 里说明文字没到框边就换行，Unity 6 正常。
  - 两个页面有 9 个同名的选项，编辑器里生效的是 Preferences 的。页面上只有一段文字说明，看不出自己改过哪几个。
  - “只打印这个 Key”要手填数字，不能选成员。
  - 没有登记搜索关键词，在设置窗口里搜 member 之类的词找不到这一页。
  - `Adapt Color By Editor Skin` 改的是所有人共用的项目设置，用两种皮肤的人会互相覆盖（P4-1 发现）。
  - Preferences 的 `Reset to Default` 回到插件内置的值，不是项目的值（P4-1 发现）。
- **前置**：P4-2、P4-3。
- **改法**（样子照设计书第 10 节）：
  - **继续用 IMGUI**：现有的撤销、Key 检查、只读处理都能沿用，规则表也已经是 `ReorderableList`。
  - **成员表**：预设成员逐行画在前面，自定义成员用 `ReorderableList` 拖动排序；选中的一行在表格下面编辑。搜索时不能拖动。
  - **标题栏**：自动保存、保存、重置放在 `SettingsProvider.titleBarGuiHandler` 里，不随内容滚动。
  - **菜单**：三个重置与三个少用的操作各并成一个，确认框照旧。
  - **Preferences**：成员表与 9 个选项都和项目的值比较，不同的标出来，能单独还原或全部还原。比较时读资源里的值，不能读 `DebugxProjectSettings.Instance`，它在编辑器里已经换成了用户的值。“还原”写进与项目相同的值；成员开关与级别则删掉用户的记录，回到跟随项目，与现在的 `Reset` 一致。
  - **只打印一个成员**：下拉选成员，第一项是“不限”；存着的 Key 找不到成员时显示“已删除 (7)”，不改掉它。
  - 成员规则填过内容后才检查；登记搜索关键词（中英文名称与代码里的名字）；HelpBox 去掉手写的换行。
- **约束**：撤销、重复 Key 检查、改 Key 时规则跟着走、删除成员前的确认、只读文件的处理都要保留；改名称或 Key 会重新生成 `DebugxLogger` 并触发编译，只在输入完成后提交一次。`DebugxLogger` 里撞名的方法按成员顺序加 `_2`，排序会让它们互换，所以名称会撞的成员在排序前要提示。
- **文件**：`DebugxProjectSettingsProvider.cs`（成员部分分到新文件）、`DebugxPreferencesProvider.cs`、`GUILayoutEx.cs`、`GUIStyleEx.cs`、`DebugxProjectSettingsAssetIns.cs`；CHANGELOG 与三语 README 的配置一章。`FadeArea`、`GUIStyleEx` 等公开的留着。
- **测试**：
  - 自动：新增、改名、改 Key、排序、删除、撤销后，核对资源与生成的代码；规则跟着 Key 走（`MemberRuleTests` 已有的不能坏）；撞名成员排序；与项目比较、单独还原、全部还原；3.0.0 的设置资源打开后值都不变。
  - 手动：3 个与 12 个成员，两种语言、两种皮肤、两个 Unity 版本各看一遍；下拉与拖动用真鼠标试；设置窗口里搜 member、成员能找到。
- **开发时定**：成员表的最窄宽度，设置窗口很窄时先缩名称列。

### P4-R P4 收尾审查与折叠

- 四处界面对照设计书逐项核对，名称、配色、控件的状态一致；P4-1 记下的常见操作重做一遍，比较步数。
- 从 3.0.0 升级后，项目设置、个人偏好、留存日志都在；公开接口只有新增；十万条日志的耗时与 P3 比较；真打包（Mono 与 IL2CPP）并运行。
- 三语 README 按新界面改写，重截全部界面截图（代替 P3 验收清单第七节的 8 张）。
- 写 P4 验收清单：P4 的步骤、P2 与 P3 清单里界面变了的步骤，以及真机的 8 步。
- 整理“遗留与新需求”，查各项归档齐全。用户确认后折叠。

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
| 2026-12-23 | P3 按重新审查的建议定稿：新增 P3-10、P3-11 并排在最前，P3-5 提前到 P3-3 之前。P2 还没验收就接着做 P3，仍是无人值守、每项提交一次、不推送 | 用户，同意 AI 的建议 |
| 2026-12-23 | 取消 P3-7（日志限流）：日志文件有了大小上限、Console 会显示丢弃数之后，主要的坏处已经没有了；它会丢日志，还要改 DLL | 用户，同意 AI 的建议 |
| 2026-12-23 | 取消 P3-9（`Resources/Debugx` 不进正式包）：只省约 630 KB，却要在构建时改用户的 PlayerSettings，构建中断就会把改动留在用户的工程里。README 写了手动删除的办法 | 用户，同意 AI 的建议 |
| 2026-12-23 | P4 的五个方案选定：重排工具栏（1A）、选项放下拉窗（2A）、日志行用彩色标签（3A）、成员配置用表格（4A）、游戏内 Console 和编辑器一个样子（5A）。其余小事由 AI 按推荐定，写在[设计书](Debugx界面设计书.md) | 用户 |
| 2026-12-23 | 新增 P4：对现有的四处界面与使用体验做整体优化。遗留里的“单击编译消息时高亮脚本文件”“手机上还原后的面板太小”并入 P4-5、P4-6 | 用户；分项由 AI 拟，用户同意 |

### 遗留与新需求

P3-R 整理的，做不做由用户定；只在有人遇到时才值得做的，留在 [P3-R 归档](开发记录/P3-R/Debugx-P3-R-归档.md)里。

- **在 Linux 上跑通 CI**（P3-8）：工作流只做过静态检查。用户存好 GitHub Secrets 并推送后跑一次，按结果调整。

### 待确认

- **发布顺序**：计划按“P4 做完，与 P2、P3 一起发 3.1.0”写，这样真机的 8 步与 README 截图只做一次。也可以先发 3.1.0、P4 留到 3.2.0，代价是这两样各做两次，用户也要适应两次界面变化。
- **P2、P3 验收**：编辑器里的步骤已经代测，结果在 [P2 验收清单](开发记录/P2-验收清单.md)与 [P3 验收清单](开发记录/P3-验收清单.md)开头，等用户看过后打勾。还要用户亲自看的：P3 清单第四节新增的公开接口（发布后收不回）、两份清单里 AI 按推荐定下的、真机的 8 步。
- **3.0.0 还没实测的**：[手动验证清单](开发记录/手动验证清单.md)第 26 项（移动端切到后台时写盘，要真机，与 P3 验收清单第 17 步一起测）；导出的 `.unitypackage` 没有在新工程里试装。第 27 项（装在只读目录的 Windows 包）已在 P2-R 里实测通过。

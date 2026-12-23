# Debugx P2-2 写日志文件失败的报告进不了 Debugx Console · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P2 功能优化）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Bugfix】【dll】 P2-2 写日志文件失败的报告能进 Debugx Console”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；`DebugxLog.dll` 2.5.0.0

## 计划（原文）

- **现状**：P1-7 测试发现的原有问题（用户定挪到 P2，2026-12-12）。写入失败多半发生在日志回调里（如磁盘写满），回调里打的报告不会传给托管的订阅者，两个 Debugx Console 都看不到，只在原生 Console 与 Editor.log、Player.log 里。
- **改法**：把报告推迟到回调之外再发。推荐在 `RecordStart`（主线程）记下 `SynchronizationContext.Current`，`LogCallBack` 里失败时用它 `Post` 报告，下一帧在主线程打出，**不用给 DLL 加公开入口**；拿不到时照旧直接报告。`Flush` 与 `RecordOver` 本来就在回调之外，不改。
- **不可取**：“在回调里报告时不记为已报告”会让每次失败都再报一次，退回审查第 6 条修过的问题。
- **文件**：`LogOutput.cs`（DLL）。DLL 版本在这一项升到 2.5.0.0，P2-3、P2-4 的 DLL 改动追加到同一版本的更新日志。
- **测试**：`LogOutputTests` 补“回调里失败，下一帧能被 `logMessageReceivedThreaded` 订阅者收到，且只有一条”。推荐做法还没试过，先写这条测试；不成立再退回加公开入口。

## 实际做法

采用计划推荐的 `SynchronizationContext.Post`，实测成立，没有给 DLL 加公开入口。

- `RecordStart` 记下 `SynchronizationContext.Current`，并清掉上一次留下的、还没发出的报告。
- `LogCallBack` 里写入失败时，在锁内把报告存进 `_pendingWriteError`，出锁后 `Post`；主线程下一帧取走并打出。后台线程的失败也走这条路，报告在主线程打出。
- “等待中的报告”只有一份，谁先取走谁打印，取走即清空，所以推迟的那次、`RecordOver`、`Flush` 三者合计只打印一次。
- 拿不到上下文时照旧在回调里直接报告（只进原生 Console 与 Player.log）。

与计划的出入：

- 计划写“`Flush` 与 `RecordOver` 不改”，实际各加了一行，立即补发还在等下一帧的报告。`RecordOver`：程序可能就此退出。`Flush`：移动端切到后台时由 `DebugxManager` 调用，之后可能被直接杀掉。

自己定的：

- 没有执行 `RecordOver` 就再次 `RecordStart` 时，上一次没发出的报告直接丢弃，不带进新的录制。正常流程里 `RecordOver` 会先把它发出去。
- 测试等待推迟的报告时，往同一个上下文排一个哨兵并等它执行，不数帧数：编辑模式的批处理里，上下文约 35 ~ 50 ms 才执行一次，其间 `yield return null` 会转一千多次，只等 3 帧等不到。

文件：`DebugxDll~/Debugx/LogOutput.cs`、`Debugx.cs`（版本号与更新日志）、`Properties/AssemblyInfo.cs`；`Assets/Plugins/Debugx/Runtime/DebugxLog.dll`；`Assets/Tests/Editor/LogOutputTests.cs`；`Assets/Plugins/Debugx/CHANGELOG.md`。`DebugxLog.xml` 重建后内容没变（没有改公开成员的注释）。三语 README 没有写到这个行为，不改。

重建 DLL 用 `C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe`，加 `-t:Rebuild -p:Configuration=Release`。改代码之前用它重建现有源码，与仓库里的 2.4.0.3 逐字节一致；2022 与 2019 版编出来的 DLL 不一致。

## 测试结果

2026-12-23，本机。

新增 5 个测试方法、6 条用例：下一帧报告且只有一条；4 个后台线程各写 20 条，只报一次且在主线程；下一帧之前 `RecordOver` ／ `Flush` 立即补发且不重复；同一帧内两次录制各报一次；重新录制时不沿用旧的上下文与没发出的报告。

改代码之前，在 2.4.0.3 的 DLL 上跑：两个版本都是原有 68 条通过、新的 6 条全部失败，说明测试抓得到这个问题。改完后：

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （22 秒）
         日志：F:\dbxv\2022.3.62f3\logs\compile-debugx.log
  [通过] EditMode  通过 74 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 5 / 失败 0 / 跳过 0 / 无结论 0  （12 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （19 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （17 秒）
         日志：F:\dbxv\6000.3.28f1\logs\compile-debugx.log
  [通过] EditMode  通过 74 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 5 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 49 秒）
```

在用户的 2022.3 编辑器里实测（Editor Console 与游戏内 Console 都开着，临时打开日志文件输出，用反射关掉写入流底层的文件来模拟写入失败）：

| 情形 | 结果 |
|---|---|
| Play 中连打 2 条错误，之后再打 1 条 | 报告在失败后的下一帧打出；Editor Console、游戏内 Console、原生 Console 里各 1 条 |
| 编辑器暂停时失败 | 暂停期间不打出；直接停止 Play 时由 `RecordOver` 补发 1 条 |
| 关闭域重载，第一次 Play 里失败后立即停止 | 只报 1 次，停止后没有残留 |
| 接着第二次 Play | 没有上一次的报告；再失败时两个 Debugx Console 各 1 条 |

`BeforeSceneLoad` 时取到的是 `UnitySynchronizationContext`。测完已还原设置，删掉了产生的日志文件。

**验收**：用户 2026-12-23 确认通过。这一项靠自动测试，[P2 验收清单](../P2-验收清单.md)里没有单独的步骤。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是；另给 `Flush` 与 `RecordOver` 加了补发（见“实际做法”） |
| 会改的文件与实际一致 | 一致 |
| 测试通过 | 见“测试结果” |
| 线程安全 | `_pendingWriteError`、`_mainContext`、`_writeFailureReported` 只在 `_locker` 内读写；`Post` 与打印都在锁外 |
| 不重复报 | 每次录制只有第一次失败产生报告，且只能被取走一次 |
| 不漏报 | 正常退出、停止录制、切后台都会补发；漏报的情形见“已知限制” |
| 不死循环 | 报告打出后会再进 `LogCallBack` 并再次写失败，但 `FirstWriteError` 返回 null，不再报告 |
| 回滚可行 | 还原本项提交，连同 `DebugxLog.dll` |

## 已知限制

- 失败后、下一帧之前进程崩溃或被强杀，报告会丢（以前是当场写进 Player.log）。
- 编辑器暂停时（包括 Error Pause 触发的暂停）报告不会打出，继续运行或停止 Play 后才出现。
- 在 `logMessageReceived` 的订阅者里调用 `LogOutput.Flush()`，报告仍会在回调里打出，两个 Debugx Console 看不到。插件自己不这样调用。
- 没有上下文时直接报告的分支没有实测；真机与打包版没有实测。

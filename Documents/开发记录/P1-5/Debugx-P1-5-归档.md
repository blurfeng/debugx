# Debugx P1-5 修审查第 15–20 条 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P1 审查修复与验证）
- 需求单号：无
- 档位：〔Max〕
- 分支 / 提交：`dev`；`3dfa99f`“【Bugfix】【dll】【Console】 修复审查报告第 15–20 条（DLL 2.4.0.3，含破坏性变更）”
- 完成日期：2026-12-12
- 上线状态：已随 3.0.0 发布（2026-12-13）

## 计划（原文）

EditMode ／ PlayMode 测试、原生镜像的开销、双通道配对、包体（破坏性）、两个 Console 的列表代码合并、热路径；五个子会话按文件分工并行。提交 `3dfa99f`。

## 实际做法

- 第 15 条：新增 `Assets/Tests/`（不随包发布），manifest 显式加入 `com.unity.test-framework` 1.1.33。
- 第 16 条：Clear 改为重新注入已镜像的编译消息，不再整库重读；逐行读取先只取 mode，扫描间隔随耗时自适应。
- 第 17 条：从最新的待配对元数据往旧找，Unity 收到的文本完整包含其 `FinalText` 即配对。
- 第 18 条（破坏性）：两个 Console 的 asmdef 加 `defineConstraints`，不定义 `DEBUG_X` 的包里不再带 Console 代码；三张灰色图标移到 `Editor/Resources/Debugx`。
- 第 19 条：两个 Console 重复的列表逻辑下沉到 `ConsoleListUtil` ／ `ListSelectionKeeper`，`RowIdentity` 改返回 `RowKey` 结构体。
- 第 20 条：`DebugxRawLog` 新增 `MessageText`；`StripRichText` 对不含 `<` 的文本跳过正则。

## 测试结果

- 自动测试：Unity 2022.3.62f3 临时工程编译零错误零警告；EditMode 44 个、PlayMode 2 个全过；不定义 `DEBUG_X`，以及 6000.3.28f1 下定义与不定义 `DEBUG_X`，编译都零错误。
- 手动实测：[手动验证清单](../手动验证清单.md)第 7、10、11、18、20 项通过（[P1-9](../P1-9/Debugx-P1-9-归档.md)）。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是，用户已确认 |
| 会改的文件与实际一致 | 原计划没有列文件；实际改动见上面的提交 |
| 测试通过 | 见“测试结果” |
| 代码审查 | 由 [P1-7](../P1-7/Debugx-P1-7-归档.md) 独立审查 |
| 回滚可行 | 未记录 |

## 已知限制

第 17 条的包含匹配可能误配：外部日志恰好完整包含一条还没配对的 Debugx 文本时，会被认成那条 Debugx 日志；没配对的只会来自被 `filterLogType` 滤掉或被自定义 `logHandler` 吞掉的日志，概率很低。原列为 P2-16，用户定不做（2026-12-23），碰到再改；第 18 条后 `Resources/Debugx` 仍有约 630 KB 进包，已列为 P3-9（原 P2-13）

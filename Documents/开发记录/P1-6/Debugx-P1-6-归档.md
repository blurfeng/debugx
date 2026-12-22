# Debugx P1-6 修审查附录 A1–A13 与第 3 条附带的建议 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P1 审查修复与验证）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；`025daf8`“【Bugfix】【dll】【Console】【Docs】 修复审查报告附录 A1–A13 与复审发现的问题（DLL 2.4.0.3，含破坏性变更）”
- 完成日期：2026-12-12
- 上线状态：已随 3.0.0 发布（2026-12-13）

## 计划（原文）

附录各条按用户的选择修完（A3 未选中时复制最多 200 行、A9 只改文档、A10 删 Awake 提示、A11 ／ A13 删 `ActionHandler` 与几个未用的 API，破坏性）；第 3 条的建议定为非 Debugx 的 Error、Exception、Assert 默认写入日志文件（用户定，2026-12-12）。经第 7 项审查与测试，没有修错或修漏的条目。与本计划书同一次提交。

## 实际做法

- A1：改用 `FindAnyObjectByType`。A2：安装目录不可写时日志写到 `persistentDataPath`。A4：搜索也匹配成员的 header。
- A5：游戏内 Console 停用再启用后，搜索框、选中与贴底状态不再错乱。A6：不在 Add Component 菜单里显示，手动添加的实例自行停用并警告。A7：Preferences 的成员列表显示默认开关。
- A10：两条日志文件路径的提示受 `Debugx.enableLog` 控制。
- A11 ／ A13 删掉的公开 API：`ActionHandler`（`OnApplyTo`、`OnAutoSaveChange` 改为 C# 事件）、`DebugxLogStore.IsRunning`、`DebugxLogCollector.IsRunning`、`LogStatistics.Total`、`LogFilter.SearchRegexError`、`DebugxLogEntry.FrameCount` 与 `LogSignatureShown`。
- 第 3 条的建议落地后，`recordAllNonDebugxLogs` 只决定其余的非 Debugx 日志与警告。

## 测试结果

- 自动测试：见 [P1-7](../P1-7/Debugx-P1-7-归档.md) 与 [P1-8](../P1-8/Debugx-P1-8-归档.md)。
- 手动实测：[手动验证清单](../手动验证清单.md)第 9、13、14、15、23、25 项通过；第 27 项（只读目录的 Windows 包）需要打包，未做（[P1-9](../P1-9/Debugx-P1-9-归档.md)）。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是，用户已确认 |
| 会改的文件与实际一致 | 原计划没有列文件；实际改动见上面的提交 |
| 测试通过 | 见“测试结果” |
| 代码审查 | 由 [P1-7](../P1-7/Debugx-P1-7-归档.md) 独立审查 |
| 回滚可行 | 未记录 |

## 已知限制

无记录

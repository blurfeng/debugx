# Debugx P1-9a 修代验发现的旧偏好不迁移 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P1 审查修复与验证）
- 需求单号：无
- 档位：〔Medium〕
- 分支 / 提交：`dev`；`7b9b636`“【Bugfix】【Docs】 P1-9 手动验证完成；修复旧版个人设置不迁移（P1-9a）”
- 完成日期：2026-12-12
- 上线状态：已随 3.0.0 发布（2026-12-13）

## 计划（原文）

代验清单第 17 项时发现，2.5.0 之前存在编辑器 PlayerPrefs 里的个人设置只读不迁移，游戏调用 `PlayerPrefs.DeleteAll()` 仍会清掉（本工程的“启用游戏内 Console”因此被关掉）。改为第一次读取时复制进 EditorPrefs，重置设置时两处一起删（`DebugxStaticData`），过时的注释与 Editor 面板提示一并改正，CHANGELOG 记在 `[Unreleased]` 的 Fixed。

## 实际做法

`DebugxStaticDataTests` 补 2 个用例，用户编辑器里 EditMode 66 个全过；PlayMode 4 个通过，`Bootstrap_SwitchedOff_ReleasesEarlyCapture` 因本机开着游戏内 Console 判为 Inconclusive（环境原因，第 7、8 项在临时工程里已跑过）。与本计划书同一次提交。

## 测试结果

- 自动测试：EditMode 66 个全过；PlayMode 4 个通过、1 个 Inconclusive（原因见“实际做法”）。
- 手动实测：未记录

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是，用户已确认 |
| 会改的文件与实际一致 | 原计划没有列文件；实际改动见上面的提交 |
| 测试通过 | 见“测试结果” |
| 代码审查 | 由 [P1-9b](../P1-9b/Debugx-P1-9b-归档.md) 审查 |
| 回滚可行 | 未记录 |

## 已知限制

无记录

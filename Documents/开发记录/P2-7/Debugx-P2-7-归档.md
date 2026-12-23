# Debugx P2-7 Editor Console 补齐小功能 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P2 功能优化）
- 需求单号：无
- 档位：〔Medium〕
- 分支 / 提交：`dev`；“【Console】 P2-7 Editor Console 补齐日志目录、成员条数、网络标签过滤、丢弃数、分栏高度”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

> 本归档写的是这一项提交时的样子；之后的修改见 [P2-R](../P2-R/Debugx-P2-R-归档.md)。

## 计划（原文）

- **日志文件入口**：打开 Debugx 日志所在的文件夹。`LogOutput.DirectoryPath` 要进过 Play 才有值，编辑器里的路径算法现在写在 `DebugxManager.StartLogging` 里，抽出来共用。
- **Members 菜单显示各成员条数**：用现成的 `LogStatistics.CountForMember`，与游戏内一致。
- **网络标签过滤**：用现成的 `LogFilterCriteria.NetTagMode`，照游戏内的循环按钮做，并持久化。
- **显示“已丢弃 N 条”**：`LogRingBuffer.DroppedCount`（缓冲淘汰）加 `DebugxLogStore.DroppedByBackpressure`（队列满）。两者在 Clear 后都不归零，界面上从上次 Clear 起算。
- **分栏高度跨重载保留**：给 `TwoPaneSplitView` 设 `viewDataKey`。
- **文件**：`DebugxConsoleWindow.cs`、`.Controls.cs`、`DebugxManager.cs`。
- **测试**：都是界面，手动逐项验证；窗口变窄时工具栏的收起规则也要看。

## 实际做法

- **日志文件夹**：Editor 面板加“打开日志文件夹”按钮，tooltip 是路径。目录还不存在时先建好再打开。路径算法抽成 `DebugxManager.EditorLogDirectory`，`StartLogging` 与按钮共用。
- **成员条数**：菜单项写成 `[key] 签名 (N)`，`Admin`、`未注册`、`未分类` 也有。
- **网络标签**：成员按钮右边的循环按钮，英文 `Net: All / S / C`（与游戏内一致），中文 `网络:全部 / 服务端 / 客户端`，存在 `Debugx.Console.NetTagMode`。与成员按钮一起收起。
- **已丢弃 N 条**：列表上方一行小字，N 为 0 时不显示；只在数字变化时拼字符串。
  - 文字不写“更早的日志”：队列满时丢的是新来的，说明放在 tooltip 里。
  - N 随留存的日志一起跨域重载、关窗保留（`PersistPayload.dropped`），否则不清空的重载会把它归零。
- **分栏高度**：`TwoPaneSplitView.viewDataKey`。列表加了 60 的最小高度（`DebugxConsoleStyle.ListMinHeight`），保存的高度比窗口高时不会把列表挤没。

![](editor-dropped.png)

工具栏从宽到窄（上 5 行英文、下 5 行中文，宽度 800 / 480 / 420 / 360 / 280）：

![](editor-toolbar-widths.png)

新增的公开接口（原有的都没动）：

- `DebugxManager.EditorLogDirectory`（只在编辑器下编译）。
- `DebugxConsoleStyle.NetWidth`、`DebugxConsoleStyle.ListMinHeight`。

与计划的出入：

- 计划写的文件之外，还改了 `DebugxConsoleStyle.cs`、`DebugxConsoleWindow.Persistence.cs`。
- 多了网络按钮的宽度后，搜索框收起得更早：英文约 564 以下（原约 508），中文约 504 以下（原约 432），所以默认最小宽度 480 时中文界面也看不到搜索框了。要保住它，中文按钮得缩到放不下“服务端”，没有这样做。

文件：`DebugxConsoleWindow.cs`、`.Controls.cs`、`.Persistence.cs`、`DebugxConsoleStyle.cs`、`DebugxManager.cs`；`Assets/Tests/Editor/ConsoleSmallFeaturesTests.cs`（新增）、`Assets/Tests/PlayMode/DebugxManagerTests.cs`；`Assets/Plugins/Debugx/CHANGELOG.md`；三语 README。

## 测试结果

2026-12-23，本机。新增 EditMode 4 条（网络按钮循环、过滤与重开保留；成员条数；丢弃数从清空起算、随日志保留；日志目录）、PlayMode 1 条（管理器写日志的目录与按钮打开的是同一个）。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （20 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （20 秒）
         日志：F:\dbxv\2022.3.62f3\logs\compile-debugx.log
  [通过] EditMode  通过 136 / 失败 0 / 跳过 0 / 无结论 0  （17 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 8 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （16 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （16 秒）
         日志：F:\dbxv\6000.3.28f1\logs\compile-debugx.log
  [通过] EditMode  通过 136 / 失败 0 / 跳过 0 / 无结论 0  （12 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 8 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 52 秒）
```

在用户的 2022.3 编辑器里实测（另开的浮动窗口，菜单与按钮由脚本触发，分隔线用合成的鼠标事件拖动）：

| 情形 | 结果 |
|---|---|
| 打开日志文件夹 | 调用一次没有报错；进 Play 后 `LogOutput.DirectoryPath` 与按钮的目录相同 |
| 成员条数 | 中英文都正确，含三个伪成员 |
| 网络按钮 | 全部 17 行、Server 2 行、Client 1 行 |
| 已丢弃 | 缓冲容量调到 8 后显示 9，中英文都对 |
| 分栏 | 拖到 348 后关窗再开仍是 348；域重载后保留（用 148 验证）；窗口压到 200 高时列表保住 60，之后重开恢复 348 |
| 变窄 | 见上图；计数按钮一直完整 |

测完已把语言、网络过滤、分栏高度（保存值改回 140）还原，关掉测试窗口，清空了停靠的 Console。缓冲容量的偏好没有改过。停靠着的那个窗口在下次重载或重开前详情高度是 148。

**验收**：[P2 验收清单](../P2-验收清单.md)第 3 ~ 5 步通过，由 AI 用真的鼠标键盘操作；用户 2026-12-23 确认通过。第 5 步发现的“展开再收起 Editor 面板后详情被压扁”放到 P4-4 修。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是 |
| 会改的文件与实际一致 | 多出两个，见“与计划的出入” |
| 测试通过 | 见“测试结果” |
| 公开接口 | 只有新增 |
| 高频路径的分配 | 丢弃数只在变化时分配 |
| 回滚可行 | 还原本项提交 |

## 已知限制

- 域重载只留最新 2000 条（原有行为），超出的部分不计入“已丢弃”。
- 同一次打开里窗口变矮、分栏被压小后，再拉高不会自动弹回原高度，重开窗口才恢复（Unity 自带行为）。
- `viewDataKey` 按窗口类型保存，同时开两个本窗口时共用一个高度。
- Unity 6 的界面没有实测，只跑了自动测试；分栏高度没有自动测试。

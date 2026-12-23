# Debugx P2-6 搜索选项：正则、区分大小写、搜索堆栈 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P2 功能优化）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Console】 P2-6 搜索支持正则、区分大小写、搜索堆栈”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

> 本归档写的是这一项提交时的样子；之后的修改见 [P2-R](../P2-R/Debugx-P2-R-归档.md)。

## 计划（原文）

- **现状**：`LogFilter` 已支持三个选项，但不只差界面：`ConsoleListUtil.FindHits` 遇到正则直接返回 null，**正则搜索没有命中高亮**；正则写错时悄悄退回普通搜索，没有提示；正则也没有超时，写得不好的表达式会卡住编辑器或游戏。
- **改法**：
  - Editor 搜索框加下拉菜单，游戏内搜索行加紧凑的开关；选项与其他工具栏状态一样持久化。
  - 正则写错或超时时搜索框变色并提示，仍按普通文本搜索。`LogFilter` 重新给出错误状态（附录 A11 删掉的 `SearchRegexError`）。
  - `FindHits` 支持正则：命中长度不再固定等于搜索词长度，返回值要带上每处的长度，两个 Console 的高亮跟着改。
- **文件**：`LogFilter.cs`、`ConsoleListUtil.cs`；`DebugxConsoleWindow.cs`；`DebugxRuntimeConsole.View.cs`、`.Persistence.cs`。
- **测试**：`LogFilterTests`、`ConsoleListUtilTests` 补正则命中、长度为零的命中（如 `a*`）、写错、超时；手动看两个 Console 的开关、高亮与提示。

## 实际做法

- **Editor**：搜索框换成 `ToolbarPopupSearchField`，点放大镜出菜单，三个选项打勾开关。tooltip 写明已开启的选项。菜单与 tooltip 随界面语言切换。
- **游戏内**：搜索行右侧加 `.*`、`Aa`、`Stack` 三个按钮，关闭时变暗，与计数按钮一致。
- **持久化**：两边各自的偏好里加 `SearchRegex`、`SearchMatchCase`、`SearchStack`，搜索文字仍不保存。
- **正则写错或太慢**：搜索文字变红，按普通文本搜索。原因在 Editor 的 tooltip 里；游戏内没有 tooltip，直接显示在搜索行下方。
- **时限**：
  - 单次匹配最多 0.2 秒，用 .NET 自带的匹配超时。
  - 累计最多 1 秒，过滤与高亮合计。不在匹配的时间按四分之一抵扣，日志一直进来时，正则最多占用约两成时间。
  - 任一超出就放弃这个正则，直到搜索文字或选项改变。改其他过滤条件、来新日志都不会再试。
- **超时后一致**：重建途中放弃正则时，整个列表按普通文本从头重算；同一条日志匹配到一半也整条重算。高亮时才发现太慢的，下一帧重新过滤，列表上翻时也一样。
- **每条日志只匹配一次**：条目记住本次搜索的结果，刷新时只匹配新日志。没有这一步的话，一个整体要 0.9 秒的正则不会超限，但日志不断进来时每次刷新都要卡 0.9 秒。
- **高亮**：沿用过滤器里同一个正则对象，每处命中带各自的长度。长度为零的命中不高亮，相连的命中合成一段（搜 `.` 时整行是一段，不是每个字一段）。
- **不区分大小写**：加了 `CultureInvariant`，土耳其语区域下与普通搜索结果一致。

正则命中高亮，与太慢时的样子（Editor）：

![](editor-regex-highlight.png)

![](editor-slow-regex.png)

游戏内，面板宽 330：

![](runtime-regex-highlight-330px.png)

![](runtime-slow-regex.png)

新增的公开接口（原有的都没动）：

- 枚举 `SearchError`：`None`、`InvalidRegex`、`RegexTooSlow`。
- `LogFilter.SearchError`、`LogFilter.InvalidRegexMessage`。
- `ConsoleListUtil.FindHits(string, LogFilter, List<int> hitStarts, List<int> hitLengths, List<int> richIndex = null)`。
- `DebugxConsoleStyle.SearchErrorColor`。

与计划的出入：

- Editor 列表原来会测量一行里全部命中的位置，包括窗口外的。正则容易一行几百处命中，实测 60 条长日志搜 `\w` 重绘一次 315 毫秒，改成画到哪测到哪后 29 毫秒。普通搜索也受益。
- 计划写的文件之外，还改了 `DebugxLogStore.cs`（从头重算）、`DebugxLogEntry.cs`（记住结果，两个内部字段）、`DebugxRuntimeConsole.cs`、`DebugxConsoleWindow.Controls.cs`、`DebugxConsoleStyle.cs`。

自己定的：

- 累计 1 秒的依据：缓冲默认 5 万条，在本机上 `(foo|bar)baz` 搜一条 1.5 KB 的堆栈约 0.036 毫秒，1 秒约够 2.8 万条。再放宽的话，每敲一个字都可能卡更久。
- 没用 `RegexOptions.Compiled`：实测在 Unity 的 Mono 下没有变快，IL2CPP 下也不生效。
- 正则写错的原因直接用 .NET 给的英文，中文界面里也是英文。

文件：上述几个，加上 `LogFilter.cs`、`ConsoleListUtil.cs`、`DebugxConsoleWindow.cs`、`DebugxRuntimeConsole.View.cs`、`.Persistence.cs`；`Assets/Tests/Editor/LogFilterTests.cs`、`ConsoleListUtilTests.cs`、`ConsoleSearchOptionsTests.cs`（新增）、`Assets/Tests/PlayMode/DebugxRuntimeConsoleTests.cs`；`Assets/Plugins/Debugx/CHANGELOG.md`；三语 README。

## 测试结果

2026-12-23，本机。新增 EditMode 14 条、PlayMode 1 条：三个选项；土耳其语区域；写错与改正；太慢时整个列表改按普通文本、之后 200 次刷新不再重试；同一条匹配到一半放弃；很多条都差一点超时；刷新不重复匹配旧日志；只有高亮慢；命中长度、零长度、相连合并；Editor 搜索框的打字与重开后保留选项、提示的出现与消失、切换语言；游戏内的标记与提示。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\2022.3.62f3\logs\compile-debugx.log
  [通过] EditMode  通过 132 / 失败 0 / 跳过 0 / 无结论 0  （17 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 7 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （17 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （17 秒）
         日志：F:\dbxv\6000.3.28f1\logs\compile-debugx.log
  [通过] EditMode  通过 132 / 失败 0 / 跳过 0 / 无结论 0  （13 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 7 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 54 秒）
```

在仓库外的副本里故意改坏代码（2022.3），对应的测试都失败，说明抓得到：不从头重算、同一条不重算、去掉累计上限、改其他过滤条件时重试、不记住结果、高亮放弃后不刷新列表、去掉 `CultureInvariant`、打字时清掉选项。

在用户的 2022.3 编辑器里实测：

| 情形 | Editor | 游戏内 |
|---|---|---|
| 三个选项各自开关 | 结果正确 | 结果正确 |
| 写错的正则 `boss(` | 变红，tooltip 写明原因，改对后恢复 | 变红，下方显示原因，改对后消失 |
| 60 个 a 加 `!`，搜 `^(a+)+$` | 0.195 秒后改按普通文本 | 0.191 秒后改按普通文本 |
| 之后再来 300 条同类日志 | 连同打日志共 0.07 秒，没有重试 | 没单独测 |
| 过滤快、高亮慢的 `x\|(a+)+$`，列表上翻 | 下一帧变红，列表改按普通文本 | 同左 |
| 选项保留 | 域重载后、关窗再开后都在 | 停用再启用后都在 |
| 变窄 | 480 时搜索框 132 宽；430 起收起；300 起收起成员按钮；计数一直完整 | 330 时搜索行放得下，输入框 157 宽 |
| 切换中文 | 菜单与提示都变 | 只有英文 |

关窗再开与变窄用的是另开的一个浮动窗口，没有动停靠着的那个。菜单项、按钮和打字由脚本触发，没有用鼠标键盘操作。测完已把两个 Console 的选项、语言与缓冲容量还原，搜索框与列表已清空。

**验收**：[P2 验收清单](../P2-验收清单.md)第 2、7 步通过，由 AI 用真的鼠标键盘操作；用户 2026-12-23 确认通过。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是 |
| 会改的文件与实际一致 | 多出几个，见“与计划的出入” |
| 测试通过 | 见“测试结果” |
| 还能卡住的路径 | 匹配与高亮都计入同一个上限；剩下的见“已知限制” |
| 公开接口 | 只有新增。旧的 `FindHits`、`DebugxRuntimeConsole.Apply` 签名与行为不变，遇到正则仍不返回命中 |
| 高频路径的分配 | 普通搜索没有新增；正则高亮每处命中由 .NET 分配一个对象 |
| 回滚可行 | 还原本项提交 |

## 已知限制

- 过滤匹配的是原始消息、签名、header，高亮是在行里显示的文本上找。行首多了 `[Debugx]`、`[Sig: …]`，所以 `^Boss` 能过滤出 Debugx 日志，但行里不高亮；只在堆栈里命中的也不高亮。
- 超长的单条日志会让普通的正则也算太慢，例如一条 10 万字、没有空格的日志遇上 `\w+\s`。缓冲接近装满、又开着搜索堆栈时，带 `|` 的正则也可能超过 1 秒。都会提示并改按普通文本搜索。
- .NET 每走一千步才检查一次超时。100 万字的单条日志遇上 `(?>a*)b`，实测 0.93 秒才停。
- 在调试器里停在匹配途中，恢复后会被当成太慢；改一下搜索文字即可。
- Editor 的出错原因只在 tooltip 里，要把鼠标停在搜索框上才看得到。
- 真机与打包版没有实测；没有在 Unity 6 的界面里看过，只跑了自动测试。
- Editor Console 的行里有粗体（`<b>`）时，后面的高亮块会偏几个像素（截图 `editor-regex-highlight.png` 第一行）。原有问题：命中位置按去掉标签的文本测量，粗体字更宽。

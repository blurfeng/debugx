# Debugx P3-4 每行显示多行、显示帧号 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Console】 P3-4 每行显示多行、显示帧号”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

## 计划（原文）

- **多行**：Editor 面板的 View 里加“每行行数”，1 ~ 5，默认 1。多于一行时保留消息里的换行，显示前几行，不自动折行。列表行高固定，行文字是自绘的，截断、搜索高亮与徽标都按单行写，要一起改。
- **帧号**：View 里加“显示帧号”，默认关，显示在时间后面。`DebugxLogEntry` 加回 `FrameCount`（附录 A11 删掉的）。
  - `Time.frameCount` 只能在主线程读，在 MonoBehaviour 的构造函数与字段初始化器里读也会抛异常（P2-R 修过日志文件里的同一个问题）。取不到的、后台线程的、镜像来的条目都显示 `-`，与日志文件的写法一致。
  - 加字段照 P2-4 的 `ContextId` 做：条目、留存的日志、旧存档读回时的默认值都要顾到；构造函数用新增重载，不改原有签名。
- **文件**：`DebugxLogEntry.cs`、`DebugxLogCollector.cs`、`ConsoleListUtil.cs`；`DebugxConsoleWindow*.cs`；三语 README。
- **测试**：自动测多行文本与命中位置、帧号的取得与留存；在编辑器里看 1、3、5 行的显示并截图。

## 实际做法

只改了 Editor Console，游戏内 Console 不变。

**每行行数**

- Editor 面板的 View 里加“每行行数”滑块（带输入框），1 ~ 5，默认 1，存在 `Debugx.Console.RowLines`。
- 1 行时用原来的行文本与画法。多于 1 行时保留换行，显示前几行，不自动折行；行数不够的留空。行高是 `20 + (行数 - 1) × 12`。
- 后面还有内容时以 `…` 结尾，被切开的富文本标签补上闭合。消息末尾的空行不算内容。
- 长度上限按行数放大（512 × 行数），第一行很长时不会把后面几行挤掉。
- 搜索高亮按换行切段，每段画在自己那一行；跨行的正则命中分成几段。仍然只测量右边缘以内的命中。
- 图标、时间、帧号与首行对齐；折叠计数徽标仍在行的中间。
- 改行数后保留选中行。贴底的仍贴底，上翻中的首个可见行不变。
- 行文字仍只在绑定可见行时计算。

**帧号**

- View 里加“显示帧号”开关，默认关，显示在时间后面，存在 `Debugx.Console.ShowFrame`。
- `DebugxLogEntry` 加 `FrameCount`（未知是 -1），构造函数用新增重载，原有两个不动。
- 采集器在产生日志的线程上读 `Time.frameCount`。后台线程、读取时抛异常（`MonoBehaviour` 构造函数、字段初始化器）、带设备前缀的真机日志记为 -1。镜像来的条目走 `InjectExternal`，也是 -1。
- 留存日志存“帧号 + 1”，旧存档没有这个字段，读回来是 -1。
- 加了内部方法 `DebugxLogEntry.WithMember`，`DebugxTextParser.Restore` 与 `LogMemberRules.Apply` 都用它，以后加字段只改一处。

截图（临时窗口，测试数据）：

1 行，显示帧号：

![](lines1.png)

3 行，带搜索高亮与折叠徽标：

![](lines3.png)

5 行：

![](lines5.png)

View 里的两个新控件：

![](panel.png)

新增的公开接口：

- `DebugxLogEntry.FrameCount`，以及带 `frameCount` 的构造函数。
- `DebugxConsoleStyle.ListExtraLineHeight`、`ListMaxLines`、`FrameWidth`。

与计划的出入：

- 计划写的文件之外，还改了 `DebugxLogEntry` 的两个调用处（`DebugxTextParser.cs`、`LogMemberRules.cs`）和 `DebugxConsoleStyle.cs`。`ConsoleListUtil.cs` 没有改：多行的行文本只有 Editor 用，放在窗口类里做成私有方法，不新增公开接口。

自己定的：

- 控件用滑块加输入框。
- 没显示完时加 `…`。
- 字符上限按行数放大。
- 行高每行加 12：实测行字体的行高是 11。

文件：`Editor/Console/DebugxConsoleWindow.cs`、`.Controls.cs`、`.Persistence.cs`、`.ViewOptions.cs`、`DebugxConsoleStyle.cs`；`Runtime/Console/DebugxLogEntry.cs`、`DebugxLogCollector.cs`、`DebugxTextParser.cs`、`LogMemberRules.cs`；`Assets/Tests/Editor/ConsoleRowLinesTests.cs`（新增，带 `.meta`）、`ConsoleWindowTestBase.cs`；`Assets/Plugins/Debugx/CHANGELOG.md`；三语 README。

## 测试结果

2026-12-23，本机。新增 EditMode 19 条：单行文本不变；前几行的截取（不够、超出、末尾空行、`\r\n`、标签跨行、空串）；很长的首行；命中按换行切段；帧号（主线程、后台线程、真机前缀、注入的条目、字段初始化器、按规则归类后）；留存与旧存档；默认值、改行数后的行高与选中、重开后保留。这些测试用到的方法与字段改之前不存在，没有单独在旧代码上跑。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （22 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （32 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （2 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （3 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] EditMode  通过 295 / 失败 0 / 跳过 0 / 无结论 0  （53 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 25 / 失败 0 / 跳过 0 / 无结论 0  （23 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （18 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （31 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （3 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （31 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （5 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] EditMode  通过 297 / 失败 0 / 跳过 0 / 无结论 0  （50 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 25 / 失败 0 / 跳过 0 / 无结论 0  （20 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 81 秒）
```

在用户的 2022.3 编辑器里用临时的浮动窗口实测（10 万条，事件由脚本发给窗口）：

| 情形 | 结果 |
|---|---|
| 上翻到第 50000 行，行数改 5 → 3 → 1 → 5 | 首个可见行与选中行都不变 |
| 贴底时改行数（1、4） | 仍在底部 |
| 滚动一行并重绘 | 1 ~ 2 毫秒 |
| 改一次行数并重绘 | 5 ~ 11 毫秒 |
| 3 行时按 12 次下、12 次上 | 选中正确移动，选中行在视野内 |

测完已还原：停靠着的 Debugx Console 没有放测试条目；偏好写在临时前缀下并删掉；编译前临时关掉 Debugx Console 与原生 Console 的“重编译时清空”，编译后改回开启。没有进 Play，场景没有改动。

### 请用户手动看的步骤

1. 打开 Debugx Console → Editor，把“每行行数”改成 3，看几条多行日志（例如带堆栈信息的消息、异常）。
2. 上翻到中间，选中一行，再改行数，选中行和位置应不变。
3. 勾上“显示帧号”，进 Play 打几条日志，帧号应显示在时间后面；编译消息显示 `-`。

**验收**：[P3 验收清单](../P3-验收清单.md)第 3 步（2022.3）与第 11 步（Unity 6）通过，由 AI 用真的鼠标键盘操作；用户 2026-12-23 确认通过。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是 |
| 会改的文件与实际一致 | 见“与计划的出入” |
| 默认外观 | 默认 1 行、帧号关闭，行高与画法与原来相同 |
| 测试通过 | 见“测试结果” |
| 公开接口 | 只有新增 |
| 回滚可行 | 还原本项提交 |

## 已知限制

- 行里有 `<size>` 标签时，行距会变，高亮会错位，末行可能显示不全。
- 粗体后面的高亮块偏几个像素（原有问题，见截图第二行）。
- 行高按编辑器默认字体定的。
- 详情面板拖到最高时，列表可能放不下一整行 5 行的日志。
- 编辑模式下打的日志，帧号是编辑器的帧号，与日志文件一致。
- 没有在 Unity 6 的界面、浅色皮肤、缩放大于 100% 的屏幕上看过；没有用真的鼠标键盘操作。

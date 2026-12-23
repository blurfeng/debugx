# Debugx P3-3 非 Debugx 日志按规则归入成员 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Console】 P3-3 非 Debugx 日志按规则归入成员”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

## 计划（原文）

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

> 文中的“已定”是 AI 按推荐定的。

## 实际做法

- **规则表**：`DebugxProjectSettingsAsset.memberRules`，每条是“类型 + 匹配内容 + 成员 key”，随项目提交。旧资源没有这个字段，读出来是空表。
- **归类**：在采集器的 `Pump` 里，接在 P3-5 还原成员的后面，仍是“未分类”时才判断，从上往下取第一条匹配的。新增 `LogMemberRules.cs`。
- **归类后的条目**：换上成员的 key、签名、颜色、header，分类记为 `Member`；文本不改。`IsDebugx` 仍是 `false`，表示它不是 Debugx 打的。
- **接线**：
  - Editor 窗口在第一次更新时读规则，不在 `OnEnable` 里读：编辑器启动和重载脚本期间，设置资源可能还加载不出来。
  - 游戏内 Console 在启用时读。
  - 重新应用设置后，两边都会重读。
- **设置页**：Project Settings > Debugx 新增 Member Rules 表，用 Unity 自带的可排序列表。增、删、拖动排序、撤销都由它处理。

![](member-rules.png)

### “调用 Debug.Log 的那一帧”怎么找

先在两个版本上各跑了编辑器、Mono 正式包、IL2CPP 正式包，打出 40 多种日志与异常的真实堆栈，再照着写：

| 情形 | 处理 |
|---|---|
| Unity 自己的日志帧、`print`、断言 | 跳过 |
| 项目换了 `logHandler`，它的帧在最上面 | 从最后一个日志调用往下找 |
| 标了 `[HideInCallstack]` 的帧 | 跳过，与双击跳转用同一个判断 |
| .NET 类库的帧，如 `list.ForEach(Debug.Log)` | 跳过 |
| 异常 | 看抛出它的代码，不看打印它的代码；引擎 API 的帧也跳过 |
| 引擎自己的消息，如重复添加组件 | 算引擎的（`UnityEngine`），不算调用引擎的代码 |

与双击跳转不同的一点：不要求有源文件。否则 dll 形式的第三方插件会被算到调用它的代码头上。

### 查过的“未分类”判断

| 位置 | 改法 |
|---|---|
| 原生镜像配对 `ScanNativeRows` | 改看“不是 Debugx 打的、也不是编译消息” |
| 单击高亮 `NeedsContextLookup`（保存日志时也用它） | 同上 |
| 吸收回调送来的编译消息 `IsAbsorbableLiveCompile` | 同上。不改的话，这份编译消息被归类后会多出一条 |
| “仅 Debugx”过滤 | 归入成员的照样显示 |
| 成员菜单、统计、折叠、搜索、留存日志 | 按 key 或条目自己的字段处理，不用改 |

### 与计划的出入

- 计划没写到编译消息吸收那一处，一起改了。
- 多改了 `StackTraceParser.cs`、`DebugxLogEntry.cs`、`DebugxConsoleWindow*.cs`。

### 自己定的

- **文本开头比的是看到的文字**：去掉富文本标签和设备前缀。
- **不生效的规则**：成员已删除，或匹配内容为空。两种都标红，表下面有一行说明。空内容若生效会吞掉所有日志。
- 命名空间和程序集的内容两端有空格时忽略；文本开头的不忽略。
- `Admin` 不在下拉里，它是插件自己的通道。
- “Reset to Default”不动规则表，与成员配置一样。
- 匹配内容按回车或离开输入框才提交：开着自动保存时，每次改动都会写资源。
- 类型查程序集、方法是否隐藏，两份缓存各最多 4096 项，满了清空重来。
- 同一个成员的 Debugx 日志与归类来的日志，文字相同时会折叠成一行。
- 新增的公开接口：`DebugxLogCollector.SetMemberRules`、`LogMemberRule`、`LogMemberRuleType`，以及设置资源里的 `memberRules`、`DebugxMemberRuleAsset`、`DebugxMemberRuleType`。规则跨程序集传递，不能是 `internal`。两个枚举数值要一致，有测试盯着。

文件：`Runtime/DebugxMemberRuleAsset.cs`、`Runtime/Console/LogMemberRules.cs`（新增）；`Runtime/DebugxProjectSettingsAsset.cs`；`Runtime/Console/` 的 `DebugxLogCollector.cs`、`DebugxLogEntry.cs`、`LogFilter.cs`、`LogFilterCriteria.cs`、`StackTraceParser.cs`；`Runtime/ConsoleUI/DebugxRuntimeConsole.cs`；`Editor/DebugxProjectSettingsProvider.cs`；`Editor/Console/DebugxConsoleWindow.cs`、`.Controls.cs`、`.NativeMirror.cs`、`.CompileMirror.cs`；`Assets/Tests/Editor/MemberRuleTests.cs`（新增）、`Assets/Tests/PlayMode/DebugxRuntimeConsoleVisibilityTests.cs`；`CHANGELOG.md`；三语 README。

## 测试结果

2026-12-23，本机。新增 EditMode 52 条、PlayMode 1 条：

- 三种规则、先后顺序、没有堆栈、成员已删除、内容为空、编译消息、已有成员的日志、“仅 Debugx”与成员过滤、搜索。
- 堆栈写法：用上面打出来的真实堆栈，加上测试里真正打的日志。
- 窗口：引擎消息只出现一次；普通日志与引擎消息仍能找到物体，关窗再开也在；域重载后的扫描不重复；编译消息仍被吸收；改规则只影响之后的日志。
- 游戏内 Console：创建时与重新应用设置时都读规则。

接口是新的，这些测试在改之前编译不过。所以另在仓库外的副本里，把“不是 Debugx 打的”和“仅 Debugx”两处判断改回旧写法：镜像配对、单击高亮、编译消息、“仅 Debugx”的 4 条测试都失败。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （25 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （2 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （25 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （2 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] EditMode  通过 276 / 失败 0 / 跳过 0 / 无结论 0  （42 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 25 / 失败 0 / 跳过 0 / 无结论 0  （25 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （23 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （5 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （5 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] EditMode  通过 278 / 失败 0 / 跳过 0 / 无结论 0  （39 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 25 / 失败 0 / 跳过 0 / 无结论 0  （26 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 71 秒）
```

### 归类耗时

批处理里实测，十万条日志，每条堆栈约 2000 字、16 帧。量的是整个 `Pump`，两个版本差不多：

| 规则 | 十万条用时 |
|---|---|
| 没有规则 | 7 ~ 11 毫秒 |
| 10 条文本开头 | 约 43 毫秒 |
| 10 条命名空间 | 463 ~ 490 毫秒 |
| 10 条程序集 | 565 ~ 593 毫秒 |
| 10 条混合 | 492 ~ 548 毫秒 |
| 10 条混合，1000 个不同的调用类型 | 第一次 699 ~ 792 毫秒，之后 518 ~ 567 毫秒 |

即看堆栈的规则每条日志约 5 微秒，一帧来一千条约 5 毫秒。

### 在用户的 2022.3 编辑器里实测

用合成的鼠标与键盘事件操作设置页：

| 操作 | 结果 |
|---|---|
| 点 `+` 添加、输入匹配内容、拖动排序、选中后点 `-` 删除 | 正确 |
| 撤销两次、重做一次 | 正确 |
| 成员已删除、内容为空 | 标红，下面有说明 |
| 点 Save Asset 后，往 Console 注入 3 条测试日志 | 按新规则归类；成员已删除的那条规则没有生效 |

两个下拉（类型、成员）点开是系统菜单，脚本点不了，它们的值是用脚本改的。

测完已还原：项目设置资源与原文件逐字节相同，`DebugxLogger.cs` 没有变，测试日志已从 Console 移除，设置窗口已关，“重编译时清空”改回打开。编译了两次，日志没有被清空，每次多一条 MCP 自己的启动日志。

**验收**：[P3 验收清单](../P3-验收清单.md)第 4、5 步（2022.3）与第 11 步（Unity 6）通过，由 AI 用真的鼠标键盘操作；用户 2026-12-23 确认通过。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是；出入见“与计划的出入” |
| 测试通过 | 见“测试结果” |
| 公开接口 | 只有新增，见“自己定的” |
| 平时的开销 | 没有规则时每条“未分类”日志多一次判断；只有文本规则时不解析堆栈 |
| 回滚可行 | 还原本项提交；资源里多出的字段会被旧版本忽略 |

## 已知限制

- **没有堆栈就只有文本规则有效**：关了堆栈的构建、Mono 正式包、大多数真机日志。
- **IL2CPP 的协程、`async`、lambda 查不出程序集**：Unity 打出的名字里没有外层类型。命名空间规则不受影响。编辑器里“从没抛出过的异常”在 lambda 里打印时也一样。
- 堆栈级别设成 `Full` 时格式不同，只有文本规则有效。
- 几个程序集里有同名类型时，取先找到的那个。
- 归类后的行，文字里没有成员的颜色与 header（文本不改）；按 header 搜得到它，但行里没有可高亮的字。
- 从版本库拉下别人改的规则后，要重载脚本或在设置页保存一次才生效，与成员配置一样。
- 没有在真机、Android 上试；IL2CPP 只核对了堆栈写法，没有在 IL2CPP 包里跑归类。Unity 6 的设置页没有开界面看。

## 要手动看的步骤

1. 打开 Project Settings > Debugx，在 Member Rules 里点 `+`，类型选 `Text Start`，内容填 `[Test]`，成员选一个，保存。
2. 任意脚本里打 `Debug.Log("[Test] hello", gameObject);`，进 Play。
3. 在 Debugx Console 用 `Members` 只留该成员，这条应当还在；打开“仅Debugx”也应当还在；单击它应高亮物体。
4. 点开类型与成员两个下拉，确认能选；拖动排序后按 Ctrl+Z，确认能撤销。
5. 加一条 `Namespace` 规则，填某个第三方插件的命名空间，确认它的日志归到了所选成员。

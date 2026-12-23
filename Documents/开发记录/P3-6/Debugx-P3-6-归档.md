# Debugx P3-6 成员最低日志级别 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【dll】【Console】 P3-6 成员最低日志级别”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；`DebugxLog.dll` 2.5.0.0

## 计划（原文）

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

## 实际做法

- **判断**：`LogCreator` 里原来判断成员开关的两处（按 key、按签名），改成同一个私有方法 `MemberPrints`：先看开关，再看级别。所有重载与 `DebugxBurst` 都走这里；`LogAdm` 与未注册成员不经过它。
- **存放**：运行时级别另存一张表，与成员开关同时填、同时清，用同一把锁。
- **项目设置**：`DebugxMemberInfoAsset.minLevelDefault`，随项目提交。旧资源没有这个字段，读出来是 `Log`，即全部打印。
- **个人覆盖**：与成员开关一样存在本项目的 `EditorPrefs` 里，只在编辑器里生效，打出来的包用资源里的值。两份的读写代码相同，合成了一对私有方法，开关的存储格式没变。
- **Play 中重新应用设置**：运行时改过的级别与开关一起记下、一起恢复；这期间新增的成员用自己的默认级别。
- **界面**：
  - 项目设置：每个成员多一个 `Min Level Default` 下拉。
  - Preferences：成员列表每行多一个下拉，在开关左边。
  - 游戏内 Console 的 Settings 弹层：每个成员行的右端多一个按钮，点一下换到下一级，显示 `Log+`、`Warn+`、`Error`。名字太长时截断名字，不挤掉按钮。
  - 三处都写明：这是不打印，日志文件里也不会有，不是显示过滤。

![](project-settings.png)

![](preferences.png)

![](runtime-portrait.png)

### 新增的公开接口

| 位置 | 接口 |
|---|---|
| DLL | `enum DebugxLogLevel { Log = 0, Warning = 1, Error = 2 }` |
| `Debugx` | `SetMemberMinLevel(int key, DebugxLogLevel level)`，带 `[Conditional("DEBUG_X")]` |
| `Debugx` | `DebugxLogLevel MemberMinLevel(int key)` |
| `DebugxMemberInfo` | 字段 `minLevelDefault` |
| `DebugxMemberInfoAsset` | 字段 `minLevelDefault` |
| `DebugxStaticData` | `MemberMinLevelDefaultDicPrefs`、`SaveMemberMinLevelDefaultDicPrefs()`：设置页在另一个程序集，不能是 `internal` |

### 与计划的出入

- 没有“复制成员”这个功能，不用处理。
- 计划之外多改了 `DebugxStaticDataEditor.cs`（两个设置页共用的说明文字）和检查脚本的冒烟检查。

### 自己定的

- **超出枚举范围的值按最近的一级算**：大于 `Error` 当 `Error`，小于 `Log` 当 `Log`。否则强转来的或手改资源里的大数，会把错误也悄悄丢掉。只在读取处收一次，几个来源都管得到。
- 没有这个成员时，`MemberMinLevel` 返回 `Log`；`SetMemberMinLevel` 打一条警告、不生效，与 `SetMemberEnable` 一样。
- 游戏内弹层用循环按钮，不用下拉：竖屏上只有 247 宽，按钮与工具栏的 `Net` 是同一种操作。
- `DebugxManager.SetMemberEnable` 那样的转发方法没有加，计划没有列。
- “Enable All ／ Disable All”只管开关，不动级别；“Reset”两样都重置。

文件：`DebugxDll~/Debugx/Debugx.cs`、`DebugxMemberInfo.cs`；`Assets/Plugins/Debugx/Runtime/` 的 `DebugxLog.dll`、`.xml`、`DebugxMemberInfoAsset.cs`、`DebugxProjectSettingsAsset.cs`、`DebugxStaticData.cs`、`ConsoleUI/DebugxRuntimeConsole.Source.cs`；`Editor/` 的 `DebugxStaticDataEditor.cs`、`DebugxProjectSettingsProvider.cs`、`DebugxPreferencesProvider.cs`；`Assets/Tests/Editor/MemberMinLevelTests.cs`（新增）、`Assets/Tests/PlayMode/DebugxManagerTests.cs`、`DebugxRuntimeConsoleMobileTests.cs`；`Tools~/compile-and-test.ps1`、`Tools~/smoke/`；`CHANGELOG.md`；三语 README。

## 测试结果

2026-12-23，本机。改之前原样重建一次，与仓库里的 DLL 逐字节一致；全部改完后再重建一次，与提交的 DLL、XML 逐字节一致。

DLL 的 SHA-256：`f451ae5be6cbf6d05504b55419df0c7cc0d03384be84034868e0b3816954c721`

新增 EditMode 13 条、PlayMode 2 条：

- 三个级别各打三种日志：按 key、按签名、带物体参数、Burst。
- 默认级别；开关关着时什么都不打，再打开时级别还在。
- `LogAdm` 与未注册成员不受影响；超出范围的值。
- 旧资源：把项目资源里的这个字段去掉再加载，全部成员读出来都是 `Log`。
- 新建与重置成员；个人覆盖、重新读取、重置。
- 四个线程一直打日志，同时反复清空重填、改级别，不出错。
- Play 中重新应用设置后，级别与开关都保留。
- 247 × 549 的竖屏：按钮在弹层内，名字至少留 100 宽、不压在按钮下，点击依次换级别。

打包检查加了一条：`Master` 在资源里设成 `Warning`，它的普通日志不能出现在包的输出和日志文件里；再用 `SetMemberMinLevel` 改回 `Log`，之后的普通日志要能打出来。

接口是新的，这些测试在改之前编译不过。所以在仓库外的副本里把实现改坏再跑：不看级别、不收范围、不加锁、重新应用时不恢复、重置漏掉级别、名字不截断。结果 EditMode 10 条、PlayMode 2 条失败，打包检查也报了错。**多线程那一条没有失败**：去掉锁之后这次没有碰上错误，它只能说明有锁时没出错。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （23 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （31 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （1 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （23 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （32 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （2 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] EditMode  通过 308 / 失败 0 / 跳过 0 / 无结论 0  （48 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 27 / 失败 0 / 跳过 0 / 无结论 0  （23 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （3 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （19 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （5 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] EditMode  通过 310 / 失败 0 / 跳过 0 / 无结论 0  （46 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 27 / 失败 0 / 跳过 0 / 无结论 0  （20 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 76 秒）
```

### 在用户的 2022.3 编辑器里实测

| 操作 | 结果 |
|---|---|
| 项目设置里把 Master 改成 Warning、Blur 改成 Error | 只改到对应的成员；撤销、重做正确 |
| 个人级别设好后，在 Preferences 点 Reset | 个人级别清空，回到项目设置的值 |
| 进 Play，四个成员级别分别是 Log、Warning、Log、Error，各打普通日志与警告，最后一个再打一条错误 | 共打出 6 条，被挡掉的 3 条都没有出现 |
| 竖屏的 Settings 弹层 | 见上图，级别与设置一致 |

下拉点开是系统菜单，脚本点不了，选中的结果是用 Unity 自己的菜单事件送进去的；Preferences 的下拉没有这样试，只看了显示。

测完已还原：项目设置资源、`DebugxLogger.cs` 与原文件逐字节相同；个人级别的偏好已删除；没有清空 Console。留下的：Console 里多了 6 条 `P36 ...` 测试日志；清掉了设置资源的撤销记录，避免按重做时把测试值改回来。

**验收**：[P3 验收清单](../P3-验收清单.md)第 6 ~ 8 步（2022.3）与第 11 步（Unity 6）通过，由 AI 用真的鼠标键盘操作；用户 2026-12-23 确认通过。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是；出入见“与计划的出入” |
| 测试通过 | 见“测试结果” |
| 公开接口 | 只有新增，见上表 |
| 平时的开销 | 每条成员日志多取一次锁、查一次表 |
| 回滚可行 | 还原本项提交，连同 DLL 与 XML；资源里多出的字段会被旧版本忽略 |

## 已知限制

- 被挡掉的日志，调用处拼字符串的开销还在，与关闭成员开关一样。
- 由成员规则归入成员的日志不是 Debugx 打的，最低级别管不到。
- Play 中在设置页改级别，要到下次运行才生效，因为运行时的级别会保留，与成员开关一样。
- 没有在真机与 IL2CPP 包里试；Unity 6 只跑了自动测试，没有开界面看。

## 要手动看的步骤

1. 打开 Preferences > Debugx，在成员列表里把 `Blur` 的下拉改成 `Warning`，确认右上角的 Reset 变为可点。
2. 任意脚本里各打一条 `DebugxLogger.LogBlur("a")` 与 `DebugxLogger.LogWarningBlur("b")`，进 Play，应当只有 `b`。
3. 打开游戏内 Console 的 Settings，点 `Blur` 右边的按钮换到 `Log+`，之后的普通日志应当能打出来。
4. 不退出 Play，在 Preferences 里随便改一个别的开关，再看弹层，`Blur` 应当还是 `Log+`。
5. 退出 Play，在 Preferences 点成员列表的 Reset，`Blur` 应当回到 `Log`。
6. 打开 Project Settings > Debugx，确认每个成员有 `Min Level Default`，改动后按 Ctrl+Z 能撤销。

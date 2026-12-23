# Debugx P2-4 日志支持 context · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P2 功能优化）
- 需求单号：无
- 档位：〔Max〕
- 分支 / 提交：`dev`；“【dll】【Console】 P2-4 日志支持 context，在 Editor Console 单击日志高亮对应物体”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；`DebugxLog.dll` 2.5.0.0

> 本归档写的是这一项提交时的样子；之后的修改见 [P2-R](../P2-R/Debugx-P2-R-归档.md)。

## 计划（原文）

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

## 实际做法

- **DLL**：`Log` ／ `LogWarning` ／ `LogError` 的 key 与 signature 两族各加一个重载，`context` 紧跟 `message`，透传给 `unityLogger`。`DebugxRawLog` 加 `Context` 字段与带该参数的构造函数，原有两个构造函数不动。
- **采集器**：物体引用与条目并排放在队列里，`Pump` 在主线程换成 ID 存进 `DebugxLogEntry.ContextId`，随后放掉引用。条目本身没有存放物体的字段。
- **生成器**：每个成员的三个级别各多生成一个重载。三段重复代码收成一个循环，原有方法的文本不变。
- **持久化**：条目存在 `SessionState` 里，编辑器重启就清空，与 ID 的有效期一致，不用另做处理。旧存档没有这个字段，读回来是 0。
- **Editor Console 何时高亮**：普通的鼠标左键单击某一行时，高亮这一行日志的物体。只在行的点击处理里做这一处，选中变化不参与。
  - 重复单击同一行，再高亮一次；双击的第二下不算。
  - 折叠行高亮组内最早的那条，与原生一致。
  - 方向键、点状态栏定位过来、加选、新日志、滚动、过滤、恢复选中都不高亮。高亮会清掉 Hierarchy 与 Project 的搜索框，若跟着方向键走，浏览日志时搜索会不断被清掉。
- **物体已不在时**：先按 ID 找物体，找不到就什么都不做。直接把 ID 传给 `PingObject` 的话，物体不在了也会清掉用户在 Hierarchy 里的搜索（实测；看源码，Project 窗口也一样）。

![](ping.png)

与计划的出入：

- **ID 存成 `long`，按版本分开写**：计划里用 `GetInstanceID()`。查 Unity 公开的 C# 源码，它在 6000.4 过时，从 6000.5 起是编译错误，而且 ID 变成 8 字节、存不进 `int`。照原计划写，插件在 6000.5 以上编译不过。
- **DLL 把已销毁的物体当作没有 context**：Unity 6 上，后台线程用已销毁的物体打日志会抛 `UnityException`（2022.3 不会）；Unity 自己的判空在后台线程对多数类型也会抛。不处理的话，异常会进业务代码。
- 多改了两处：`Assets/Source/DebugxTest.cs` 加一条带 context 的日志，方便手动验证；`CLAUDE.md` 的接口签名补上 `context`。

自己定的：

- 参数顺序按任务给的，没有更好的写法。
- 按住 Ctrl、Cmd 或 Shift 单击是在多选，不高亮（主会话定）。原生这时也会高亮（实测），这一点与原生不同。
- `DebugxBurst` 与 `LogAdm` 不加重载，计划没有列。

### 新增的公开接口

| 位置 | 接口 |
|---|---|
| `Debugx` | `Log(int key, object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)`；`LogWarning`、`LogError` 同 |
| `Debugx` | 上面三个方法的另一族，第一个参数是 `string signature` |
| `DebugxRawLog` | 只读字段 `UnityEngine.Object Context` |
| `DebugxRawLog` | 15 个参数的构造函数，在原来 14 个参数后加 `context` |
| `DebugxLogEntry` | 属性 `long ContextId`；构造函数末尾加可选参数 `long contextId = 0` |
| 生成的 `DebugxLogger` | 每个成员的 `LogXxx(object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)`；`LogWarningXxx`、`LogErrorXxx` 同 |

### 物体引用最多留多久

- 等待 `Pump` 的条目：到下一次 `Pump` 为止，即编辑器的下一次更新或游戏的下一帧。
- 没配上对的元数据：日志被 Unity 过滤掉时才会有。每个采集器在每个线程上最多留 16 条，被后来的挤掉时放手。

文件：`DebugxDll~/Debugx/Debugx.cs`、`DebugxRawLog.cs`；`Assets/Plugins/Debugx/Runtime/DebugxLog.dll`、`.xml`；`Runtime/Console/DebugxLogCollector.cs`、`DebugxLogEntry.cs`；`Editor/Console/DebugxConsoleWindow.cs`、`.Persistence.cs`；`Editor/DebugxLoggerCodeGenerator.cs`；`Assets/DebugxSettings/DebugxLogger.cs`（重新生成）；`Assets/Tests/Editor/` 新增 `LogContextTests.cs`、`LogContextStrippedTests.cs`、`ConsoleContextPingTests.cs`，改 `DebugxLogCollectorTests.cs`、`LoggerCodeGeneratorTests.cs`；`Assets/Source/DebugxTest.cs`；`CHANGELOG.md`；三语 README；`CLAUDE.md`。

## 测试结果

2026-12-23，本机。改代码之前重建现有源码，与仓库里的 DLL 逐字节一致。

新增 EditMode 31 条：

- 重载选择：9 个方法（key、signature、`DebugxLogger` 各三个级别）各测 `GameObject`、组件、`ScriptableObject`、`null`、写全参数，以及 `true`、`showTime:`、`showNetTag:` 等不带物体的写法。
- 存活或已销毁的物体，在主线程或后台线程打日志：都不抛异常，只打印一次。
- 没有 `DEBUG_X` 时，新重载的调用连同参数都被移除。
- 采集：`Pump` 后拿到 ID，`Pump` 前后销毁都不丢日志，物体能被回收。
- 窗口：单击与重复单击高亮；右键、双击的第二下、按住 Ctrl ／ Cmd ／ Shift 单击不高亮；选中变化、刷新、过滤不高亮；折叠、已销毁、关窗再开、旧存档、ID 存取；另有一条经 Unity 的事件系统发送真实的单击与方向键。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （20 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （23 秒）
         日志：F:\dbxv\2022.3.62f3\logs\compile-debugx.log
  [通过] EditMode  通过 117 / 失败 0 / 跳过 0 / 无结论 0  （16 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 6 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （22 秒）
         日志：F:\dbxv\6000.3.28f1\logs\compile-debugx.log
  [通过] EditMode  通过 117 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 6 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 55 秒）
```

在仓库外的副本里故意改坏 13 处，两个版本上对应的测试都失败，说明抓得到：去掉已销毁物体的处理、去掉 `[Conditional]`、不透传 context、在后台线程取 ID、让条目留住物体、存档漏字段、生成的默认值写错、选中变化时也高亮、不看修饰键、大写锁定时不高亮、已选中的行不高亮、不先找物体、没有注册点击。

二进制兼容：新旧 DLL 的公开接口对比，只有新增，没有删改。拿对着旧 DLL 编译好的程序集配新 DLL 运行，六个旧方法与两个旧构造函数的结果与以前一样。

在用户的 2022.3 编辑器里实测，鼠标与键盘事件直接发给窗口：

| 情形 | Debugx Console | 原生 Console |
|---|---|---|
| 单击场景物体的日志 | 高亮，父物体折叠着时会展开 | 高亮 |
| 单击组件的日志 | 高亮它所在的物体 | 未测 |
| 单击 Project 里资源的日志 | 高亮 | 高亮 |
| 重复单击同一行 | 再高亮一次 | 再高亮一次 |
| 按住 Ctrl 或 Shift 单击 | 不高亮 | 高亮 |
| 方向键移动 | 不高亮，Hierarchy 的搜索还在 | 不高亮 |
| 经状态栏定位到日志（直接调用定位方法，没有真的点状态栏） | 不高亮 | 未测 |
| 40 条新日志、滚动、过滤 | 不高亮 | 未测 |
| 单击后台线程打的日志 | 高亮 | 不高亮：Unity 不记录物体 |
| 物体已销毁后单击 | 什么都不做 | 未测 |
| 域重载后单击 | 照常高亮 | 未测 |
| 退出 Play 后单击 | 场景里原有的物体高亮；运行中创建的已销毁，不处理 | 未测 |
| 带 context 的日志双击跳转的位置 | 业务代码 `DebugxTest.cs:22` | 相同 |

原生 Console 不记录后台线程日志的物体，纯 `Debug.Log(msg, obj)` 也一样，两个版本都确认过。

Unity 6 没有开界面看，用带图形设备的批处理向窗口发同样的鼠标与键盘事件，单击、重复单击、Ctrl 与 Shift 单击、方向键的结果与 2022.3 一致。

测完已还原“替代原生 Console”、Project 窗口的当前文件夹，关掉临时窗口，删掉临时物体，场景没有改动。

### 请用户手动看的步骤

1. 打开 SampleScene 进 Play，在 Debugx Console 单击 “Test Log Blur With Context On Start.”，Hierarchy 应高亮 Cube；再点一次会再高亮。Hierarchy 与 Debugx Console 叠在同一处时，先把 Hierarchy 拖出来。
2. 用方向键经过这一行，不应高亮。
3. 停止 Play 后再单击，仍应高亮。
4. 关掉“替代原生 Console”，在原生 Console 单击同一条，应高亮。

**验收**：[P2 验收清单](../P2-验收清单.md)第 1 步通过，由 AI 用真的鼠标键盘操作；用户 2026-12-23 确认通过。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是；出入见“实际做法” |
| 会改的文件与实际一致 | 多了 `DebugxTest.cs`、`CLAUDE.md` |
| 测试通过 | 见“测试结果” |
| 公开接口 | 命名与参数顺序同 Unity；默认值与旧方法一致；六个方法都有 `[Conditional("DEBUG_X")]`；XML doc 双语 |
| 旧调用不受影响 | 是；没有 context 的日志，打印文本与以前相同 |
| 引用不泄漏 | 是；上限见“物体引用最多留多久” |
| 线程安全 | 后台线程只传递引用，ID 只在主线程取 |
| 回滚可行 | 还原本项提交，连同 `DebugxLog.dll`、`.xml` 与 `DebugxLogger.cs` |

## 已知限制

- 6000.4 以上的写法没有编辑器可编译。对照过 Unity 公开的源码（6000.4 ~ 6000.6）与官方文档（6000.4、6000.5，主会话核对）：用到的 `EntityId.ToULong`、`EntityId.FromULong`、`Object.GetEntityId`、`EditorUtility.EntityIdToObject(EntityId)` 都在，没有过时标记。在 6000.3 上强行打开那段代码编译，只报缺少 `ToULong` 与 `FromULong`。
- 单击高亮时会清掉 Hierarchy 与 Project 的搜索框，并可能切换 Project 的当前文件夹。这是 Unity 高亮功能本身的行为，原生也一样。
- 普通 `Debug.Log(msg, obj)`，以及从原生 Console 补进来的条目（编译消息、引擎消息、域重载期间打的日志）没有物体，单击不高亮。
- `DebugxBurst.Log(key, msg, obj)`、`LogAdm(msg, obj)` 仍会把物体当成 `showTime`。
- 把插件换回旧版本时，要一起还原 `Assets/DebugxSettings/DebugxLogger.cs`，否则它调用的新重载在旧 DLL 里不存在，编译不过。
- 后台线程正在打日志时，主线程恰好销毁了那个物体，Unity 6 上仍可能抛异常；`Debug.Log` 也一样。
- 打包版与真机没有实测，只看了打包用的 Unity 程序集：已销毁的物体取到的 ID 是 0，不抛异常。

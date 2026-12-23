# Debugx P3-5 真机日志在编辑器里按成员显示 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Console】 P3-5 真机日志在编辑器里按成员显示”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

## 计划（原文）

目标是在编辑器里看到真机日志，并能按成员过滤。

读 Unity 编辑器的程序集得出的（没有实测）：

- 2022.3：编辑器收到真机日志后，在文本前面加上 `<i>设备类型 "名字"</i> `，再用 `Debug.unityLogger` 打一遍。所以它会经日志回调进 Debugx Console，归在“未分类”，只差还原成员。
- 6000.3：除了上面这条路，还有一条成批的路，直接写进原生 Console 的存储，不经日志回调。这些行带脚本标志，而现有的镜像会跳过脚本行（以为它们一定经过了回调）。所以 **Debugx Console 里很可能看不到这些日志**；开着“替代原生 Console”时，就没有地方能看。这一点比按成员过滤更要紧。

- **先实测**：Windows 的 Development Build 就能测，不用等真机。看两个版本上日志有没有进来、文本与堆栈是否完整。结果与上面不符时以实测为准，目标不变。
- **改法**（已定）：
  - 从文本里的 `[Debugx]`、网络标签、时间、`[Sig: …]` 还原成员，不新开通道。放在采集器的 `Pump` 里、进缓冲之前；P3-3 也用这一步。关了“打印签名”的成员认不出来，仍归“未分类”，README 写明。
  - 6000.3 上让镜像把真机的行读进来，不与经过回调的重复。
- **不做**：真机端用 `PlayerConnection` 发结构化日志、编辑器端单独接收并按设备选择来源。约 3 个会话，还会把条目的字段定成传输格式；上面的做法不够用时再考虑。
- **文件**：`DebugxLogCollector.cs`、`EditorLogEntriesMirror.cs`、`DebugxConsoleWindow.NativeMirror.cs`。
- **测试**：自动测文本还原（各种成员设置、嵌着 `[Debugx]` 的外部日志、多行）；两个版本各用 Windows Development Build 实测。真机留给用户。

> 文中的“已定”是 AI 按推荐定的。

## 改之前的实测

2026-12-23，本机。两个版本各打一个 Windows Development Build（Mono，没开 Autoconnect Profiler），由仓库外临时工程的命令行编辑器主动去连。

| 要看的 | 2022.3.62f3 | 6000.3.28f1 |
|---|---|---|
| 原生 Console 从没打开过 | **一条都收不到**，原生存储里也没有 | 同左 |
| 打开过之后 | 全部经日志回调进 Debugx Console，都在“未分类” | 同左，成批那条路没有出现 |
| 文本 | 前面加 `<i>WindowsPlayer "名字"</i> `，末尾多两个换行；多行与空行完整 | 同左 |
| 堆栈 | 没有，Unity 默认就不发，错误与异常也一样 | 同左 |
| 同一条走两条路 | 没有 | 没有 |

- **收不到的原因**：编辑器里接收玩家日志的对象，只在原生 Console 窗口打开时才创建。原生窗口打开过一次之后，关掉也照样收。
- **6000.3 成批那条路**：本机装的 6000.3 玩家程序（Windows 两种后端、Android arm64 的 IL2CPP）里只有逐条发送的消息标识，没有成批的；编辑器里有接收成批日志的代码。所以直接调用编辑器的接收方法，喂模拟数据来看：
  - 写进去的行不经日志回调，改之前的 Debugx Console 看不到。
  - 行的标志是 `0xC44400` 一类，同时带 `0x40000`（不提取堆栈）与 `0x400000`（堆栈已处理过）。编辑器自己的日志与逐条发来的真机日志没有同时带这两位的。只看 `0x400000` 不够：编辑器里的异常也带它，见“验收后修正”。
  - Unity 给的“堆栈从第几个字开始”没有算上设备前缀，照用会切错。

## 实际做法

- **让日志进得来**：Debugx Console 打开时，先让编辑器开始接收玩家日志，不用再打开原生 Console。是否接收仍听原生 Console 下拉菜单里的 `Player Logging`，不改用户的设置。
- **从文本认出成员**：新增内部类 `DebugxTextParser`，在采集器的 `Pump` 里、进缓冲之前调用，只处理“未分类”的条目。
  - 标签必须在文本开头，或紧跟设备前缀；依次认网络标签、时间、`[Sig: …]`、颜色、header、`UnregisteredMember`。
  - 签名拿编辑器当前的成员逐个比，取最长的，所以签名里有 `]` 也能认对。
  - 认出后换上 key、签名、颜色、header 与网络标签，显示的文字不改。之后的过滤、折叠、搜索、“仅 Debugx”都与普通成员日志一样。
  - 平时每条“未分类”日志只多比较一下开头几个字。
- **6000.3 成批的行**：镜像把同时带那两位、开头又有设备前缀的脚本行也读进来，并补上设备前缀的长度，堆栈才切得对。`0x400000` 与“可视化脚本错误”是同一位，所以脚本行要先去掉它再判断级别，否则全会显示成错误。这些行不和回调来的日志配对，因为它们从不经过回调。

### 与计划的出入

- 多做了“让日志进得来”，计划里没有写到。不做这一步，只用 Debugx Console 时一条都看不到。
- 成批那条路在本机的玩家程序上不会出现，但编辑器有这段代码，改动也小，照计划做了，用模拟数据测。
- 多改了 `ConsoleTextUtil.cs`：认设备前缀的方法，采集器与镜像都要用。

### 自己定的

- **编辑器里已经没有的签名**：归到“未注册”，正文开头保留 `[Sig: 签名]`，便于搜索，也不会和别的成员折叠在一起。
- **颜色与 header 以编辑器当前的设置为准**。真机包里的 header 与现在不同时分不出来，会留在正文里。
- **时间列**是编辑器收到的时间；真机的时间在正文里（打开了显示时间时）。
- **设备名**留在显示的文字里，但认出成员的日志搜索不到它；两台设备的同一条日志会折叠在一起。
- 编辑器域重载期间打的 Debugx 日志以前补进来是“未分类”，现在也能认出成员。
- 别人手写的、开头就是 `[Debugx][Sig: Blur] ` 的日志会归到 Blur。
- 新增一个公开方法 `ConsoleTextUtil.DevicePrefixLength`：两个程序集都要用，不能是 `internal`。

文件：`Runtime/Console/DebugxTextParser.cs`（新增）、`DebugxLogCollector.cs`、`ConsoleTextUtil.cs`；`Editor/Console/EditorLogEntriesMirror.cs`、`DebugxConsoleWindow.NativeMirror.cs`；`Assets/Tests/Editor/PlayerLogTests.cs`（新增）；`CHANGELOG.md`；三语 README（新增“真机日志”一节，并改了注意事项第 4 条的一个词）。

### 留给 P3-3

- 归类的位置就是 `DebugxLogCollector.Pump` 里调用 `DebugxTextParser.Restore` 的那一行，规则接在它后面、仍是“未分类”时再判断。
- 原生镜像平时只拿“未分类”的条目配对（`ScanNativeRows` 里的 `uncategorized`）。引擎消息按规则归入成员后就配不上，会多出一条，要一起改。
- 单击高亮也只对“未分类”的条目去查物体（`NeedsContextLookup`），归类后的普通日志要仍然能查。
- 真机日志的文本开头是设备前缀，“文本开头”规则要不要跳过它，用 `ConsoleTextUtil.DevicePrefixLength`。

## 测试结果

2026-12-23，本机。新增 EditMode 用例：2022.3 是 71 条，6000.3 是 73 条（多的 2 条是成批日志，只有它有）。

- 文本还原：用 DLL 真正拼出来的文本，与直接采集同一条日志的结果逐项比较。覆盖有无 header、颜色、时间、网络标签，签名里有特殊字符，多行，空消息，带与不带设备前缀，未注册，Admin，已删除的成员，关了打印签名，嵌着 `[Debugx]` 的外部日志，编译消息。
- 窗口：打开窗口就开始接收；经回调来的只出现一次，域重载后的那次扫描也是；成批来的只出现一次，级别与堆栈正确，编辑器自己的日志不会被再读一遍。
- 改之前跑过：2022.3 失败 55 条、6000.3 失败 57 条；其余 16 条是“不该认成 Debugx”和不重复的检查，改之前本来就通过。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （32 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （1 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （32 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （3 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] EditMode  通过 224 / 失败 0 / 跳过 0 / 无结论 0  （35 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 24 / 失败 0 / 跳过 0 / 无结论 0  （31 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （18 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （4 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （18 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （31 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （5 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] EditMode  通过 226 / 失败 0 / 跳过 0 / 无结论 0  （37 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 24 / 失败 0 / 跳过 0 / 无结论 0  （29 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 71 秒）
```

真包复测，两个版本都开着“替代原生 Console”，原生 Console 一直没有打开，中间做了域重载。玩家程序每秒打 34 条，包括一帧 20 条连发、后台线程、多行、异常：

| | 2022.3.62f3 | 6000.3.28f1 |
|---|---|---|
| 收到的轮数 | 第 0 ~ 12 轮，每轮 34/34 | 第 0 ~ 10 轮，每轮 34/34 |
| 重复 | 没有 | 没有 |
| 打开“仅 Debugx” | 450 条剩 354 条 | 393 条剩 312 条 |
| 模拟的成批日志 | 没有这条路 | 域重载前、中、后的都只出现一次 |

6000.3 上读回来的一轮（`[分类 key 签名 颜色 header 网络标签] 级别 | 正文`）：

```
[Member 1 sig=Blur C8F0FF head= net=Server] Log | #5-blur
[Member 2 sig=Net FF8000 head=NetHead net=Server] Warning | #5-netwarn bold
[Member 1 sig=Blur C8F0FF head= net=None] Error | #5-error line1\nline2\n\nline4
[Uncategorized - sig=  head= net=None] Log | WindowsPlayer "Blur" [Debugx]Server:  #5-nosig\n\n
[Unregistered unreg sig=  head= net=Server] Log | #5-unregistered
[Admin 0 sig=Admin  head= net=Server] Log | #5-adm
[Member -1 sig=Normal FFFFFF head= net=Server] Log | #5-normal
[Uncategorized - sig=  head= net=None] Log | WindowsPlayer "Blur" #5-plain multi\nsecond\n\n
[Uncategorized - sig=  head= net=None] Warning | WindowsPlayer "Blur" prefix [Debugx][Sig: Blur] #5-foreign\n\n
[Uncategorized - sig=  head= net=None] Exception | WindowsPlayer "Blur" InvalidOperationException: #5-exception\n\n
[Member 1 sig=Blur C8F0FF head= net=Server] Log | #5-thread
```

`nosig` 是关了打印签名的成员，`foreign` 是正文中间嵌着 `[Debugx]` 的普通日志，两条留在“未分类”是对的。

在用户的编辑器里只做了刷新与编译。刷新前把 Debugx Console 的“重编译时清空”临时关掉，免得连原生日志一起清掉，编译后已还原；没有报错。

**验收**：用户 2026-12-23 确认通过。真机没有测：[P3 验收清单](../P3-验收清单.md)第 18 步留到 P4-R。验收查出的问题已修，见“验收后修正”。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是；出入见“与计划的出入” |
| 测试通过 | 见“测试结果” |
| 公开接口 | 只新增 `ConsoleTextUtil.DevicePrefixLength` |
| 平时的开销 | 每条“未分类”日志多一次开头比较；没有真机日志时镜像读的行不变 |
| 回滚可行 | 还原本项提交 |

## 已知限制

- 关了“打印签名”的成员认不出来，仍在“未分类”。
- 默认没有堆栈，双击不能跳到源码。只有 Unity 开发者模式才有的 `Full Log` 会把堆栈接在正文后面，Debugx 不拆开。
- 成批的日志由每 0.5 秒一次的扫描读进来，时间列是读到的时间，与同时来的其他日志先后可能差一点。
- 两次扫描之间，原生 Console 被清空又填回不少于原来的行数时，那一段成批的日志会漏掉。不这样做就可能把旧日志再读一遍。
- 没有真机和 Android 包的实测，用的都是 Windows 包；没有开界面看，核对的是窗口里的条目。

## 要手动看的步骤

1. 用带 `DEBUG_X` 的 Development Build 装到真机上运行。
2. 重启编辑器，只开 Debugx Console，不开原生 Console。在 Profiler 窗口顶部的下拉菜单里选中真机。
3. 看 Debugx Console：真机的成员日志前面有设备名，颜色是成员的颜色；用 `Members` 只留一个成员，确认过滤对。
4. 打开“仅 Debugx”，普通日志应当消失，成员日志还在。
5. 改一下脚本触发重编译（先取消“重编译时清空”），确认真机日志继续进来，没有重复。

## 验收后修正

2026-12-23，验收时查出的回归。没有发布过，所以不记 CHANGELOG。

**现象**：开着 Debugx Console 时，编辑器里的每一次异常都显示两行，错误数与成员条数跟着多算。原生 Console 与游戏内 Console 只有一条。两个版本都一样。

**原因**：认“玩家程序成批发来的行”时，只看脚本位加 `0x400000`。这一位的意思是“堆栈已处理过”，编辑器自己的异常也带它。于是每条异常都被当成真机的行，跳过与回调的配对，又补了一遍。当初实测只看了普通日志、警告、错误的标志，没有看异常。

**实测的标志**：两个版本相同。编辑器自己的日志每种都是一次回调、存储里一行。

| 日志 | mode | `0x40000` | `0x400000` | 改之前显示 | 改之后显示 |
|---|---|---|---|---|---|
| `Debug.Log` | `0x804400` | | | 1 | 1 |
| `Debug.LogWarning` | `0x804200` | | | 1 | 1 |
| `Debug.LogError` | `0x804100` | | | 1 | 1 |
| `Debug.LogAssertion` | `0xA04000` | | | 1 | 1 |
| `LogFormat` + `NoStacktrace`：日志 / 警告 / 错误 | `0x844400` / `0x844200` / `0x844100` | 有 | | 1 | 1 |
| `LogFormat` + `NoStacktrace`：断言 / 异常 | `0xA44000` / `0x864000` | 有 | | 1 | 1 |
| `Debug.LogException`，新建的或接住的，带或不带物体 | `0xC20100` | | 有 | **2** | 1 |
| 没接住的异常：Unity 消息、协程、编辑器回调、`async void`、后台线程 | `0xC20100` | | 有 | **2** | 1 |
| 成批的真机日志：日志 / 警告 / 错误 / 断言 / 异常（只有 6000.3，模拟数据） | `0xC44400` / `0xC44200` / `0xC44100` / `0xE44000` / `0xC64000` | 有 | 有 | 1 | 1 |

另外把 `SetStackTraceLogType` 设成 `None` 与 `Full`，日志、警告、错误、断言、异常各打了一遍，仍没有同时带两位的。

**改法**（`EditorLogEntriesMirror.cs`）：

- 两位都带、有脚本位、开头又有设备前缀，才当成玩家程序成批发来的行。
- 按实测只看两位就够了。仍加上设备前缀，是因为这些标志没有文档，别的插件也可能用同样的标志往原生 Console 里写；编辑器写入成批日志时总会加前缀，所以不会漏。
- 判断级别时，只要有脚本位就去掉 `0x400000`，不再和“是不是真机的行”绑在一起。

**测试**：

- 新增 3 条 EditMode 用例，上表里编辑器自己的 17 种日志在一个窗口里各打一次，与 Unity 回调给的级别、文字、堆栈逐条比较，扫描三遍都只有一行。三种情形：正常收到；域重载后的第一次扫描（用标志模拟）；窗口订阅之前打的、只能从原生存储里读（专门核对级别与堆栈切分）。
- 放到改之前的代码上，前两种情形在两个版本上都失败；第三种改之前就是对的。
- 成批日志的用例补上断言与异常两个级别，照旧通过。
- 在用户的 2022.3 编辑器里进 Play，抛了协程里没接住的、后台线程没接住的、`Debug.LogException` 带与不带物体各一次，再打日志、警告、错误：每条只有一行，错误数 7，等于这里的 5 条加上工程自带测试脚本的 2 条。
- 下面的汇总之后只改过 `EditorLogEntriesMirror.cs` 里的一处注释，又在两个版本上跑过 `PlayerLogTests.cs` 的全部用例，都通过。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （23 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （1 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （23 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （2 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] EditMode  通过 316 / 失败 0 / 跳过 0 / 无结论 0  （64 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 32 / 失败 0 / 跳过 0 / 无结论 0  （27 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （19 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （22 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （4 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （19 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （27 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （5 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] EditMode  通过 318 / 失败 0 / 跳过 0 / 无结论 0  （62 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 32 / 失败 0 / 跳过 0 / 无结论 0  （22 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 95 秒）
```

**没有验证到的**：成批发送仍然只用模拟数据测；Unity 6 只跑了自动测试，没有开界面看。

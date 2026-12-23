# Debugx P3-5 真机日志在编辑器里按成员显示 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Console】 P3-5 真机日志在编辑器里按成员显示”
- 完成日期：待用户验收
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

## 计划（原文）

待用户验收后移入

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
  - 行的标志是 `0xC44400` 一类，比普通脚本日志多一位 `0x400000`。普通脚本日志与逐条发来的真机日志都没有这一位。
  - Unity 给的“堆栈从第几个字开始”没有算上设备前缀，照用会切错。

## 实际做法

- **让日志进得来**：Debugx Console 打开时，先让编辑器开始接收玩家日志，不用再打开原生 Console。是否接收仍听原生 Console 下拉菜单里的 `Player Logging`，不改用户的设置。
- **从文本认出成员**：新增内部类 `DebugxTextParser`，在采集器的 `Pump` 里、进缓冲之前调用，只处理“未分类”的条目。
  - 标签必须在文本开头，或紧跟设备前缀；依次认网络标签、时间、`[Sig: …]`、颜色、header、`UnregisteredMember`。
  - 签名拿编辑器当前的成员逐个比，取最长的，所以签名里有 `]` 也能认对。
  - 认出后换上 key、签名、颜色、header 与网络标签，显示的文字不改。之后的过滤、折叠、搜索、“仅 Debugx”都与普通成员日志一样。
  - 平时每条“未分类”日志只多比较一下开头几个字。
- **6000.3 成批的行**：镜像把带那一位标志的脚本行也读进来，并补上设备前缀的长度，堆栈才切得对。这一位与“可视化脚本错误”是同一位，所以级别也要先去掉它再判断，否则全会显示成错误。这些行不和回调来的日志配对，因为它们从不经过回调。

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

# Debugx P3-11 测试脚本加打包检查 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Tools】 P3-11 测试脚本加打包检查”
- 完成日期：2026-12-23
- 上线状态：开发工具，不随包发布

## 计划（原文）

- **现状**：脚本和测试都编译不到 `#if !UNITY_EDITOR` 的代码，P2-R 真打包、真运行之后才查出几个问题。
- **改法**：`compile-and-test.ps1` 加开关 `-Build`，不加时照旧，约 1 分钟跑完。加上后，每个 Unity 版本给定义与不定义 `DEBUG_X` 的两个工程各打一个 Windows 包，并运行一次。
  - 包里带一个冒烟脚本，只由测试脚本拷进临时工程：打几条成员日志（含带物体的、后台线程的）、确认游戏内 Console 能显示，然后退出。
  - 判定：打包零错误、插件零警告；退出码为 0，`Player.log` 里没有异常；定义了宏的包写出日志文件，打的日志都在；不定义的包不写日志文件，`Player.log` 里没有 `debugx` 字样。
  - 默认打 Mono，可以指定 IL2CPP（慢，收尾审查时用）。
- **文件**：`Tools~/` 下的脚本。
- **测试**：两个版本都跑通；故意改坏一处 `#if !UNITY_EDITOR` 的代码，确认脚本返回非零。

## 实际做法

`Tools~/compile-and-test.ps1` 加开关 `-Build`。不加时步骤和耗时照旧。新增 `Tools~/smoke/SmokeBuilder.cs`（命令行打包）和 `SmokeTest.cs`（包里的检查）。

```powershell
powershell -ExecutionPolicy Bypass -File Tools~\compile-and-test.ps1 -Build
```

| 参数 | 默认 | 说明 |
|---|---|---|
| `-Build` | 关 | 每个临时工程多两步：打 Windows 64 位包、运行一次 |
| `-Backend` | `Mono` | `Mono` 或 `IL2CPP`，只能和 `-Build` 一起用 |

打包步骤开始时才做三件事，所以编译和跑测看不到它们：拷入两个冒烟脚本；把临时工程里设置资源的 `logOutput` 改成开；删掉上次的 `build` 目录。

包里做的事：

- 第一个场景的 `Awake` 里打成员日志：普通、警告、错误、带物体、后台线程各一条，加一条裸 `Debug.Log`。用的是固定存在的预设成员 Normal 和 Master。
- 定义了 `DEBUG_X` 时打开游戏内 Console，检查它建出来了、列表有高度、收到了上面每一条。
- 有错误级日志或以上的问题时，以退出码 3 退出。

判定：

| 步骤 | 通过条件 |
|---|---|
| 打包 | 打包结果成功且 0 错误；插件自己的代码 0 警告；exe 存在；后端与指定的一致 |
| 运行 | 退出码 0；`Player.log` 里没有异常；冒烟脚本跑完 |
| 运行（定义宏） | 有日志文件，每个都有文件头，六条成员日志都在 |
| 运行（不定义宏） | 没有任何日志文件；`Player.log` 里没有 `debugx`（不分大小写） |

`-nographics` 下界面能建起来，列表有布局高度，所以没有改用小窗口。

自己定的（任务没有写到的）：

- `-Backend` 只收一个值，避开 `-File` 传 `a,b` 变成一个字符串的问题。单独给 `-Backend` 直接报错。
- 运行步骤超时 2 分钟，不用 20 分钟的通用超时。
- 不定义宏的包在场景里放一个 `DebugxManager`。否则没有任何代码会去写日志文件，“没有日志文件”这条查不出东西。
- 冒烟脚本另外监听错误级日志，插件不带异常地报错也算失败。运行期的警告不算。
- “插件自己的代码”指 `Assets/Plugins/Debugx` 和 `Assets/DebugxSettings`（含生成的 `DebugxLogger.cs`）。
- 打包用空场景。默认场景带的相机和灯会引出两条无关的打包警告。
- 打包加 `CleanBuildCache`，不用增量缓存。
- 公司名 `SmokeVerify`，产品名 `Smoke-<版本><后缀>`，四个工程互不相干。`-Build` 时 `-WorkDir` 路径里含 `debugx` 直接报错。
- 每次运行前删临时工程的 `ProjectSettings.asset`，上次打包的设置不带到编译和跑测里。
- 任何编译或打包步骤失败，它后面的步骤记“未运行”。原来只有定义宏的编译失败才这样。

遗留清理：脚本在运行步骤前后、以及结束时，删掉自己这几个产品名下的 `persistentDataPath`、`%TEMP%` 目录、播放器和编辑器的 PlayerPrefs 注册表键，空了的公司名键和目录一起删。手动跑过一次包确认：它写的就是 `HKCU\Software\SmokeVerify\<产品名>`。包和日志文件留在工作目录里，下次打包前删。Unity 编辑器自己的全局缓存没有清查。

主会话核对时改的：定义 `DEBUG_X` 的打包原来排在跑测后面，改成每个版本单独用一个 `-build` 后缀的工程，与跑测同时进行，`-Build` 从 81 秒降到约 70 秒。同时最多开 6 个 Unity，本机（32 GB 内存）实测最低还剩 6 GB。各工程的第一步负责设宏和清编译缓存。下面的测试记录是改之前的，改之后的在最后一段。

核对 P3-1 时又改了一次分组：测试多了 8 条之后，`-Build` 涨到 96 秒。现在 `-build` 后缀的工程负责定义 `DEBUG_X` 的编译与打包，没有后缀的工程只跑两种测试，互相不等，降到 74 秒；核对 P3-2 时又让跑测的工程只重编改过的代码（编译警告由另外两个工程查），降到 64 秒。试过故意改坏插件和测试各一处，两个版本都报得出来，换回去也不残留旧结果。同时开的 Unity 仍是最多 6 个，内存最低还剩 8.6 GB。不加 `-Build` 时也是这三个工程。没有分成更多个：搜索的几条测试按实际时间计时，CPU 再挤就不可靠了。

与计划的出入：没有。`CLAUDE.md`、CHANGELOG、README 按要求没改。

## 测试结果

2026-12-23，本机，用户的编辑器开着本仓库。下面的汇总省掉了“日志：路径”行。

### 不加 `-Build`（定稿脚本）

```
Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （22 秒）

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （22 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （18 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （20 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （18 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （13 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）

结果：全部通过（总用时 54 秒）
```

### `-Build`，Mono（定稿脚本）

```
Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （21 秒）
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （20 秒）
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （1 秒）

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （22 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （21 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （18 秒）
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （2 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （17 秒）
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （20 秒）
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （3 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （17 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （16 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （16 秒）
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （4 秒）

结果：全部通过（总用时 81 秒）
```

### `-Build`，IL2CPP

这一遍之后只改过编译器消息和异常行的筛选、去重，没有重跑 IL2CPP。参数当时写的是小写 `il2cpp`，汇总照原样显示。

```
Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （20 秒）
  [通过] 打包（il2cpp，无 DEBUG_X）  错误 0 / 警告 0  （148 秒）
  [通过] 运行（il2cpp，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （5 秒）

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （21 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （27 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （112 秒）
  [通过] 打包（il2cpp，DEBUG_X）  错误 0 / 警告 0  （149 秒）
  [通过] 运行（il2cpp，DEBUG_X）  退出码 0 / 日志文件 1 个  （2 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （16 秒）
  [通过] 打包（il2cpp，无 DEBUG_X）  错误 0 / 警告 0  （148 秒）
  [通过] 运行（il2cpp，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （3 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （16 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （18 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （23 秒）
  [通过] 打包（il2cpp，DEBUG_X）  错误 0 / 警告 0  （242 秒）
  [通过] 运行（il2cpp，DEBUG_X）  退出码 0 / 日志文件 1 个  （4 秒）

结果：全部通过（总用时 317 秒）
```

### `-Build`，Mono（主会话改成并行之后）

```
Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （22 秒）
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （29 秒）
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （2 秒）
Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （30 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （27 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （11 秒）
Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （40 秒）
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （4 秒）
Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （26 秒）
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （32 秒）
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （3 秒）
Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （25 秒）
  [通过] EditMode  通过 144 / 失败 0 / 跳过 0 / 无结论 0  （22 秒）
  [通过] PlayMode  通过 9 / 失败 0 / 跳过 0 / 无结论 0  （13 秒）
Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （50 秒）
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （6 秒）
结果：全部通过（总用时 73 秒，含两个新工程的首次导入）
```

### 失败路径

在仓库的拷贝里改坏代码、用拷贝里的脚本跑，仓库本身没动。三份拷贝跑完已删。三次都返回 1，编译和跑测各步仍通过。

打包编译错误（`CanWriteTo` 里加类型错误和 `#warning`，6000.3）：

```
  [失败] 打包（Mono，DEBUG_X）  错误 1 / 警告 1  （11 秒）
         Unity 退出码 2
         编译错误 1 条
         打包没有成功（日志里没有 result=Succeeded errors=0）
         SMOKEBUILD result=Failed errors=2 warnings=1
         插件自己的警告 1 条
         没有打出 exe
         Assets\Plugins\Debugx\Runtime\DebugxManager.cs(166,30): error CS0029: Cannot implicitly convert type 'string' to 'int'
         Assets\Plugins\Debugx\Runtime\DebugxManager.cs(157,18): warning CS1030: #warning: 'broken on purpose'
  [失败] 运行（Mono，DEBUG_X）    （0 秒）
         未运行：打包（Mono，DEBUG_X）失败
```

运行期错误（包里启动时抛异常、游戏内 Console 不建界面；不定义宏时打一行带插件名的日志并写一个日志文件，2022.3）：

```
  [失败] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 1 个  （1 秒）
         不定义 DEBUG_X 却写了日志文件：
         F:\dbxv\2022.3.62f3-nodefine\build\Smoke_Data\DebugxLog.log
         Player.log 里出现了 debugx：
         [Debugx] leak on purpose

  [失败] 运行（Mono，DEBUG_X）  退出码 3 / 日志文件 0 个  （2 秒）
         包 退出码 3
         Player.log 里有异常：
         InvalidOperationException: broken on purpose
         SMOKE-FAIL unexpected Exception: InvalidOperationException: broken on purpose
         SMOKE-FAIL the in-game console has no UI
         没有写出日志文件
```

包卡死（启动时永久睡眠，6000.3）：2 分钟后结束进程，没有留下 `Smoke.exe`。

```
  [失败] 运行（Mono，DEBUG_X）  退出码 1 / 日志文件 0 个  （121 秒）
         超时（2 分钟），已结束进程
         冒烟脚本没有跑完
         没有写出日志文件
```

**验收**：用户 2026-12-23 确认通过。这一项是脚本，没有要在界面上看的。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是 |
| 会改的文件与实际一致 | `Tools~/compile-and-test.ps1`、`Tools~/smoke/` 两个文件、本归档 |
| 测试通过 | 见“测试结果” |
| 代码审查 | 开发会话自查（误判成功的路径：旧包、旧日志文件、打包方法没执行、后端没切换、冒烟脚本没跑完、清理位置不对） |
| 回滚可行 | 还原本项提交 |

## 已知限制

- 只打 Windows 64 位。Android、iOS 等平台的 `#if` 分支仍编译不到。
- 没有显卡模式：外观、点击、键盘和触摸都没查。“能显示”只查到列表有布局高度。2022.3 的 `Player.log` 里有几行 `ERROR: Shader ... not supported`，是这个模式的正常现象，不算失败。
- 游戏目录不可写时改用 `persistentDataPath` 的分支没覆盖到。多个实例同时运行没测。
- IL2CPP 用 Unity 默认的代码裁剪级别，没有调高。
- 临时工程没装新输入系统包，游戏内 Console 的新输入分支不编译。
- 打包和跑测同时跑时跑测会变慢（IL2CPP 那遍 2022.3 的 PlayMode 用了 112 秒，平时约 10 秒）。
- Ctrl+C 中断时的清理没有实测（超时结束进程实测过）。
- 预设成员 Normal、Master 在仓库的设置资源里被关掉时，打包检查会失败。
- `-Build` 不重建 `DebugxLog.dll`，和原来一样。
- 工作目录 `F:\dbxv` 变大了：Mono 跑完约 230 MB。

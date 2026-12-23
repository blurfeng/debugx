# Debugx P2-1 本机一键编译与跑测脚本 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P2 功能优化）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Tools】 P2-1 本机一键编译与跑测脚本”
- 完成日期：2026-12-23
- 上线状态：开发工具，不随包发布

## 计划（原文）

- **现状**：P1 各项都在仓库外手工搭临时工程来编译和跑测，做法没有写进仓库，每个会话都要重搭一遍。
- **改法**：写一个 PowerShell 脚本，在指定的仓库外目录建临时工程，在 2022.3.62f3 与 6000.3.28f1 上各跑：定义与不定义 `DEBUG_X` 的编译、EditMode、PlayMode；最后打印汇总，有失败就返回非零。用法写进 `CLAUDE.md`“测试 / 运行”。
- **已知的做法与坑**：
  - 拷入 `Assets/Plugins/Debugx`、`Assets/DebugxSettings`、`Assets/Tests`（连同 `.meta`），用 `Assets/csc.rsp` 写 `-define:DEBUG_X`。
  - 先放好 `ProjectSettings/ProjectVersion.txt`，否则 Unity 当成新工程，改写 `manifest.json`。
  - manifest 只列需要的模块；不写 `com.unity.modules.textrendering`，Unity 6 没有它。test-framework 在 2022.3 用 1.1.33，Unity 6 内置 1.6.0。
  - 编译用 `-batchmode -quit`，在日志里查 `error CS` 与 `warning CS`；跑测不能加 `-quit`，退出码 2 表示有失败，看结果 xml。
- **文件**：新增脚本，位置在包外（推荐仓库根目录的 `Tools~/`）；`CLAUDE.md`。
- **测试**：在当前代码上跑通；故意改坏一个测试，确认脚本返回非零。

## 实际做法

新增 `Tools~/compile-and-test.ps1`（目录以 `~` 结尾，Unity 不导入）。用法：

```powershell
powershell -ExecutionPolicy Bypass -File Tools~\compile-and-test.ps1
```

| 参数 | 默认 | 说明 |
|---|---|---|
| `-Version` | `2022.3.62f3,6000.3.28f1` | 要跑的版本，多个时并行 |
| `-WorkDir` | `<仓库所在盘>\dbxv` | 仓库外的临时工程目录，每个版本两个子目录，保留复用 |
| `-EditorRoot` | 先找 `F:\Program Files\Unity\Hub\Editor`，再找 `%ProgramFiles%` | Hub 的 Editor 目录 |
| `-TimeoutMinutes` | 20 | 每一步的超时 |

每个版本跑四步：不定义 `DEBUG_X` 的编译单独用一个工程（目录带 `-nodefine`），与定义 `DEBUG_X` 的编译、EditMode、PlayMode 并行；后三步在同一个工程里依次跑，因为测试要先编译。退出码 0 表示每一步都通过，其余是 1。

自己定的（计划没有写到的）：

- 测试只在定义 `DEBUG_X` 时跑。PlayMode 程序集不定义时本来就不编译。
- 每次把临时工程的 `Assets` 整个删掉重拷（`Plugins/Debugx`、`DebugxSettings`、`Tests`），`Library` 保留。只删带本脚本标记文件的目录，别的非空目录直接报错。
- 编译步骤前删 `Library/Bee` 与 `Library/ScriptAssemblies`，强制重编；否则复用的工程不重编，警告不再出现。
- 编译步骤除了查 `error CS`，还核对程序集是否真的编出来、只在 `DEBUG_X` 下编译的两个程序集是否随开关出现和消失。
- `DEBUG_X` 编译失败时不再启动跑测，两步直接记失败。
- 超时与中断只结束脚本自己启动的进程及其子进程（`taskkill /PID <pid> /T`）。
- 工作目录不加锁，同一个 `-WorkDir` 不能同时跑两份（脚本开头有 `shortcut:` 注释）。

与计划的出入：

- `CLAUDE.md` 只在“仓库结构”加了 `Tools~/` 一行，指向脚本开头的注释。“测试 / 运行”的用法说明**没有写上**：写入时被 Claude Code 的 auto mode 权限检查拦下，没有换办法绕过。用户 2026-12-23 定为不写，因为“仓库结构”那一行已经指向脚本开头的说明。当时打算加的文字：

  > **一键编译与跑测**（编辑器开着本仓库时也能跑，只打开仓库外的临时工程）：`powershell -ExecutionPolicy Bypass -File Tools~\compile-and-test.ps1`。在 2022.3.62f3 与 6000.3.28f1 上并行跑不定义 / 定义 `DEBUG_X` 的编译、EditMode、PlayMode，有失败退出码非 0。参数：`-Version`、`-WorkDir`（默认 `<仓库所在盘>\dbxv`）、`-EditorRoot`、`-TimeoutMinutes`。改了 `DebugxDll~/` 要先重建 DLL 并拷回；同一个工作目录不能同时跑两份。

- 插件本身和发布内容没有变化，所以没改 CHANGELOG 与三语 README。

## 测试结果

2026-12-23，本机，仓库的编辑器开着。

第一遍（工作目录不存在，从头导入），总用时 60 秒，退出码 0：

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\2022.3.62f3\logs\compile-nodefine.log
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （15 秒）
         日志：F:\dbxv\2022.3.62f3\logs\compile-debugx.log
  [通过] EditMode  通过 68 / 失败 0 / 跳过 0 / 无结论 0  （9 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 5 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （18 秒）
         日志：F:\dbxv\6000.3.28f1\logs\compile-nodefine.log
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （11 秒）
         日志：F:\dbxv\6000.3.28f1\logs\compile-debugx.log
  [通过] EditMode  通过 68 / 失败 0 / 跳过 0 / 无结论 0  （9 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 5 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 60 秒）
```

第二遍（复用临时工程）：全部通过，条数相同，总用时 54 秒。工程很小，复用省下的时间有限。脚本定稿后（只加了开头注释）又跑过一遍：全部通过，55 秒。

主会话核对时改成每个版本两个工程并行（原来四步排队，一遍 55 秒）。改完在当前代码上重跑：两个版本四步全部通过，条数相同，50 秒，其中包含新工程的首次导入，且同时在跑下面的失败路径。再用改坏的拷贝跑 6000.3.28f1：退出码 1，不定义 `DEBUG_X` 的编译通过，定义的那步打印出 `CS0029` 原文，两步跑测记失败。

失败路径。在仓库的拷贝 `F:\dbxv-copy` 里改、用拷贝里的脚本跑，仓库本身没动：

- 改坏一个测试（同时删掉 `ServerCheckTests.cs`、加一条 `#warning`）：退出码 1，两个版本都指出用例；删掉的测试文件在临时工程里也消失了（68 → 64 条）。

  ```
  [失败] EditMode  通过 63 / 失败 1 / 跳过 0 / 无结论 0  （9 秒）
         Unity 退出码 2
         测试结果 Failed(Child)
         失败用例：DebugxLog.Tests.ConsoleTextUtilTests.ShortOrNull_ReturnsInputUnchanged —— Expected: not null | But was:  null
  ```

- 在只随 `DEBUG_X` 编译的 `DebugxRuntimeConsole.cs` 里加一处编译错误：退出码 1；无 `DEBUG_X` 的编译仍通过，警告在复用的工程里照样打印。

  ```
  [失败] 编译（DEBUG_X）  错误 1 / 警告 1  （7 秒）
         Unity 退出码 1
         编译错误 1 条
         没有编出程序集 DebugxLog.Console.Runtime.UI
         没有编出程序集 Debugx.Tests.PlayMode
         Assets\Plugins\Debugx\Runtime\ConsoleUI\DebugxRuntimeConsole.cs(392,34): error CS0029: Cannot implicitly convert type 'string' to 'int'
         Assets\Plugins\Debugx\Runtime\DebugxManager.cs(230,10): warning CS1030: #warning: 'dbx-verify 故意加的警告'
  [失败] EditMode    （0 秒）
         未运行：DEBUG_X 编译失败
  [失败] PlayMode    （0 秒）
         未运行：DEBUG_X 编译失败
  ```

其他边界，都返回 1：超时（`-TimeoutMinutes 0.05`，进程已结束，没有留下本脚本的 Unity）；版本或 `-EditorRoot` 找不到；`-WorkDir` 在仓库内；目标目录非空且不是本脚本建的（里面的文件没有被动）。

**验收**：用户 2026-12-23 确认通过。这一项是脚本，没有要在界面上看的。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 脚本是；`CLAUDE.md` 的用法说明没有写，用户 2026-12-23 定为不写（见“实际做法”） |
| 会改的文件与实际一致 | 一致 |
| 测试通过 | 见“测试结果” |
| 代码审查 | 开发会话自查（误判成功的路径：残留结果、没启动、超时、没有 xml、零用例通过、没真正编译、宏没切换）；主会话通读脚本并重跑核对 |
| 回滚可行 | 删掉 `Tools~/`，还原 `CLAUDE.md` 那一行 |

## 已知限制

- 只编译编辑器环境：`#if !UNITY_EDITOR` 里的代码（如 Windows 包的日志目录探测）不会被编译到，要打包才能发现错误。
- 不重建 `DebugxLog.dll`：改了 `DebugxDll~/` 要先重建并拷回。
- Ctrl+C 中断时结束子进程的逻辑没有实测。
- 临时工程 `F:\dbxv` 会保留（约 74 MB），要从头导入时手动删掉。

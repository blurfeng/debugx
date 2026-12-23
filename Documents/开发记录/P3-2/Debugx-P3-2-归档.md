# Debugx P3-2 运行中启用与可见性接口 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Console】 P3-2 游戏内 Console 运行中启用与可见性接口”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

## 计划（原文）

- **现状**：`RuntimeConsoleEnabled` 只在启动时读一次，打包版默认关闭，真机上运行中打开要重启才生效；Console 没创建时 `SetVisible` 什么都不做；游戏不知道面板开没开，没法屏蔽自己的输入。
- **改法**：都加在 `DebugxRuntimeConsole` 上，是公开接口，发布后收不回。
  - `SetVisible(true)`：还没有 Console 时先创建再显示。`RuntimeConsoleEnabled` 仍只决定启动时要不要自动创建。启用之前的日志没有采集，README 写明。
  - `static bool IsVisible`：面板是否开着。
  - `static event Action<bool> VisibilityChanged`：只在真的变化时触发；Console 被停用或销毁也算关上。订阅者抛异常不能影响 Console。
- **约束**：`RuntimeConsoleEnabled` 在 `Debugx` 程序集里，引用不到 Console 的界面程序集，不能在它的 setter 里创建。关闭域重载时，静态事件与状态不能带进下一次运行。这个程序集只在 `DEBUG_X` 下编译，示例代码要包 `#if DEBUG_X`。
- **文件**：`DebugxRuntimeConsole.cs`；三语 README。
- **测试**：PlayMode 测运行中创建、事件次数与参数、停用与销毁、订阅者抛异常、找不到 PanelSettings。

## 实际做法

公开接口只加了计划里的两个，都在 `DebugxRuntimeConsole` 上：`static bool IsVisible`、`static event Action<bool> VisibilityChanged`。`SetVisible` 的签名没变。

- **运行中创建**：创建的代码从 `Bootstrap` 里拆成 `Create()`，`SetVisible(true)` 在没有 Console 时也调用它。不读也不改 `RuntimeConsoleEnabled`。编辑模式下和游戏退出时不创建。
- **触发事件**：快捷键、手势、悬浮按钮、关闭按钮、`SetVisible` 都经过 `SetPanelVisible`；停用、销毁、重新启用经过 `OnDisable` ／ `OnEnable`。这三处最后都调用 `ReportVisibility()`，它拿 `IsVisible` 与上次告诉订阅者的值比较，不同才触发。
- **订阅者抛异常**：逐个调用，各自接住并用 `Debug.LogException` 报出来，后面的照样收到。
- **订阅者里又调 `SetVisible`**：等所有人都收到当前这次之后，再发新的变化。一直互相改回时，最多发 5 轮，第 5 轮里不再理会他们的调用，并打一条警告。最后停在最初要求的状态，所有人收到的也是这个状态。
- **找不到 PanelSettings**：不抛异常，`IsVisible` 仍是 false，不触发事件，提示每次运行只打一条。
- **关闭域重载**：在 `SubsystemRegistration` 时清掉订阅者和状态。
- **冒烟脚本**：先按原来的检查，再把 `RuntimeConsoleEnabled` 关掉、销毁 Console、调用 `SetVisible(true)`，确认真包里能创建出来、有界面、收得到新日志。

文件：`Runtime/ConsoleUI/DebugxRuntimeConsole.cs`；`Assets/Tests/PlayMode/DebugxRuntimeConsoleVisibilityTests.cs`（新增）；`Tools~/smoke/SmokeTest.cs`；CHANGELOG；三语 README。

## 实测发现：太早创建的 Console 会丢

在 2022.3 的打包版里，早于 `BeforeSceneLoad` 创建的物体（包括设了 `DontDestroyOnLoad` 的）会在加载首个场景时被销毁。编辑器和 6000.3 没有这个问题。最初的写法在这种情况下，最后只剩自动创建的那个、而且是关着的；`RuntimeConsoleEnabled` 关着时则一个都没有。

现在记住最近一次 `SetVisible` 的要求，`BeforeSceneLoad` 时发现 Console 没了就重建并打开。

用临时工程打包实测：两个版本，在 `SubsystemRegistration`、`AfterAssembliesLoaded`、`BeforeSplashScreen`、`BeforeSceneLoad`、首个场景的 `Awake` 里各调用一次 `SetVisible(true)`，`RuntimeConsoleEnabled` 开与关各一遍。共 20 种，都只有一个 Console，面板都开着。

另在临时工程的编辑器里（两个版本）关掉域重载，连续进两次 Play：第二次没有收到上一次的订阅，退出后没有残留物体。

## 与计划的出入

- 计划没有提到太早创建会丢，见上一节。
- 计划外改了 `Tools~/smoke/SmokeTest.cs`（任务说明里要求能加就加）。

## 自己定的事项

| 事项 | 定的做法 | 原因 |
|---|---|---|
| 停用后重新启用 | 恢复到停用前的开关状态，事件依次是 false、true | 原来就是这样，手动验证清单第 14 项也按它验过 |
| Console 停用期间调用 `SetVisible` | 只记下来，重新启用后生效；`IsVisible` 仍是 false | 物体是谁停用的就由谁启用，不替他激活 |
| 面板已经开着时再 `SetVisible(true)` | 什么都不做 | 原来会把列表滚回底部，每帧调用时没法往上翻。写进了 CHANGELOG |
| 互相改回的上限 | 5 轮 | 取奇数，最后停在最初要求的状态 |
| 游戏退出时 | 开着的面板照样触发一次 false | 计划写“销毁也算关上”；README 示例里写了要退订 |

## 测试结果

2026-12-23，本机。新增 PlayMode 7 条：运行中创建与重复调用（含之后再执行自动创建）、停用与销毁与重新启用、订阅者抛异常、回调里再次开关、找不到 PanelSettings、太早创建后丢失、订阅不带到下一次运行。

改之前没有这两个接口，新测试编译不过，所以没法直接看“改前失败”。改用临时副本：把 7 处关键逻辑一起改坏再跑，7 条全部失败。

三份 README 里的示例代码在两个版本上编译通过（有 `DEBUG_X`）。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （1 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （26 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （4 秒）
         日志：F:\dbxv\2022.3.62f3-build\logs\run.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] EditMode  通过 153 / 失败 0 / 跳过 0 / 无结论 0  （36 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 24 / 失败 0 / 跳过 0 / 无结论 0  （28 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\build.log
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （3 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （28 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\compile-debugx.log
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （29 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\build.log
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （5 秒）
         日志：F:\dbxv\6000.3.28f1-build\logs\run.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] EditMode  通过 153 / 失败 0 / 跳过 0 / 无结论 0  （40 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 24 / 失败 0 / 跳过 0 / 无结论 0  （27 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 72 秒）
```

**验收**：[P3 验收清单](../P3-验收清单.md)第 9 步通过，由 AI 用真的鼠标键盘操作；用户 2026-12-23 确认通过。真机的第 19 步留到 P4-R。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是，出入见上 |
| 会改的文件与实际一致 | 多出测试、冒烟脚本、CHANGELOG |
| 测试通过 | 见“测试结果” |
| 公开接口 | 只加了 `IsVisible` 与 `VisibilityChanged` |
| 高频路径的开销 | 没有每帧的新开销；只在开关时比较并通知 |
| 回滚可行 | 还原本项提交 |

## 已知限制

- 2022.3 打包版里太早调用时，丢掉的那个 Console 收到的几条日志也没了。那时已经订阅的人可能依次收到 true、false、true。
- 在 `SubsystemRegistration` 里订阅的可能被清掉（同一时机的先后不确定）。XML 注释写明最早从 `BeforeSceneLoad` 起订阅。
- `SetVisible(true)` 之后 `IsVisible` 立刻是 true，但新建的界面要到下一帧左右才显示出来。
- 订阅者若用停用、启用 Console 物体的办法互相改回，也只处理 5 轮，不会死循环；但这种极端情况下，订阅者最后收到的值可能与 `IsVisible` 不同。
- IL2CPP、手机真机、新 Input System 没有测。快捷键与手势没有真按过，只确认它们调用的是同一个方法。

## 执行中的情况

- 没有操作被权限检查拦下。
- 用户的编辑器里只执行了 `AssetDatabase.Refresh()` 和读取状态，没有进 Play，没有清空 Console，没有改偏好、窗口和场景。

## 要用户手动看的步骤

1. 在 `Debugx Console -> Editor` 面板关掉“启用游戏内 Console”。
2. 把 README“运行中打开与屏蔽游戏输入”里的示例挂到场景里的物体上，`gameInput` 指向任意一个组件；另写一个按键，按下时在 `#if DEBUG_X` 里调用 `DebugxRuntimeConsole.SetVisible(true)`。
3. 进 Play，按该键：面板出现，`gameInput` 被取消勾选，列表里没有按键之前的日志。
4. 分别用反引号键、右上角 X、悬浮按钮开关几次：`gameInput` 每次都跟着变。
5. 面板开着时在 Hierarchy 里停用 `DebugxRuntimeConsole` 物体：`gameInput` 恢复；再启用：面板回来，`gameInput` 又被关掉。
6. 真机：不设 `RuntimeConsoleEnabled`，打带 `DEBUG_X` 的包，用自己的按钮调用 `SetVisible(true)`，不重启就能打开。

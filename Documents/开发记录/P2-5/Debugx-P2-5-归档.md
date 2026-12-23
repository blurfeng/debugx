# Debugx P2-5 生成成员 Key 常量 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P2 功能优化）
- 需求单号：无
- 档位：〔Medium〕
- 分支 / 提交：`dev`；“【Editor】 P2-5 生成成员 Key 常量 DebugxLogger.Keys”
- 完成日期：2026-12-23
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

## 计划（原文）

- **改法**：生成器多输出一个嵌套静态类，可以写 `Debugx.SetMemberEnable(DebugxLogger.Keys.Blur, false)`，不用再写魔法数字。常量名沿用该成员去重后的方法后缀，两边一致。
- **约束**：常量名没有 `Log` 前缀，会遇到方法名没有的问题：签名是 C# 关键字（如 `class`）时要加 `@`；签名是 `Keys` 时会与外层类同名，编译不过，要改名。
- **文件**：`DebugxLoggerCodeGenerator.cs`。与 P2-4 改同一个文件，排在它后面做。
- **测试**：`LoggerCodeGeneratorTests` 补正常、关键字、`Keys`、重名四种签名；在临时工程里确认生成的文件能编译。

## 实际做法

- 生成器在 `DebugxLogger` 末尾多输出嵌套静态类 `Keys`，每个有专属方法的成员一个 `public const int`，含预设成员 `Normal`（-1）、`Master`（-2）。方法部分的文本和顺序不变。
- `GenerateMemberMethods` 改为返回去重后的方法后缀（没生成方法时返回 `null`），常量直接用这个后缀命名。
- 签名是 `Keys` 时只给常量改名为 `Keys_2`，已被别的成员占用就顺延到 `Keys_3`……；`LogKeys` 方法名不变。主动生成时打一条改名警告，编辑器加载时的那次不打。
- 所有常量名统一加 `@`，不维护关键字表。`@Blur` 与 `Blur` 是同一个标识符，实测引用时两种写法都不受影响。

自己定的（计划没写）：

- `Keys` 类里用 `#pragma warning disable 108`：签名与 `object` 的方法同名（如 `ToString`、`Equals`）时，常量会隐藏继承成员、产生 CS0108 警告。方法名有 `Log` 前缀，所以以前没有这个问题。
- 提交标题的标签用 `【Editor】`。

文件：`Assets/Plugins/Debugx/Editor/DebugxLoggerCodeGenerator.cs`；`Assets/Tests/Editor/LoggerCodeGeneratorTests.cs`；`Assets/DebugxSettings/DebugxLogger.cs`（生成器重新生成）；`Assets/Plugins/Debugx/CHANGELOG.md`；三语 README；`CLAUDE.md`。

## 测试结果

2026-12-23，本机。新增 EditMode 1 条：正常、C# 关键字、`Keys`、重名签名，外加 `Keys_2` 已被占用的情形。

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （22 秒）
         日志：F:\dbxv\2022.3.62f3-nodefine\logs\compile-nodefine.log

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （21 秒）
         日志：F:\dbxv\2022.3.62f3\logs\compile-debugx.log
  [通过] EditMode  通过 118 / 失败 0 / 跳过 0 / 无结论 0  （16 秒）
         日志：F:\dbxv\2022.3.62f3\logs\editmode.log
  [通过] PlayMode  通过 6 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\2022.3.62f3\logs\playmode.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （18 秒）
         日志：F:\dbxv\6000.3.28f1-nodefine\logs\compile-nodefine.log

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （18 秒）
         日志：F:\dbxv\6000.3.28f1\logs\compile-debugx.log
  [通过] EditMode  通过 118 / 失败 0 / 跳过 0 / 无结论 0  （13 秒）
         日志：F:\dbxv\6000.3.28f1\logs\editmode.log
  [通过] PlayMode  通过 6 / 失败 0 / 跳过 0 / 无结论 0  （10 秒）
         日志：F:\dbxv\6000.3.28f1\logs\playmode.log

结果：全部通过（总用时 52 秒）
```

特殊签名的编译验证（仓库副本，工作目录 `F:\dbxv-p25`）：配置里加 `class`、`Keys`、第二个 `Blur`、`ToString` 四个成员，用 2022.3 调生成器，得到 `@class`、`@Keys_2`、`@Blur_2`、`@ToString`。把生成文件放回副本，加一个引用全部常量、调 `SetMemberEnable` 和 `LogKeys` 的测试，两个版本编译零错误零警告，EditMode 各 119 条全过。

在用户的 2022.3 编辑器里：

- `AssetDatabase.Refresh()` 后新生成器已编译进去，但等了约 40 秒生成文件仍没有变化（编辑器在后台，推测加载时的 `delayCall` 没有执行，未查实），于是直接调用了 `GenerateDebugxLoggerClass()`。`git diff` 只新增 `Keys` 类。
- 之后强制重载一次脚本域，再手动调 `GenerateOnEditorLoad()`，文件修改时间不变；Console 里没有错误和警告。
- 没有改任何设置，没有在这个编辑器里跑测试。

**验收**：[P2 验收清单](../P2-验收清单.md)第 9 步：常量能编译，打出的日志归属正确；IDE 的提示没有看。用户 2026-12-23 确认通过。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是；多了 `#pragma warning disable 108`（见“实际做法”） |
| 约束：关键字、`Keys` | 已处理，并在副本里编译验证 |
| 常量名与方法后缀一致 | 是（`Keys` 除外，按要求改名） |
| 会改的文件与实际一致 | 计划写了生成器与测试；另有生成文件与文档 |
| 测试通过 | 见“测试结果” |
| 回滚可行 | 还原本项提交即可 |

## 已知限制

- 签名是 `Keys` 的成员，常量名依赖其他成员的名字：以后新增一个叫 `Keys_2` 的成员，它会变成 `Keys_3`。
- 加载脚本时自动生成的实际触发没有在本次观察到（见上）。

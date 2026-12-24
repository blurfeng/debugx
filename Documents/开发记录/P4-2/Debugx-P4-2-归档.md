# Debugx P4-2 统一语言、名称与配色 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P4 界面与体验优化）
- 需求单号：无
- 档位：〔High〕
- 分支 / 提交：`dev`；“【Console】 P4-2 四处界面统一语言、名称与配色”
- 完成日期：2026-12-24
- 上线状态：未发布，记在 CHANGELOG 的 `## [Unreleased]`；未改 DLL

## 计划（原文）

- **现状**：
  - 语言有三套：Editor Console 有自己的开关，默认英文，放在 Editor 面板最下面；设置页跟随系统语言，但只翻译说明文字，字段名一直是英文；游戏内 Console 只有英文。
  - 设置页有 11 条 tooltip 只有中文（9 个 `DebugxStaticData.ToolTip*`，加成员的 `Header` 与 `Color`），英文系统上看到的也是中文，README 却让用户靠 tooltip 了解字段。
  - 名称不统一：菜单写 `DebugxConsole`，窗口标题写 `Debugx Console`；游戏内的 `Members` 弹层只管显示，`Settings` 弹层里的 `Members` 管真正的打印，都是一排勾选框，分不出来；最低级别在游戏内写 `Log+` ／ `Warn+` ／ `Error`，设置页写 `Log` ／ `Warning` ／ `Error`。
  - 语言按钮只写 `EN`，分不清是当前语言，还是点了要切到的语言。
  - 普通日志的图标是近白色，浅色皮肤下几乎看不见（P4-1 发现）。
  - Editor Console 每次关窗都会存下语言，没选过的人也存着“英文”，分不清是不是用户选的（P4-1 发现）。
- **前置**：无（P4-1 已通过）。
- **改法**：
  - **语言**：在编辑器程序集里加一个内部的语言设置（跟随系统 ／ 中文 ／ English），存在本机的偏好里，三处界面都读它，改了立即重画。`DebugxStaticData.IsChineseSimplified` 是公开的只读字段，留着不动，界面代码不再用它。
  - **迁移**：读到旧键 `LangChinese` 为真时设成中文，否则跟随系统；只迁移一次，旧键留着。
  - **文字表**：三处编辑器界面的文字集中到一个内部的双语表，照设计书第 6 节；每条中英文都要有。`DebugxStaticData.ToolTip*` 是公开常量，留着不再用。
  - **配色**：共享层 `Runtime/Console/` 加一个公开的静态类放两个 Console 共用的颜色与成员颜色换算（设计书第 3 节）。两个 Console 与设置页的旧样式常量，能指过来的指过来。
  - **语言入口**：Preferences 加“界面”一组。Console 现有的语言按钮先换成下拉，P4-4 再挪进齿轮。
  - 这一项只换名称、语言与颜色，不动布局。工具栏固定宽度放不下新名称时，先加宽，P4-4 会换成按文字量宽度。
- **文件**：新增语言与文字表（`Editor/`）、共用颜色（`Runtime/Console/`）；`DebugxConsoleWindow*.cs`、`DebugxConsoleStyle.cs`、`DebugxRuntimeConsoleStyle.cs`、`DebugxProjectSettingsProvider.cs`、`DebugxPreferencesProvider.cs`、`DebugxStaticDataEditor.cs`、`GUILayoutEx.cs`、`DebugxProjectSettingsAssetIns.cs`；CHANGELOG 与三语 README。
- **测试**：
  - 自动：文字表每条都有中英文；旧偏好的三种情况（真、假、没有）迁移正确且只迁移一次；成员颜色换算后的对比度，遍历全部色相，标签不低于 5、正文不低于 4.5。
  - 要跟着改：`ConsoleSmallFeaturesTests`、`ConsoleSearchOptionsTests` 里调用 `ToggleLanguage` 与比较英文、中文字样的几条；`ConsoleWindowTestBase` 的偏好键列表。
  - 手动：两种语言、两种皮肤下四处界面各看一遍，字段名不截断。
- **开发时定**：普通日志图标调深用 `Image.tintColor`，两个版本都要看过。

## 实际做法

### 语言

- 新增 `Editor/DebugxEditorLanguage.cs`（内部类）：跟随系统 ／ 中文 ／ English，存在 `Debugx.Language`，本机所有工程共用。改了就触发 `Changed` 并重画所有视图，三处界面立即换。
- “跟随系统”照旧用 `DebugxStaticData.IsChineseSimplified` 判断。界面代码不再直接读它。
- 迁移在第一次读这个设置时做一次：旧键 `Debugx.Console.LangChinese` 为真设成中文，否则跟随系统。旧键不删。
- 语言入口两处：Preferences 的“界面”，Console 的 Editor 面板（原来的 `EN` 按钮换成下拉）。

### 文字

- 新增 `Editor/DebugxEditorText.cs`：每条一个 `UiText(中文, English)` 字段，用的地方当字符串用。后面的项直接往里加字段。
- Editor Console、两个设置页、确认框、缺宏提示、配置资源的 Inspector 提示、`Tools > Debugx` 的覆盖确认框都从这张表取。
- 名称照设计书第 6 节。设置项 tooltip 的第一行是代码里的名字。
- 丢弃提示分两种：只有缓冲满了丢的写“最旧的 N 条（最多保留 M 条）”，有新来就丢掉的写“N 条”。为此留存数据多存了一个 `droppedNew`。

### 配色

- 新增公开类 `ConsoleColorUtil`（`Runtime/Console/`），三个方法：`MemberTag`、`MemberSwatch`、`MemberText`。第二个参数是“是不是深色底”，游戏内一直传 `true`。后面怎么用：P4-5 的标签、正文、色块，P4-6 的同样几处，P4-7 的表格色块。
- 只在编辑器用的颜色（次要文字、出错文字、分隔线、正在过滤的按钮字、图标调深）放在 `DebugxConsoleStyle` 的内部属性里，随皮肤变。
- 浅色皮肤下普通日志的图标乘 `#666666`（列表行与计数按钮），选中行上用原色。
- 网络按钮正在过滤时文字变蓝。
- 设置页的绿色、黄色按钮改回默认样式，只有删除成员是红色。
- 游戏内：`Members` 弹层的色块改用 `MemberSwatch`。

### 游戏内的文字（不动布局的部分）

改了：`Printing & settings`、`Print logs`、`Print member logs`、`Print only (0=off)`、`Print from`、`Logs to keep`、`Log files`、`Copy path`、`Debugx only`。

没改，留给 P4-6：`Time`、`Net: …`、`Stack`、`Settings`、`Buffer` 小标题、`Log+` ／ `Warn+`。前三个改长了会影响工具栏换行。

### 截图脚本

`Tools~/ui-shots.ps1` 与 `Tools~/ui-shots/UiShots.cs`，只给开发用。

```powershell
powershell -ExecutionPolicy Bypass -File Tools~\ui-shots.ps1 [-Version 6000.3.28f1] [-Out <目录>] [-Only console,preferences]
```

- 画面：`console`、`console-panel`、`projectsettings`、`preferences`。加画面就在 `Views` 里加一项。
- 两个版本并行，一共 32 张，约 1 分钟。文件名是 `版本-画面-皮肤-语言-宽x高.png`。
- 实际试出来的三件事，后面改脚本要知道：
  - 只设 `skinIndex` 只换 UI Toolkit 控件，IMGUI 与窗口底色不换。要设完重载脚本，所以每种皮肤跑一遍。
  - 设 `skinIndex` **会写本机共用的 `UserSkin` 偏好**，和任务说明里“只影响当前进程”不一样。脚本启动前记下、结束后原样放回。
  - 插件自己会在延迟回调里重新生成 `DebugxLogger`，引起脚本重载。脚本开头锁住重载。
- 那个注册表键的值很多，列出全部会卡几分钟，只按值名读写。
- 缩放大于 100% 没做：`pixelsPerPoint` 只读，能改缩放的只有 Unity 共用的 `CustomEditorUIScale` 偏好。

## 截图

2022.3，浅色、中文：

![](console-light-zh.png)

2022.3，深色、中文，展开 Editor 面板：

![](console-panel-dark-zh.png)

2022.3，浅色、中文，项目设置：

![](projectsettings-light-zh.png)

6000.3，深色、英文，Preferences：

![](preferences-dark-en-u6.png)

32 张都看过：两种语言、两种皮肤、两个版本下字段名没有截断。浅色皮肤下成员日志的正文仍然偏淡，是 P4-5 的内容。

## 新增的公开接口

- `DebugxLog.Console.ConsoleColorUtil`：`MemberTag(Color, bool, out Color, out Color)`、`MemberSwatch(Color, bool)`、`MemberText(Color, bool)`。

原有公开成员没有删改。

## 与计划、设计书的出入

- 设计书不用改。
- 脚本换皮肤的办法和任务说明不同，见上面“截图脚本”。

## 自己定的事项

- `DebugxConsoleStyle` 的 `TimestampColor`、`HintColor`、`SearchErrorColor`、`ToolbarDividerColor`、`DetailDividerColor` 因为公开过而保留，窗口不再读它们。改过这几个值的人会发现不生效。
- 共用颜色类只放成员颜色换算。网络标签、提示条、选中行的颜色，等 P4-4 ~ P4-6 两边都用到时再加。
- “堆栈：仅脚本”改叫“堆栈里的内部调用”后，勾选的意思反过来了（勾上是显示）。偏好键与默认行为不变。
- 网络按钮照设计书写 `Server` ／ `Client`，过滤时变蓝，蓝色提前在这一项做了。
- 三个重置与几个操作按钮改用设计书 10.1 里菜单项的名字。
- Preferences 的 `Reset to Default` 仍叫“重置到默认值”，没有叫“全部还原”：它回到插件内置的值，不是项目的值（P4-7 改）。
- 设置页标签列宽 240，首行（自动保存）不加宽。
- “只打印一个成员”现在还是数字框，名字里写明“0 为不限”。

## 测试

新增 `Assets/Tests/Editor/EditorLanguageTests.cs`，9 个用例：文字表每条中英文都有且占位符一致；旧键真、假、没有三种迁移且只迁移一次；跟随系统；改语言时开着的窗口立即换、关掉的窗口退订；全部色相下标签对比度不低于 5、正文不低于 4.5；灰色成员仍是灰色。

跟着改的：`ConsoleWindowTestBase`（语言换成测试自己的前缀、固定英文）、`ConsoleSearchOptionsTests`、`ConsoleSmallFeaturesTests`（新名称、网络按钮颜色、两种丢弃提示）。

改之前这些用例编译不过或断言不成立。

`compile-and-test.ps1 -Build`，2026-12-23，本机：

```
==================== 汇总 ====================

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （23 秒）
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （26 秒）
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （1 秒）

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （22 秒）
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （27 秒）
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （2 秒）

Unity 2022.3.62f3  （工程：F:\dbxv\2022.3.62f3）
  [通过] EditMode  通过 325 / 失败 0 / 跳过 0 / 无结论 0  （69 秒）
  [通过] PlayMode  通过 32 / 失败 0 / 跳过 0 / 无结论 0  （27 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-nodefine）
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0  （17 秒）
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0  （23 秒）
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个  （3 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1-build）
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0  （17 秒）
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0  （27 秒）
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个  （5 秒）

Unity 6000.3.28f1  （工程：F:\dbxv\6000.3.28f1）
  [通过] EditMode  通过 327 / 失败 0 / 跳过 0 / 无结论 0  （67 秒）
  [通过] PlayMode  通过 32 / 失败 0 / 跳过 0 / 无结论 0  （23 秒）

结果：全部通过（总用时 101 秒）
```

## 要手动看的

1. 打开 Debugx Console。原来存着英文的会改为跟随系统，中文系统上变成中文。
2. 在 `Preferences > Debugx` 的“界面”里换语言：Console 与两个设置页马上一起换。
3. 换成浅色皮肤：普通日志的图标、时间列看得清。
4. 两个设置页：字段名看得懂、没有截断，tooltip 第一行是代码里的名字。
5. Play 中打开游戏内 Console 的 `Settings`：标题与开关是新名称。

下拉框、确认框、右键菜单用真鼠标点一遍。

**验收**：[P4 验收清单](../P4-验收清单.md)第 18、19 步通过，由 AI 用真的鼠标键盘操作；用户 2026-12-24 确认通过。

## 已知限制

- 游戏内 Console 的成员日志正文颜色还没换算（P4-6），Editor Console 的也没有（P4-5）。
- 编辑器里换皮肤后，列表行图标的深浅要到下一次刷新才跟着换；设置页折叠框的底色要等脚本重载（原有行为）。
- 配置资源自带 Inspector 里的字段 tooltip 仍只有中文（`[Tooltip(DebugxStaticData.ToolTip…)]`），不在四处界面里。
- 截图脚本不支持缩放大于 100%。中途强行杀掉脚本进程时，编辑器主题偏好可能没放回，去 `Preferences > General` 改回即可。脚本用带界面的方式启动临时工程，Unity 可能把它记进最近打开的工程。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 是 |
| 公开接口 | 只有新增 |
| 升级兼容 | 旧语言偏好迁移一次，旧键保留；其余偏好键照旧；留存日志的旧格式读得出来 |
| 性能 | 高频路径只多一次图标调色判断，深色皮肤下直接跳过；颜色换算还没接到列表上 |
| 测试通过 | 见“测试” |
| 回滚可行 | 还原本项提交 |

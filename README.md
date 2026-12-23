![](Documents/debugx.png)

<p align="center">
  <img alt="GitHub Release" src="https://img.shields.io/github/v/release/blurfeng/debugx?color=blue">
  <img alt="GitHub Downloads (all assets, all releases)" src="https://img.shields.io/github/downloads/blurfeng/debugx/total?color=green">
  <img alt="GitHub Repo License" src="https://img.shields.io/badge/license-MIT-blueviolet">
  <img alt="GitHub Repo Issues" src="https://img.shields.io/github/issues/blurfeng/debugx?color=yellow">
</p>

<p align="center">
  🌍
  中文 |
  <a href="./README_EN.md">English</a> |
  <a href="./README_JA.md">日本語</a>
</p>

<p align="center">
  📥
  <a href="#使用-upm">安装</a> |
  <a href="#下载安装包">下载</a>
</p>

# Debugx - Unity 调试日志管理插件
Debugx 是一款面向 `Unity` 的调试日志扩展插件，开箱即用。它让你以**调试成员**（开发者 / 功能模块）为单位，对 `Debug.Log` 进行分类打印与管理，并可将日志输出到本地文件。  
在多人协作的项目中，所有人都用 `UnityEngine.Debug.Log()` 会让日志难以区分和管理；测试自己的功能时，也不希望被别人的日志干扰。Debugx 通过**成员分类 + 多级开关**，让每个人只关注自己的日志，互不干扰。  
所有打印方法都由宏 `DEBUG_X` 控制：添加宏即启用；发布时移除宏，即可让全部日志调用在**编译期**消失，做到 Release 零开销、零残留。  
借助自动生成的成员专属方法（如 `DebugxLogger.LogBlur("...")`）与封装的 `DebugxLog.dll`，你可以在无需记忆 Key 的同时，双击控制台日志直达业务调用处，而非跳进插件内部。  
此外，Debugx 内置了 **Debugx Console** 日志查看器（编辑器窗口 + 游戏内运行时叠层），让你以成员为单位过滤、查看日志，替代对 Unity 原生 Console 的依赖。

![](Documents/overview.png)

## 📜 目录
- [简介](#简介)
  - [项目特性](#项目特性)
- [💻 环境要求](#-环境要求)
- [🌱 快速开始](#-快速开始)
  - [1.安装插件](#1安装插件)
  - [2.添加 DEBUG_X 宏](#2添加-debug_x-宏)
  - [3.配置调试成员](#3配置调试成员)
  - [4.在代码中打印日志](#4在代码中打印日志)
- [⚙️ 配置指南](#-配置指南)
  - [配置界面与 Tooltip](#配置界面与-tooltip)
  - [ProjectSettings 项目设置](#projectsettings-项目设置)
  - [Preferences 用户偏好设置](#preferences-用户偏好设置)
- [✍️ 在代码中打印日志](#-在代码中打印日志)
  - [打印方法](#打印方法)
  - [预设成员与 Key](#预设成员与-key)
  - [运行时开关](#运行时开关)
- [🎛️ Debugx Console 日志控制台](#-debugx-console-日志控制台)
  - [编辑器窗口](#编辑器窗口)
  - [工具栏与过滤](#工具栏与过滤)
  - [列表与详情面板](#列表与详情面板)
  - [齿轮菜单](#齿轮菜单)
  - [游戏内运行时叠层](#游戏内运行时叠层)
- [🧩 DebugxManager 管理器](#-debugxmanager-管理器)
- [⚠️ 注意事项](#-注意事项)

## 简介
使用 Debugx，你可以在多人协作的项目中，以调试成员为单位对日志进行分类打印和统一管理，避免所有人的 `Debug.Log` 混在一起难以辨认。  
Debugx 在 `ProjectSettings` 和 `Preferences` 中分别提供了配置界面：`ProjectSettings` 中的配置影响**整个项目**；`Preferences` 中的用户配置**仅影响你的本地环境**，不会波及项目和其他开发者。此外，`Debugx Console` 是内置的日志查看器（编辑器窗口 + 游戏内运行时叠层），用于查看、过滤日志，并在项目**运行时**管理打印开关。  
所有面向业务的打印方法均标记了 `[Conditional("DEBUG_X")]`，因此在没有 `DEBUG_X` 宏时，这些调用会在编译期被整体剔除，不会产生任何运行时开销。

### 项目特性
| 特性 | 描述 |
| --- | --- |
| 成员分类日志 | 以「调试成员」（开发者 / 模块）为单位分类打印，每个成员独立开关、签名、颜色，日志一目了然、互不干扰。 |
| 三级开关控制 | 项目级（`ProjectSettings`）、用户本地级（`Preferences`）、运行时级（`DebugxConsole` / 代码）三层开关，灵活组合。 |
| DEBUG_X 宏一键启停 | 所有打印方法均标记 `[Conditional("DEBUG_X")]`，移除宏即可让全部日志调用在编译期消失，Release 零开销、零残留。 |
| 自动生成成员方法 | 根据成员配置自动生成 `DebugxLogger.LogXxx()` 等专属方法，调用时无需记忆 Key，直接 `LogBlur("...")`。 |
| 精准堆栈定位 | 核心代码封装进 `DebugxLog.dll`，配合 `Logger` 命名与 `[HideInCallstack]`，双击控制台日志可直达业务调用处，而非插件内部。 |
| 本地日志输出 | 运行时自动记录日志到本地文件：编辑器输出到项目 `Logs/`，各平台输出到对应目录；可配置各级别堆栈跟踪、是否记录非 Debugx 日志等。 |
| 丰富的打印选项 | 支持时间戳、网络标记（Server / Client）、颜色、签名、Header；提供 `Log` / `LogWarning` / `LogError` 三档。 |
| 内置日志控制台 | `Debugx Console` 日志查看器，分**编辑器窗口**与**游戏内运行时叠层**两种形态：成员 / 类型 / 搜索多维过滤、折叠去重、时间戳、堆栈跳转、编译日志镜像，替代对原生 Console 的依赖。 |
| 编辑器友好 | 集成到 `ProjectSettings` 与 `Preferences`，字段带 Tooltip；自适应 Dark / Light 皮肤；界面按系统语言中英切换。 |

## 💻 环境要求
- `Unity 2022.3` 或更新的版本（更旧的版本未经测试）。
- 必须在项目中添加 `DEBUG_X` 宏以启用功能（见 [2.添加 DEBUG_X 宏](#2添加-debug_x-宏)）。
- 无任何第三方依赖。

## 🌱 快速开始
按你喜欢的方式安装插件，然后就可以按下面的步骤把 Debugx 添加到你的项目中。

### 1.安装插件
#### 使用 UPM
通过 UPM（Unity Package Manager）方式安装插件：
```
https://github.com/BlurFeng/Debugx.git?path=Assets/Plugins/Debugx
```
1. 复制上面的链接。
2. 打开 `Window -> Package Manager`。  
3. 点击窗口左上角的 `+` 号，选择 `Add package from git URL...`。  
4. 粘贴链接，点击 `Install` 将插件安装到你的项目中。  

#### 下载安装包
在 [Releases](https://github.com/blurfeng/debugx/releases) 页面下载最新的 `.unitypackage` 安装包，然后将其导入到你的项目中。  

### 2.添加 DEBUG_X 宏
没有定义宏 `DEBUG_X` 时，Debugx 什么都不会打印，要先加上：
1. 打开 `Window -> Debugx -> DebugxConsole`。
2. 点顶部黄色提示条上的 `为 Windows 添加…`（按钮上写的是当前平台），再确认。两个设置页顶部也有同样的提示条。
3. 等脚本编译完成，提示条消失。

只会加到当前平台，原有的宏不变；换到没有这个宏的平台时，提示条会再出现。改动在保存项目后写入 `ProjectSettings/ProjectSettings.asset`，要随项目提交。也可以自己在 `Project Settings -> Player -> Other Settings -> Scripting Define Symbols` 中添加。  
在项目发布时，移除宏 `DEBUG_X` 即可快速禁用 Debugx 的全部功能（相关调用会在编译期被剔除）。  
![](Documents/qs_macro_1.png)

### 3.配置调试成员
点 Debugx Console 里的 `配置成员…`（还没有日志时在列表中间，齿轮菜单里也有），或打开 `Editor -> Project Settings -> Debugx`，点**成员**右边的 `新增成员` 直接输入名称。想先试一下的话可以跳过这一步，预设成员 `Normal` 随时可用。  
每个成员拥有唯一的 `Key`、`Signature`（签名 / 名称）、颜色、开关等属性。**最重要的是成员的 `Key`**，它会在日志打印时用到，每个成员只需记住自己的 `Key` 即可。  
保存配置后，Debugx 会**自动生成**每个成员的专属打印方法（详见 [4.在代码中打印日志](#4在代码中打印日志)）。  
![](Documents/qs_member_1.png)

### 4.在代码中打印日志
现在你可以在代码中打印日志了。最快的试法：点 Debugx Console 列表中间的 `复制这行`，把 `DebugxLogger.LogNormal("Hello");` 贴进一个脚本，进入 Play，日志就会出现在 Debugx Console 里。

既可以使用**成员专属方法**（无需记忆 Key），也可以使用**通用方法**（需要传入 Key）：

```csharp
using DebugxLog;

// 成员专属方法（推荐，无需记忆 Key）。方法名由成员的 Signature 自动生成。
DebugxLogger.LogBlur("Hello from Blur.");
DebugxLogger.LogWarningBlur("Something looks off.");
DebugxLogger.LogErrorBlur("Something went wrong.");

// 通用方法（需要传入成员 Key）。
Debugx.Log(1, "Hello from key 1.");
Debugx.LogWarning(1, "Warning from key 1.");
Debugx.LogError(1, "Error from key 1.");
```

> [!TIP]
> `DebugxLogger` 类由插件根据成员配置**自动生成**。如果更新插件后 `DebugxLogger` 没有生成，或新增成员后没有对应方法，使用菜单 `Tools -> Debugx -> Regenerate DebugxLogger Class` 强制重新生成。

> [!TIP]
> 到这里 Debugx 已经可以正常工作了。若想深入了解各项配置与更多用法，请继续阅读下面的[配置指南](#-配置指南)与[在代码中打印日志](#-在代码中打印日志)。

## ⚙️ 配置指南
Debugx 的配置分为两处：`ProjectSettings`（影响整个项目）和 `Preferences`（仅影响你的本地环境）。以下主要讲解重要选项，更详细的说明可将鼠标悬停在各字段上查看 Tooltip（第一行是代码里的字段名）。

两个设置页与编辑器里的 Debugx Console 共用一个界面语言：默认跟随系统，可以在 `Preferences -> Debugx` 的**界面**里改为中文或 English，本机所有工程共用。三处界面能互相打开：两个设置页顶部有对方和 Console 的按钮，Console 的[齿轮菜单](#齿轮菜单)里有 `配置成员…`（项目设置）与 `我的设置…`（Preferences）。下文用中文界面的名称，括号里是代码里的名字。

### 配置界面与 Tooltip
将鼠标悬停在字段上时会显示 Tooltip，这能更好地帮助你熟悉 Debugx。由于可以通过 Tooltip 查看详细说明，这里不再逐项赘述。  
![](Documents/cfg_tooltip_1.png)

### ProjectSettings 项目设置
通过 `Editor -> Project Settings -> Debugx` 打开项目设置界面。项目设置会影响整个项目，当需要新增调试成员或调整全局默认行为时，在此处配置。  
![](Documents/cfg_projectsettings_1.png)

标题栏固定在页面顶部：
- **自动保存**：改完就写入配置资源，并重新生成 `DebugxLogger`。关着时，改动后会显示“有改动没保存”，点 `保存` 才写入；离开这一页时也会保存。
- **重置**：`重置开关与日志文件…`（也会重置每个成员的打印、最低级别与写上名称）、`只重置成员的开关…`、`还原预设成员…`（只动 `Normal` 与 `Master`）。都会先确认，也都能撤销。

配置资源被版本管理设为只读时，会先请版本管理签出；签不出就不写文件，页面上写明原因，改动留着，签出后再点 `保存`。页面最下面写着配置资源的路径，点一下会在 Project 窗口里定位到它。

#### 调试成员设置 Member
成员是一张表格，每行一个：颜色、名称、Key、打印、最低级别，都能直接看到，其中颜色、打印、最低级别可以直接改。**点一行，在表格下面编辑它的其余内容**，也可以删除。
- 最前面是**预设成员**（见 [预设成员与 Key](#预设成员与-key)），不能删除，名称与 Key 也不能改。其余是项目自己添加的成员。
- 拖动左边的把手调整顺序。成员有 8 个以上时，标题旁会出现搜索框，按名称或 Key 找；搜索时不能拖动。
- 名称与 Key 按回车或点到别处才生效。改 Key 时，归到这个成员的[成员规则](#成员规则-member-rules)会跟着改。
- 两个成员的名称转成同一个方法名时（如 `Net Work` 与 `Net-Work`），靠前的得到 `LogNetWork`，靠后的得到 `LogNetWork_2`。调整顺序会让它们互换时，会先问你。
- **更多**菜单：`重新分配颜色…`、`颜色配合当前皮肤…`（改的是所有人共用的项目设置）、`重新生成 DebugxLogger`。

每个成员可设置的主要属性：
- `Key`：成员唯一标识，打印日志时使用。**每个成员记住自己的 Key 即可。** 需要传 Key 的代码里可以改用生成的常量 `DebugxLogger.Keys.Xxx`（`Xxx` 即签名，如 `DebugxLogger.Keys.Blur`），不用写数字。
- **名称**（`Signature`，签名）：同时用于生成 `DebugxLogger` 的方法名（如 `Blur` -> `LogBlur`）。
- **颜色**（`Color`）：日志颜色，便于在控制台中快速区分。
- **前缀文字**（`Header`）：可选的日志前缀标签。
- **打印**（`EnableDefault`）：该成员日志的默认开关。**日志里写上名称**（`LogSignature`）决定日志文本里带不带成员名称。
- **最低级别**（`MinLevelDefault`）：该成员的默认**最低日志级别**，低于它的日志不打印，日志文件里也不会有。**全部**（默认）、**警告和错误**、**只有错误**。先看成员开关：开关关闭时什么都不打印。它与 Debugx Console 里的 `Log / Warning / Error` 显示过滤是两回事，后者只是不显示。由[成员规则](#成员规则-member-rules)归入成员的日志不是 Debugx 打的，不受它影响。

![](Documents/cfg_member_1.png)

#### 成员规则 Member Rules
把**不是 Debugx 打印的日志**（第三方插件、引擎、普通 `Debug.Log`）在 Debugx Console 里归入某个成员，之后就能和该成员的日志一起过滤、搜索、折叠，不再都挤在 `未分类`。规则随项目提交，编辑器窗口和游戏内叠层都生效。每条规则是“类型 + 匹配内容 + 成员”：

| 类型 | 匹配什么 | 例子 |
| --- | --- | --- |
| 文字开头 | 日志文本的开头。不算富文本标签和真机日志的设备名 | `[Net]` |
| 命名空间 | 打印日志的代码的命名空间，含子命名空间 | `Vendor.Lib` 匹配 `Vendor.Lib` 与 `Vendor.Lib.Core`，不匹配 `Vendor.Library` |
| 程序集 | 打印日志的代码所在的程序集，不带 `.dll` | `Vendor.Lib.Runtime` |

- 从上往下，**第一条匹配的规则生效**，拖动左侧的把手调整顺序。都区分大小写。
- **命名空间**和**程序集**靠日志的堆栈判断，所以**没有堆栈的日志只有“文字开头”有效**：关闭了堆栈的构建、Mono 的正式包（非 Development Build），以及大多数真机日志。异常看的是抛出它的代码。
- IL2CPP 包里，协程、`async` 方法和 lambda 打印的日志查不出程序集，请用**命名空间**。方法的最后一句就是打印、或方法被内联时，编译器会把它从堆栈里优化掉，这条日志会算到上一层调用者头上；遇到时请用**文字开头**。
- 标红的规则不生效：成员已被删除，或内容只有空格。还没填内容的规则也不生效，但不标红。
- 修改规则只影响之后的日志。日志的文字不变，编译消息不参与归类。
- **只影响 Debugx Console 里的显示与过滤**：成员的打印开关、最低级别和日志文件管不到这些日志。

#### 启动时的开关
这里是各种全局开关的默认值。主开关在此显示，各调试成员也可以在成员信息中单独设置开关。主要包括：
- **打印日志**（`enableLogDefault`）：日志总开关默认值。关闭后不打印任何成员日志。
- **打印成员日志**（`enableLogMemberDefault`）：成员日志总开关默认值。
- **没登记的成员也能打印**（`allowUnregisteredMember`）：是否允许未注册（找不到对应 Key / 签名）的成员进行打印。
- **只打印一个成员**（`logThisKeyMemberOnlyDefault`）：只打印选中的成员，`不限` 为关闭（代码里存的是 Key，`0` 为不限）。选中的成员后来被删除时显示 `已删除 (7)`，等于不限。

![](Documents/cfg_toggle_1.png)

#### 日志文件
日志输出功能会在项目开始运行时启动记录，在项目停止运行时结束记录并输出到本地文件。主要选项：
- **写日志文件**（`logOutput`）：是否输出日志到本地文件。
- **哪些日志带上堆栈**：普通、警告、错误（`enableLogStackTrace` / `enableWarningStackTrace` / `enableErrorStackTrace`）：分别控制这三类日志在日志文件里是否带堆栈跟踪。
- **也写入不是 Debugx 打的日志**（`recordAllNonDebugxLogs`）：关闭时（默认）只记录其中的 Error、Exception 和 Assert。

日志文件的输出位置：
- **编辑器**：项目根目录的 `Logs` 文件夹。
- **发布版本**：
  - Windows：游戏 exe 旁边的 `<游戏名>_Data` 文件夹；该处不可写时（如装在 Program Files 下）改用 `C:\Users\用户名\AppData\LocalLow\公司名\项目名`。
  - Android：持久化数据目录（`Application.persistentDataPath`）下的 `Log` 文件夹。
  - 其他平台（iOS、macOS、Linux 等）：持久化数据目录。

正在写日志文件时，游戏内 Console 的 `Settings` 弹层底部会显示这个目录，并可一键复制路径。

每个文件开头是 App 版本、Unity 版本、设备型号、系统、内存与分辨率。单个文件达到 20 MB 时会存档并换新文件；每个目录最多保留 20 个存档，总共最多约 420 MB。

![](Documents/cfg_logoutput_1.png)

### Preferences 用户偏好设置
通过 `Editor -> Preferences -> Debugx` 打开用户偏好设置界面。  
用户偏好设置**仅影响你的本地项目环境**，不会影响其他开发者，也不会影响发布版本。它主要用于不同开发者在本地按个人需求配置——每个人通常只启用自己的调试成员开关，或把别人的最低级别调高（成员表里的下拉框），以避免被他人的调试输出干扰。选项与项目设置同名。  
![](Documents/cfg_preferences_1.png)

**和项目不同的地方会标出来**：左边有蓝色竖条，名称加粗，写着项目的值，点 `还原` 改回去。标题栏写着一共几项不同，`全部还原` 一次改回。两种还原略有区别：
- **启动时的开关、日志文件**：改成与项目相同的值。项目以后再改，这里不会跟着变，但会标出来。
- **成员的打印与最低级别**：删掉你自己的记录，以后跟着项目走。

> [!NOTE]
> 在编辑器中运行时，实际生效的是 `Preferences` 的本地配置；在发布版本中，生效的是 `ProjectSettings` 中提交的项目配置。

## ✍️ 在代码中打印日志
直接调用 `DebugxLogger` 或 `Debugx` 类的静态方法即可输出日志。所有打印方法都受宏 `DEBUG_X` 控制。  
![](Documents/code_1.png)

### 打印方法
**`DebugxLogger.LogXxx(message[, context], showTime, showNetTag)`**  
调用对应调试成员的专属方法打印日志，`Xxx` 即成员的签名（Signature）。这是最推荐的方式，**无需记忆 Key**。同样提供 `LogWarningXxx` / `LogErrorXxx`。

**`Debugx.Log(key, message[, context], showTime, showNetTag)`**  
最通用的方法，需要传入成员 `Key` 与打印内容。`Key` 是在成员配置中为成员分配的标识。同样提供 `Debugx.LogWarning` / `Debugx.LogError`；也支持用**签名**代替 Key：`Debugx.Log(signature, message, ...)`。

常用参数说明：
- `context`：可省略，这条日志对应的物体，用法与 Unity 的 `Debug.Log(message, context)` 相同，例如 `DebugxLogger.LogBlur("...", this)`、`Debugx.Log(1, "...", gameObject)`。在编辑器的 Debugx Console 或原生 Console 里单击这条日志，会在 Hierarchy / Project 窗口高亮该物体。后台线程打印的日志只有 Debugx Console 能高亮，原生 Console 不记录它们的物体。
- `showTime`：是否在日志中显示时间戳。
- `showNetTag`：是否显示网络标记（Server / Client），默认为 `true`（`DebugxLogger` 与 `Debugx` 的方法相同）。该功能依赖项目侧实现，需要先通过 `Debugx.SetServerCheck(Func<bool>)` 设置判断当前是否为服务器的方法后才会生效。每次运行结束（`DebugxManager` 销毁）时会清除该方法，因此每次运行都要重新设置；关闭域重载时，只在静态构造里设置一次是不够的。

**`Debugx.LogAdm(message)`**  
`LogAdm` 系列为 **Debugx 插件开发者专用**，其他人不应使用。通过它打印的日志不受 `DebugxManager` 的成员开关控制，但仍受宏 `DEBUG_X` 影响。

**`DebugxBurst.Log(key, message)`**  
可在 Burst 编译的代码（Job、System 的 `OnUpdate` 等）里调用的成员日志，同样提供 `LogWarning` / `LogError`。调用处被 Burst 编译时，这些调用会被跳过、不输出任何内容；只有那段代码以普通 C# 运行（例如关闭 Burst）时才会输出。要在 Burst 编译的代码里看到输出，请用 Burst 支持的 `UnityEngine.Debug.Log`。

### 预设成员与 Key
Debugx 内置了几个固定的预设成员，它们的 Key 已保留，请勿用于自定义成员：
- `Normal`（Key `-1`）：普通成员。
- `Master`（Key `-2`）：高级成员。
- `Admin`（Key `0`）：管理者成员，对应 `LogAdm` 通道。

自定义成员请使用**正整数** Key（`Key > 0` 才视为合法的可自定义 Key）。

### 运行时开关
运行时可以通过代码动态控制打印：
- `Debugx.SetMemberEnable(int key, bool enable)`：开关某个成员的日志（也可通过 `DebugxManager.Instance.SetMemberEnable(...)`）。Key 可以用生成的常量，如 `Debugx.SetMemberEnable(DebugxLogger.Keys.Blur, false)`。
- `Debugx.SetMemberMinLevel(int key, DebugxLogLevel level)`：设置某个成员的最低日志级别，如 `Debugx.SetMemberMinLevel(DebugxLogger.Keys.Blur, DebugxLogLevel.Warning)`；`Debugx.MemberMinLevel(int key)` 取当前级别。
- `Debugx.enableLog` / `Debugx.enableLogMember`：日志总开关 / 成员日志总开关。
- `Debugx.logThisKeyMemberOnly`：设为某个 Key 后，仅打印该 Key 成员的日志（`0` 表示关闭该过滤）。

也可以在运行时通过 [Debugx Console](#-debugx-console-日志控制台) 的齿轮菜单 / 游戏内叠层以可视化方式调整这些开关。

## 🎛️ Debugx Console 日志控制台
`Debugx Console` 是一个**专用日志查看器**，以「调试成员」为核心对日志进行捕获、过滤、折叠与查看，替代对 Unity 原生 Console 的依赖。它有两种共享同一套捕获 / 过滤 / 折叠模型的形态：

- **编辑器窗口**——停靠在编辑器中使用，功能最完整。
- **游戏内运行时叠层**——在真机 / 打包版本运行时唤出，触屏友好。

> [!NOTE]
> 旧版本中 `DebugxConsole` 只是一个运行时开关控制面板。现在它升级为完整的日志查看器，原来的运行时开关与测试开关被收进窗口的[齿轮菜单](#齿轮菜单)；旧的「屏幕绘制日志」功能已移除，由[游戏内运行时叠层](#游戏内运行时叠层)取代。

### 编辑器窗口
通过 `Window -> Debugx -> DebugxConsole` 打开。为方便使用，可以把它和原生 `Console` / `Game` 标签页停靠在一起。窗口会捕获项目里所有的 Unity 日志：Debugx 成员日志按成员归类；非 Debugx 的普通日志（`Debug.Log`、引擎、第三方）归到 **Uncategorized**（未分类），也可以用[成员规则](#成员规则-member-rules)归入某个成员。  
![](Documents/console_editor_1.png)
<!-- 截图占位：编辑器 Debugx Console 窗口全貌（工具栏 + 日志列表 + 下方详情面板） -->

### 工具栏与过滤
工具栏一行时从左到右是：清空、折叠、错误暂停、搜索框、成员、网络、三个计数、显示、齿轮。窗口窄时分成两行（搜索、成员、网络移到第二行）；再窄，`显示`、网络、折叠与错误暂停依次收进[齿轮菜单](#齿轮菜单)，收进去的过滤或开关开着时齿轮变蓝。搜索、成员和计数在任何宽度都留在工具栏上。
- **清空**（Clear）：立即清空日志。其右侧下拉可勾选**自动清空时机**——进入 Play 时 / 重编译时 / 构建时（均默认开启，对标原生 Console）。
- **折叠**（Collapse）：折叠同一成员、内容相同的重复日志，右侧以计数徽标显示条数。
- **错误暂停**（Error Pause）：出现 Error / 异常时暂停播放（仅 Play 模式生效）。
- **搜索框**：按文本实时过滤，命中处高亮；默认按子串匹配，不区分大小写。右边的 `.*`、`Aa`、`堆栈` 三个按钮分别开启**正则表达式**、**区分大小写**、**连堆栈一起搜**，选项会保留到下次打开，搜索文字不会。正则写错或太慢时，搜索文字变红，列表上方写明原因，此时按普通文本搜索。
- **成员**（Members）：打开成员窗，只影响显示。每行是勾选框、颜色、名称、Key、条数和 `只看`；上面有 `全选`、`全不选`，最下面是 `只看 Debugx（藏起未分类）`（只显示 Debugx 打印的日志，以及由[成员规则](#成员规则-member-rules)归入成员的日志）。`Admin` 与 `未登记` 有日志或被藏起时才列出。藏起的成员按工程记住，之后新增的成员默认显示。过滤生效时按钮文字变蓝。
- **网络**：按网络标签过滤，按钮依次显示 `网络:全部` → `Server` → `Client`，藏着日志时文字变蓝；选择会保留到下次打开。游戏代码调用过 `Debugx.SetServerCheck` 后日志才带标签，收到过带标签的日志之后按钮才出现。
- **Log / Warning / Error**：三个带**计数**的类型开关，点击切换对应级别是否显示。数字是经过成员、只看 Debugx、网络与搜索过滤后的条数，关掉某个级别不影响它的数字；超过 999 显示 `999+`。
- **显示**：`时间`（每行时间列）、`帧号`（默认关；在时间后面显示打出日志时的帧号，后台线程、`MonoBehaviour` 构造函数与字段初始化器、真机日志、从原生 Console 补进来的日志（如编译消息）显示 `-`）、`成员标签`（默认开；关掉后每行显示日志原文，带 `[Debugx][Sig: 签名]`）、`堆栈里的内部调用`（默认关；打开后详情里一直显示没有源文件的帧，不收起）、`每行显示几行`（1 ~ 5，默认 1）。

工具栏下面的提示条只在需要时出现：
- 当前平台没有定义 `DEBUG_X`。
- Play 中`打印日志`或`打印成员日志`被关掉，或正在只打印一个成员：写明是哪一个，点 `重新打开` 恢复。
- 成员、`只看 Debugx`、网络过滤藏了日志：写明藏了几条、其中几条错误，每种过滤一个可点掉的标签，另有 `全部清除`。
- 正则写错或太慢。
- 自上次清空起有日志被丢弃：缓冲已满时是 `已丢弃 N 条最旧的日志（最多保留 M 条）`，日志来得太快时是 `已丢弃 N 条日志`。

![](Documents/console_editor_toolbar_1.png)
<!-- 截图占位：编辑器 Console 工具栏特写，标注各按钮 -->

### 列表与详情面板
- 每行显示：类型图标、时间戳（可选）、帧号（可选）、成员标签、网络标签、消息、折叠计数。成员标签代替日志开头的 `[Debugx][Sig: 签名]`，颜色取自成员；**单击标签只看这个成员**。`未登记` 与 `未分类` 的日志没有标签。标签只改变显示，复制、搜索与日志文件里的内容不变。
- 搜索命中成员名时，该行的标签带亮边；只在堆栈里命中时，行尾写 `命中堆栈`。
- 消息默认只占一行（换行显示为空格）；把 `每行显示几行` 调到 2 ~ 5 后，按消息里的换行显示前几行（不自动折行），没显示完时以 `…` 结尾。
- **单击**选中并在下方详情面板查看完整消息与堆栈；**双击**（或回车）跳转到堆栈中第一个业务脚本帧对应的源码位置。单击编译消息会在 Project 窗口高亮对应的脚本。
- 日志带有 [`context` 物体](#打印方法)时，**单击**还会在 Hierarchy / Project 窗口高亮该物体，重复单击会再高亮一次；折叠行高亮其中最早一条日志的物体。用方向键移动，或按住 `Ctrl/Cmd`、`Shift` 多选时不会高亮。普通的 `Debug.Log(message, context)`、异常和引擎消息也能高亮，物体是单击时从 Unity 自己的日志存储里查的；原生 Console 已清空、分不清是哪一条相同的日志，或日志太早、太长时，不高亮。
- 详情上方一行是时间、帧号、标签、源码位置（点了打开）和 `复制`。下面是消息和你自己的调用；没有源文件的帧（引擎与 Debugx 内部）收成一行 `还有 N 行内部调用`，点了展开。所有帧都没有源文件时全部显示。
- 详情面板中，带源码信息的堆栈帧末尾的 `路径:行号` 显示为**超链接**，点击可用外部编辑器打开对应文件与行号。
- 支持**多选复制**：`Ctrl/Cmd + C` 复制选中项（含堆栈），`Ctrl/Cmd + Shift + C` 仅复制消息。
- **右键菜单**：打开源码、只看这个成员、隐藏这个成员，以及复制消息、堆栈或两者。
- **快捷键**（Console 有焦点时）：`Ctrl/Cmd + F` 到搜索框，`Esc` 清空搜索，`F8` / `Shift + F8` 到下一条 / 上一条错误，回车打开源码。
- 列表与详情之间的分隔线可以拖动，高度会跨域重载、关窗保留；窗口或提示条把它临时压矮后，放得下时恢复。
- 列表**贴底时自动滚动**到最新；向上滚动会暂停自动滚动，滚回底部时恢复。上翻期间来了新日志，底部显示 `↓ N 条新日志`，点了回到最新。
- 日志会**跨重编译 / 域重载持久保留**（编辑器重启后清空）；编译报错会自动镜像进来，连续编译失败时只保留最新一批（对标原生 Console）。

### 真机日志
连接到编辑器的 Development Build（真机、模拟器或本机的打包程序）打的日志，也会显示在编辑器的 Debugx Console 里，并按成员归类，过滤、搜索、折叠都与编辑器里的日志一样：
1. 用 Development Build 打包，并保留 `DEBUG_X` 宏。
2. 运行后在 Profiler 窗口或原生 Console 顶部的下拉菜单里选中该设备。打包时勾选 Autoconnect Profiler 则会自动连接。
3. 让 Debugx Console 窗口开着。不需要打开原生 Console。

消息前面会带上设备名，例如 `AndroidPlayer "Pixel"`。需要注意：
- 成员是按日志里的 `[Sig: 签名]` 认出来的：**关闭了“日志里写上名称”（`LogSignature`）的成员认不出来，仍在 `未分类`**。非 Debugx 的日志同样在 `未分类`，可以用[成员规则](#成员规则-member-rules)的**文字开头**归入成员。
- key、颜色与 Header 取自编辑器当前的成员配置。配置里已经没有的签名归到 `未登记`。
- Unity 默认不把真机日志的堆栈发给编辑器，所以详情里通常没有堆栈。
- 一条都收不到时，检查原生 Console 同一个下拉菜单里的 `Player Logging` 是否被关掉了。

### 齿轮菜单
点工具栏最右的齿轮打开：
- **运行中的开关（真正不打印）**（只在 Play 时出现）：`打印日志`、`打印成员日志`、`只打印`（选一个成员，或不限）。这些会实时改写 `Debugx` 的运行时状态。（逐成员开关与最低级别请在 `Preferences -> Debugx` 或游戏代码中设置。）
- **最多保留（条）**：缓冲里最多留多少条日志。改得比现有条数少时，会先写明会丢掉几条，点 `改小` 才生效。
- **代替 Unity 自带的 Console**、**Play 时启用游戏内 Console**（下次进入 Play 时自建[游戏内运行时叠层](#游戏内运行时叠层)，默认关闭，仅影响**编辑器 Play 模式**；真机需在代码中启用，详见该节）。
- **界面语言**：跟随系统 / 中文 / English，与两个设置页共用。
- **测试打印**：`Awake 测试打印` / `Start 测试打印` / `Update 测试打印`，用于快速确认 Debugx 是否正常工作。
- **打开日志文件夹**（工程根目录下的 `Logs`）、**配置成员…**、**我的设置…**。

窗口窄时从工具栏收进来的 `折叠`、`错误暂停`、网络过滤与 `显示` 的选项也在这里。

![](Documents/console_editor_2.png)
<!-- 截图占位：编辑器 Console 打开齿轮菜单 -->

### 游戏内运行时叠层
`DebugxRuntimeConsole` 是基于 UI Toolkit 的游戏内日志叠层，可在真机 / 打包版本中直接查看日志。它默认**关闭**，满足以下条件才会在启动时自动创建（也可以[在运行中打开](#运行中打开与屏蔽游戏输入)）：

1. 项目已添加 `DEBUG_X` 宏。叠层的程序集 `DebugxLog.Console.Runtime.UI` 只在有宏时编译，Console 的共享层 `DebugxLog.Console` 只在编辑器里或有宏时编译，所以不定义宏的正式包里没有 Console 的代码。
2. 已启用运行时叠层开关 `DebugxStaticData.RuntimeConsoleEnabled`（默认关闭）：
   - **编辑器 Play 模式**：在 Debugx Console 的齿轮菜单里勾选**Play 时启用游戏内 Console**（下次进入 Play 时生效）。
   - **真机 / 打包版本**：编辑器里的勾选**不会带进构建**，需在游戏代码中设置 `DebugxStaticData.RuntimeConsoleEnabled = true`（打包版 `PlayerPrefs` 初始为空，默认关闭）。

> [!NOTE]
> 叠层需要一个 UI Toolkit Panel Settings 资源 `Resources/Debugx/Console`。**插件已内置该资源**，通常无需额外操作；若它缺失（被裁剪 / 删除），叠层不会启用并会在 Console 打印提示，此时在任意 `Resources` 目录下的 `Debugx` 子目录里新建一个命名为 `Console` 的 Panel Settings 即可（旧版本直接放在 `Resources` 下的 `Console` 仍可识别）。
>
> Unity 会把所有 `Resources` 目录打进包，所以不定义 `DEBUG_X` 的正式包里仍带着 `Resources/Debugx` 下的资源（Panel Settings、主题和图标）。在 Windows 64 位 IL2CPP 构建里实测约 630 KB，大部分是主题引入的 UI Toolkit 默认主题和字体。以 `.unitypackage` 装在 `Assets/` 下的项目若在意这部分体积，可以在不定义 `DEBUG_X` 的正式包分支里删掉 `Resources/Debugx` 目录。

满足条件后，叠层会在首个场景加载后自动创建（`DontDestroyOnLoad`），默认隐藏。**唤出 / 收起方式：**
- 桌面端：按**反引号键**（`` ` `` / `BackQuote`）。
- 触屏端：**三指同时点击**屏幕。
- 通用：屏幕角落的悬浮 **Debugx** 按钮；或在游戏代码中调用 `DebugxRuntimeConsole.SetVisible(true/false)`（命名空间 `DebugxLog.Console.Runtime`）绑定你自己的手势 / 热键，还没有叠层时 `SetVisible(true)` 会先创建。这个类只在有 `DEBUG_X` 宏时存在，调用处要包在 `#if DEBUG_X` 里，否则去掉宏后编译不过。

> [!NOTE]
> 反引号键与三指手势在旧版 **Input Manager** 与新 **Input System** 下都可用。若项目只启用了新 Input System，场景里需要有一个 `EventSystem`（带 Input System UI Input Module），否则叠层上的按钮收不到点击。

叠层的功能与样子和编辑器版基本一致（界面固定用英文）：

- **工具栏**：`Clear`、`Collapse`、搜索、`Members`、三个级别的图标与条数（点一下藏起或显示该级别）、`More`。搜索框右侧的 `.*`、`Aa`、`Stack` 分别开关正则、区分大小写、搜索堆栈。条数跟着过滤与搜索走。`Clear` 要**按住 1 秒**才会清空（防误触），轻点时按钮上写 `Hold to clear`。
- **列表**：每行用彩色标签显示成员（取代 `[Debugx][Sig: 名称]`），`S` / `C` 是网络标记，超出一行的写 `…`。鼠标单击成员标签只看该成员。搜索只在堆栈里命中的行，行尾写 `In stack`。
- **Members** 弹层选择**显示**哪些成员：勾选、`All`、`None`、`Only`（只看这一个），以及 `Debugx only`（藏起未归入成员的普通日志）。隐藏了哪些成员会保存。
- **More** 弹层：`Show time` 时间列、`Network` 网络标记（All / Server / Client）、`Copy latest 200` 复制最新的 200 行，以及 `Settings…`。
- 过滤藏了日志时，工具栏下面写着藏了几条，点其中的 `Only Blur ×` 之类可去掉那种过滤；对应的按钮也会变蓝。
- **Settings** 弹层的开关**直接改写真实打印行为**：`Print logs`、`Print member logs`、`Print only`（只打印一个成员）、`Print from` 下的各成员开关，以及成员右侧的最低级别（三个图标，亮着的才打印，点一下换一级）。下面还有缓冲容量 `Logs to keep` 与日志文件目录 `Log files`。
- **详情**：选中日志后才出现，写着时间、标签、消息与堆栈，`Copy` 复制选中的日志，`Hide` 收起，按住标题行可拖动高度（会保存）。没有源文件的内部调用收成 `N more internal calls`，点开可看全部；打包版的堆栈通常都没有源文件，这时全部显示。运行时不支持源码跳转。
- 桌面端 `Ctrl+点击` 切换选中、`Shift+点击` 范围选中，`Ctrl/Cmd+C` 复制选中项（含堆栈，加 `Shift` 仅复制消息），点击空白处取消选中；触屏为单击选中单行。
- 弹层点外面、点 `Done` 都能关，点外面的那一下不会点到日志，也不会漏给游戏。


![](Documents/console_ingame_1.png)

**大小与位置**


- 桌面端拖动左上角的 `Debugx` 把手移动面板，拖右下角缩放（最小 320 × 220）。位置与大小会保存，分辨率变化后仍留在屏幕里。
- 右上角关闭按钮左边是**最大化 / 还原**按钮。最大化占满安全区；没有调过大小时，还原占安全区的 66%，且不小于 320 × 220（放不下就占满）。手机默认最大化，桌面默认不最大化；你的选择会保存。
- 悬浮按钮与面板都放在**安全区**内（避开刘海与圆角），旋转或分辨率变化后自动调整。
- 面板较窄时（逻辑宽度小于 640，如手机），`Collapse` 与三个搜索选项收进 `More`，其中有搜索选项或网络过滤开着时 `More` 变蓝；小于 420 时工具栏分成两行，`More` 写成 `•••`；小于 400 时列表不显示时间，详情里有。
- 面板很矮时（高度小于 320，如手机横屏），详情出现在列表右边，不占列表的高度。
- 面板关着时，悬浮按钮显示期间新来的错误数（Error / Exception / Assert，含启动阶段的）并变红；打开面板后清零。
- 列表往上翻时，底部的 `+N` 是离开底部之后新来的、符合当前过滤的条数；点它回到底部。

<!-- 截图占位：真机 / Play 模式下的游戏内运行时叠层（工具栏 + 日志列表 + 详情） -->

> [!TIP]
> 运行时叠层的环形缓冲默认容量为 4000 条，可在 **More > Settings…** 的 `Logs to keep` 中调整（按回车生效）。

#### 运行中打开与屏蔽游戏输入
`DebugxRuntimeConsole.SetVisible(true)` 在还没有叠层时会先创建再显示，不用重启，也不管 `RuntimeConsoleEnabled` 是什么值（不会改它，它只决定启动时是否自动创建）。**创建之前的日志没有采集，叠层里看不到**；要看启动阶段的日志，请用 `RuntimeConsoleEnabled` 让它在启动时就创建。

`DebugxRuntimeConsole.IsVisible` 表示面板是否开着；`VisibilityChanged` 事件在它每次变化时触发，参数是新值。不论用哪种方式开关都会触发，叠层被停用或销毁也算关上。例如面板开着时屏蔽游戏输入：

```csharp
using UnityEngine;
#if DEBUG_X
using DebugxLog.Console.Runtime;
#endif

public class BlockInputWhileConsoleOpen : MonoBehaviour
{
    public Behaviour gameInput; // 读取游戏输入的组件

#if DEBUG_X
    private void OnEnable()
    {
        DebugxRuntimeConsole.VisibilityChanged += OnConsoleVisibility;
        OnConsoleVisibility(DebugxRuntimeConsole.IsVisible); // 订阅之前可能已经打开
    }

    private void OnDisable() => DebugxRuntimeConsole.VisibilityChanged -= OnConsoleVisibility; // 静态事件，必须退订

    private void OnConsoleVisibility(bool visible) => gameInput.enabled = !visible;
#endif
}
```

你的代码若在自己的 asmdef 里，需引用 `DebugxLog.Console.Runtime.UI`。

## 🧩 DebugxManager 管理器
`DebugxManager` 在游戏运行时**自动创建**，通常无需手动管理。它的主要职责是处理 `LogOutput` 相关操作（启动 / 结束记录、设置输出路径等）。  
只有在项目中添加了 `DEBUG_X` 宏时，`DebugxManager` 才会通过 `[RuntimeInitializeOnLoadMethod]` 在运行时自动创建。其 `Create()` 方法为 `virtual`，可供项目派生扩展。

## ⚠️ 注意事项
> [!TIP]
> 1. 必须为项目添加宏 `DEBUG_X` 来启用 Debugx 功能，见[添加 DEBUG_X 宏](#2添加-debug_x-宏)。
> 2. 在更新插件后如果 `DebugxLogger` 类没有生成，使用菜单 `Tools -> Debugx -> Regenerate DebugxLogger Class` 强制重新生成。
> 3. 插件在 `2.3.0` 之前的版本因为文件夹结构和 UPM 链接改变，无法正常更新，需要移除旧版本后重新安装。
> 4. 项目可以替换 `Debug.unityLogger.logHandler`，在日志文本前后加时间、帧号等前缀或后缀，Debugx Console 仍能按成员认出 Debugx 日志。但不支持把日志转到别的线程再输出的 `logHandler`：这样输出的 Debugx 日志可能归到 Uncategorized（未分类）。

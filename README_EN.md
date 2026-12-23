![](Documents/debugx.png)

<p align="center">
  <img alt="GitHub Release" src="https://img.shields.io/github/v/release/blurfeng/debugx?color=blue">
  <img alt="GitHub Downloads (all assets, all releases)" src="https://img.shields.io/github/downloads/blurfeng/debugx/total?color=green">
  <img alt="GitHub Repo License" src="https://img.shields.io/badge/license-MIT-blueviolet">
  <img alt="GitHub Repo Issues" src="https://img.shields.io/github/issues/blurfeng/debugx?color=yellow">
</p>

<p align="center">
  🌍
  <a href="./README.md">中文</a> |
  English |
  <a href="./README_JA.md">日本語</a>
</p>

<p align="center">
  📥
  <a href="#using-upm">Install</a> |
  <a href="#download-the-package">Download</a>
</p>

# Debugx - Unity Debug Log Management Plugin
Debugx is a debug-logging extension plugin for `Unity`, ready to use out of the box. It lets you categorize and manage `Debug.Log` output by **debug member** (a developer or feature module), and write logs to local files.  
In multi-developer projects, having everyone call `UnityEngine.Debug.Log()` makes logs hard to tell apart and manage; and when testing your own feature, you don't want to be disturbed by other people's logs. Debugx uses **member categorization + multi-level switches** so everyone focuses only on their own logs, without interfering with each other.  
All print methods are controlled by the `DEBUG_X` macro: add the macro to enable them; remove it when shipping and every log call is stripped at **compile time**, achieving zero runtime overhead and zero residue in Release builds.  
With auto-generated member-specific methods (e.g. `DebugxLogger.LogBlur("...")`) and the wrapped `DebugxLog.dll`, you can print without memorizing Keys, while double-clicking a console log jumps straight to your business call site instead of into the plugin internals.  
In addition, Debugx has a built-in **Debugx Console** log viewer (an editor window + an in-game runtime overlay) that lets you filter and view logs per member, replacing your reliance on Unity's native Console.

![](Documents/overview.png)

## 📜 Table of Contents
- [Introduction](#introduction)
  - [Features](#features)
- [💻 Requirements](#-requirements)
- [🌱 Quick Start](#-quick-start)
  - [1.Install the Plugin](#1install-the-plugin)
  - [2.Add the DEBUG_X Macro](#2add-the-debug_x-macro)
  - [3.Configure Debug Members](#3configure-debug-members)
  - [4.Print Logs in Code](#4print-logs-in-code)
- [⚙️ Configuration Guide](#-configuration-guide)
  - [Configuration UI & Tooltips](#configuration-ui--tooltips)
  - [ProjectSettings](#projectsettings)
  - [Preferences](#preferences)
- [✍️ Printing Logs in Code](#-printing-logs-in-code)
  - [Print Methods](#print-methods)
  - [Preset Members & Keys](#preset-members--keys)
  - [Runtime Switches](#runtime-switches)
- [🎛️ Debugx Console](#-debugx-console)
  - [Editor Window](#editor-window)
  - [Toolbar & Filtering](#toolbar--filtering)
  - [List & Detail Panel](#list--detail-panel)
  - [Gear Menu](#gear-menu)
  - [In-Game Runtime Overlay](#in-game-runtime-overlay)
- [🧩 DebugxManager](#-debugxmanager)
- [⚠️ Notes](#-notes)

## Introduction
With Debugx, in multi-developer projects you can categorize and centrally manage logs per debug member, avoiding everyone's `Debug.Log` getting mixed together and hard to distinguish.  
Debugx provides configuration UIs in both `ProjectSettings` and `Preferences`: settings in `ProjectSettings` affect the **entire project**; user settings in `Preferences` affect **only your local environment** and never impact the project or other developers. In addition, `Debugx Console` is a built-in log viewer (an editor window + an in-game runtime overlay) for viewing and filtering logs and managing print switches at project **runtime**.  
All business-facing print methods are marked with `[Conditional("DEBUG_X")]`, so without the `DEBUG_X` macro these calls are stripped entirely at compile time and incur no runtime overhead.

### Features
| Feature | Description |
| --- | --- |
| Member-based logging | Categorize prints per "debug member" (developer / module); each member has its own switch, signature and color — logs are clear and non-interfering. |
| Three-level switches | Project level (`ProjectSettings`), local user level (`Preferences`) and runtime level (`DebugxConsole` / code) — combine them freely. |
| One-macro on/off (DEBUG_X) | All print methods are marked `[Conditional("DEBUG_X")]`; remove the macro and every log call vanishes at compile time — zero overhead, zero residue in Release. |
| Auto-generated member methods | Member-specific methods such as `DebugxLogger.LogXxx()` are generated from your member config — call `LogBlur("...")` without memorizing Keys. |
| Precise stack navigation | Core code is wrapped in `DebugxLog.dll`; combined with the `Logger` naming and `[HideInCallstack]`, double-clicking a console log jumps straight to the business call site instead of the plugin internals. |
| Local log output | Logs are recorded to local files at runtime: the editor writes to the project `Logs/`, and each platform writes to its own directory; per-level stack traces, whether to record non-Debugx logs, etc. are configurable. |
| Rich print options | Supports timestamp, network tag (Server / Client), color, signature and Header; provides `Log` / `LogWarning` / `LogError`. |
| Built-in log console | The `Debugx Console` log viewer comes in two forms — an **editor window** and an **in-game runtime overlay**: multi-dimensional filtering by member / type / search, collapse & dedup, timestamps, stack navigation and compile-log mirroring — replacing your reliance on the native Console. |
| Editor-friendly | Integrated into `ProjectSettings` and `Preferences` with Tooltips on fields; adapts to Dark / Light skins; the UI switches between Chinese and English by system language. |

## 💻 Requirements
- `Unity 2022.3` or newer (older versions are untested).
- You must add the `DEBUG_X` macro to your project to enable the features (see [2.Add the DEBUG_X Macro](#2add-the-debug_x-macro)).
- No third-party dependencies.

## 🌱 Quick Start
Install the plugin whichever way you prefer, then follow the steps below to add Debugx to your project.

### 1.Install the Plugin
#### Using UPM
Install via UPM (Unity Package Manager):
```
https://github.com/BlurFeng/Debugx.git?path=Assets/Plugins/Debugx
```
1. Copy the link above.
2. Open `Window -> Package Manager`.
3. Click the `+` button in the top-left corner and select `Add package from git URL...`.
4. Paste the link and click `Install` to add the plugin to your project.

#### Download the Package
Download the latest `.unitypackage` from the [Releases](https://github.com/blurfeng/debugx/releases) page, then import it into your project.

### 2.Add the DEBUG_X Macro
Debugx prints nothing until the `DEBUG_X` macro is defined, so add it first:
1. Open `Window -> Debugx -> DebugxConsole`.
2. Click `Add for Windows…` in the yellow line at the top (the button names your current platform) and confirm. Both settings pages have the same line at the top.
3. Wait for the scripts to compile; the line disappears.

It is only added for the current platform, and existing symbols stay; the line comes back when you switch to a platform without it. The change is written to `ProjectSettings/ProjectSettings.asset` when the project is saved; commit that file. You can also add `DEBUG_X` yourself under `Project Settings -> Player -> Other Settings -> Scripting Define Symbols`.  
When shipping, remove the `DEBUG_X` macro to quickly disable all Debugx features (the related calls are stripped at compile time).  
![](Documents/qs_macro_1.png)

### 3.Configure Debug Members
Click `Configure Members…` in the Debugx Console (in the middle of the list while there are no logs, and in the gear menu), or open `Editor -> Project Settings -> Debugx`, press `Add Member` next to **Members** and type a name. To just try it out, skip this step: the preset member `Normal` is always there.  
Each member has a unique `Key`, `Signature` (name), color, switch and other properties. **The most important one is the member's `Key`**, which is used when printing logs — each member only needs to remember their own `Key`.  
After saving, Debugx **auto-generates** a dedicated print method for each member (see [4.Print Logs in Code](#4print-logs-in-code)).  
![](Documents/qs_member_1.png)

### 4.Print Logs in Code
Now you can print logs in code. The quickest try: click `Copy This Line` in the middle of the Debugx Console's list, paste `DebugxLogger.LogNormal("Hello");` into a script and enter Play; the log shows up in the Debugx Console.

You can use **member-specific methods** (no need to memorize Keys) or the **generic methods** (which take a Key):

```csharp
using DebugxLog;

// Member-specific methods (recommended, no need to memorize Keys). Method names are generated from the member's Signature.
DebugxLogger.LogBlur("Hello from Blur.");
DebugxLogger.LogWarningBlur("Something looks off.");
DebugxLogger.LogErrorBlur("Something went wrong.");

// Generic methods (require the member Key).
Debugx.Log(1, "Hello from key 1.");
Debugx.LogWarning(1, "Warning from key 1.");
Debugx.LogError(1, "Error from key 1.");
```

> [!TIP]
> The `DebugxLogger` class is **auto-generated** from your member config. If `DebugxLogger` isn't generated after updating the plugin, or a newly added member has no method, use the menu `Tools -> Debugx -> Regenerate DebugxLogger Class` to force regeneration.

> [!TIP]
> At this point Debugx already works. To learn more about the configuration and usage, continue reading the [Configuration Guide](#-configuration-guide) and [Printing Logs in Code](#-printing-logs-in-code) below.

## ⚙️ Configuration Guide
Debugx configuration lives in two places: `ProjectSettings` (affects the entire project) and `Preferences` (affects only your local environment). The key options are covered below; hover over any field to see its Tooltip for more details (its first line is the name in code).

Both settings pages and the editor's Debugx Console share one interface language: it follows the system by default and can be set to 中文 or English under **Interface** in `Preferences -> Debugx`, for every project on the machine. The three open each other: each settings page has buttons for the other page and the Console at the top, and the Console's [gear menu](#gear-menu) has `Configure Members…` (Project Settings) and `My Settings…` (Preferences). Names below are the English ones, with the name in code in brackets.

### Configuration UI & Tooltips
Hovering over a field shows a Tooltip, which helps you get familiar with Debugx. Since detailed descriptions are available via Tooltips, they aren't repeated one by one here.  
![](Documents/cfg_tooltip_1.png)

### ProjectSettings
Open `Editor -> Project Settings -> Debugx`. Project settings affect the entire project — configure here when you need to add debug members or adjust global default behavior.  
![](Documents/cfg_projectsettings_1.png)

The title bar stays at the top of the page:
- **Auto save**: writes every change to the settings asset and regenerates `DebugxLogger`. With it off, "Unsaved changes" shows until you press `Save`; leaving the page saves too.
- **Reset**: `Reset Switches and Log Files…` (also resets each member's Print, Lowest level and Write name in logs), `Reset Member Switches Only…` and `Restore Preset Members…` (`Normal` and `Master` only). Each asks first and can be undone.

If version control keeps the settings asset read-only, it is asked to check the file out. If that fails, nothing is written: the page says why and keeps your changes until you check the file out and press `Save`. The path of the asset is at the bottom of the page; clicking it finds the asset in the Project window.

#### Member Settings
The members are a table with one row each: color, name, Key, Print and Lowest level. The color, Print and Lowest level can be changed right there. **Click a row to edit the rest below the table**, or to delete the member.
- The **preset members** come first (see [Preset Members & Keys](#preset-members--keys)). They can't be deleted, and their name and Key can't be changed. The others are the ones your project added.
- Drag the handle on the left to reorder. From 8 members on there is a search box next to the heading, for names and Keys; dragging is off while you search.
- A name or Key takes effect on Enter or when you click elsewhere. When a Key changes, the [Member Rules](#member-rules) of that member follow.
- When two names give the same method name (such as `Net Work` and `Net-Work`), the first gets `LogNetWork` and the next `LogNetWork_2`. If a move would swap them, it asks first.
- The **More** menu: `Reassign Colors…`, `Adapt Colors to Editor Skin…` (changes the project settings everyone shares) and `Regenerate DebugxLogger`.

Main properties per member:
- `Key`: the member's unique identifier, used when printing. **Each member only needs to remember their own Key.** Code that needs a Key can use the generated constant `DebugxLogger.Keys.Xxx` (`Xxx` is the Signature, e.g. `DebugxLogger.Keys.Blur`) instead of the number.
- **Name** (`Signature`): also used to generate the `DebugxLogger` method name (e.g. `Blur` -> `LogBlur`).
- **Color**: the log color, to quickly tell members apart in the console.
- **Header text** (`Header`): an optional log prefix label.
- **Print** (`EnableDefault`): the default switch for this member's logs. **Write name in logs** (`LogSignature`) sets whether the log text carries the member's name.
- **Lowest level** (`MinLevelDefault`): the member's default **minimum log level**. Logs below it are not printed, so they are not in the log file either. **All** (the default), **Warnings + errors** or **Errors only**. The member's switch comes first: a member that is off prints nothing. This is not the `Log / Warning / Error` filter of the Debugx Console, which only hides logs. Logs put under a member by the [Member Rules](#member-rules) are not printed by Debugx, so it doesn't apply to them.

![](Documents/cfg_member_1.png)

#### Member Rules
Put **logs not printed by Debugx** (third-party plugins, the engine, plain `Debug.Log`) under a member in the Debugx Console, so they can be filtered, searched and collapsed with that member's logs instead of all sitting in `Uncategorized`. The rules are committed with the project and apply to both the editor window and the in-game overlay. Each rule is a type, a text to match and a member:

| Type | What it matches | Example |
| --- | --- | --- |
| Text starts with | The start of the log's text, without rich-text tags and the device name of player logs | `[Net]` |
| `Namespace` | The namespace of the code that logged, child namespaces included | `Vendor.Lib` matches `Vendor.Lib` and `Vendor.Lib.Core`, not `Vendor.Library` |
| `Assembly` | The assembly of the code that logged, without `.dll` | `Vendor.Lib.Runtime` |

- **The first matching rule from the top wins**; drag the handle on the left to reorder. Matching is case-sensitive.
- **Namespace** and **Assembly** rely on the log's stack trace, so only **Text starts with** works for logs without one: builds with stack traces off, Mono release builds (not Development Builds), and most logs from a connected device. An exception belongs to the code that threw it.
- In IL2CPP builds, the assembly can't be told for logs from coroutines, `async` methods and lambdas; use **Namespace** there. A method that ends with the log call, or that was inlined, is optimized out of the stack trace, and the log then belongs to the code that called the method; use **Text starts with** for those.
- A rule shown in red has no effect: its member was deleted, or its text is only spaces. A rule without text has no effect either, but is not marked.
- Changes only affect later logs. The log's text stays as it is, and compile messages are left alone.
- **This only affects display and filtering in the Debugx Console**: the members' switches, their minimum levels and the log file don't apply to these logs.

#### Switches at Startup
Default values for the various global switches. The master switches are shown here, and each debug member can also set its own switch in the member info. Main options:
- **Print logs** (`enableLogDefault`): default value of the master log switch. When off, no member logs are printed.
- **Print member logs** (`enableLogMemberDefault`): default value of the member-log master switch.
- **Allow unregistered members** (`allowUnregisteredMember`): whether members that aren't registered (no matching Key / signature) may print.
- **Print only one member** (`logThisKeyMemberOnlyDefault`): print only the member you pick; `Off` for all (the code stores the Key, `0` for off). A picked member that was deleted later shows as `deleted (7)` and counts as off.

![](Documents/cfg_toggle_1.png)

#### Log Files
Log output starts recording when the project starts running, and stops and writes to a local file when the project stops. Main options:
- **Write log files** (`logOutput`): whether to output logs to a local file.
- **Include stack traces for** Logs, Warnings, Errors (`enableLogStackTrace` / `enableWarningStackTrace` / `enableErrorStackTrace`): whether the log file records stack traces for each of the three types.
- **Also write non-Debugx logs** (`recordAllNonDebugxLogs`): whether to record all logs not printed by Debugx. When off (the default), only their errors, exceptions and asserts are recorded.

Where log files are written:
- **Editor**: the `Logs` folder in the project root.
- **Release builds**:
  - Windows: the `<GameName>_Data` folder next to the game's exe; if that can't be written to (e.g. installed under Program Files), `C:\Users\UserName\AppData\LocalLow\CompanyName\ProductName`.
  - Android: the `Log` folder in the persistent data directory (`Application.persistentDataPath`).
  - Other platforms (iOS, macOS, Linux, …): the persistent data directory.

While a log file is being written, the bottom of the in-game Console's `Settings` popup shows this directory, with a button that copies the path.

Each file starts with the app version, Unity version, device model, OS, memory and resolution. A file that reaches 20 MB is archived and a new one started; each directory keeps at most 20 archived files, about 420 MB in total.

![](Documents/cfg_logoutput_1.png)

### Preferences
Open `Editor -> Preferences -> Debugx`.  
User preferences affect **only your local project environment** — they never affect other developers or Release builds. They're mainly for different developers to configure locally to taste; typically each person only enables their own debug member switches, or raises the minimum level of the others (the dropdown in the member table), to avoid being disturbed by others' output. The options have the same names as in Project Settings.  
![](Documents/cfg_preferences_1.png)

**What differs from the project is marked**: a blue bar on the left, a bold name, the project's value, and a `Revert` button. The title bar says how many differ, and `Revert All` takes them all back. There is a small difference between the two kinds:
- **Switches and log files** are set to the project's value. They don't follow later changes of the project, but are marked again.
- **Print and Lowest level of a member**: your own are removed, and from then on they follow the project.

> [!NOTE]
> When running in the editor, the effective config is your local `Preferences`; in Release builds, the effective config is the project config committed in `ProjectSettings`.

## ✍️ Printing Logs in Code
Call the static methods of `DebugxLogger` or `Debugx` to output logs. All print methods are controlled by the `DEBUG_X` macro.  
![](Documents/code_1.png)

### Print Methods
**`DebugxLogger.LogXxx(message[, context], showTime, showNetTag)`**  
Calls the dedicated method of the corresponding debug member, where `Xxx` is the member's Signature. This is the recommended way — **no need to memorize Keys**. `LogWarningXxx` / `LogErrorXxx` are also provided.

**`Debugx.Log(key, message[, context], showTime, showNetTag)`**  
The most generic method; takes the member `Key` and the content to print. The `Key` is the identifier assigned to the member in the member config. `Debugx.LogWarning` / `Debugx.LogError` are also provided; you can also use the **signature** instead of the Key: `Debugx.Log(signature, message, ...)`.

Common parameters:
- `context`: optional; the object the log is about, used like Unity's `Debug.Log(message, context)`, e.g. `DebugxLogger.LogBlur("...", this)` or `Debugx.Log(1, "...", gameObject)`. Clicking the log in the editor's Debugx Console or the native Console highlights the object in the Hierarchy / Project window. For logs printed from a background thread only the Debugx Console can do so: the native Console doesn't record their object.
- `showTime`: whether to show a timestamp in the log.
- `showNetTag`: whether to show the network tag (Server / Client); defaults to `true`, for both `DebugxLogger` and `Debugx` methods. This depends on the project side and only takes effect after you set a "is this a server" check via `Debugx.SetServerCheck(Func<bool>)`. The check is cleared when each run ends (`DebugxManager` is destroyed), so set it again in every run; with domain reload disabled, setting it once in a static constructor is not enough.

**`Debugx.LogAdm(message)`**  
The `LogAdm` family is **for Debugx plugin developers only** and should not be used by others. Logs printed through it are not controlled by `DebugxManager`'s member switches, but are still affected by the `DEBUG_X` macro.

**`DebugxBurst.Log(key, message)`**  
Member logging you can call from code Burst compiles (a job, a system's `OnUpdate`); `LogWarning` / `LogError` are provided too. Where Burst compiled the calling code, these calls are skipped and print nothing; they print only when that code runs as plain C# (e.g. with Burst switched off). To see a message from Burst-compiled code, use `UnityEngine.Debug.Log`, which Burst supports.

### Preset Members & Keys
Debugx ships with a few fixed preset members whose Keys are reserved — do not use them for custom members:
- `Normal` (Key `-1`): normal member.
- `Master` (Key `-2`): master member.
- `Admin` (Key `0`): administrator member, corresponding to the `LogAdm` channel.

Use **positive integer** Keys for custom members (only `Key > 0` is treated as a valid custom Key).

### Runtime Switches
You can control printing dynamically from code at runtime:
- `Debugx.SetMemberEnable(int key, bool enable)`: toggle a member's logs (also available via `DebugxManager.Instance.SetMemberEnable(...)`). The key can be a generated constant, e.g. `Debugx.SetMemberEnable(DebugxLogger.Keys.Blur, false)`.
- `Debugx.SetMemberMinLevel(int key, DebugxLogLevel level)`: set a member's minimum log level, e.g. `Debugx.SetMemberMinLevel(DebugxLogger.Keys.Blur, DebugxLogLevel.Warning)`; `Debugx.MemberMinLevel(int key)` returns the current one.
- `Debugx.enableLog` / `Debugx.enableLogMember`: the master log switch / member-log master switch.
- `Debugx.logThisKeyMemberOnly`: when set to a Key, only that Key member's logs are printed (`0` disables this filter).

You can also adjust these switches visually at runtime via the [Debugx Console](#-debugx-console)'s gear menu / in-game overlay.

## 🎛️ Debugx Console
`Debugx Console` is a **dedicated log viewer** that captures, filters, collapses and displays logs around "debug members", replacing your reliance on Unity's native Console. It comes in two forms that share the same capture / filter / collapse model:

- **Editor window** — docked in the editor, with the most complete feature set.
- **In-game runtime overlay** — summoned at runtime on device / in builds, touch-friendly.

> [!NOTE]
> In older versions `DebugxConsole` was just a runtime switch control panel. It's now upgraded into a full log viewer; the former runtime switches and test toggles are housed in the window's [Gear Menu](#gear-menu), and the old "on-screen log drawing" feature has been removed and replaced by the [In-Game Runtime Overlay](#in-game-runtime-overlay).

### Editor Window
Open it via `Window -> Debugx -> DebugxConsole`. For convenience you can dock it alongside the native `Console` / `Game` tabs. The window captures every Unity log in the project: Debugx member logs are grouped by member; non-Debugx ordinary logs (`Debug.Log`, engine, third-party) are grouped under **Uncategorized**, unless a [member rule](#member-rules) puts them under a member.  
![](Documents/console_editor_1.png)
<!-- Screenshot placeholder: full view of the editor Debugx Console window (toolbar + log list + detail pane below) -->

### Toolbar & Filtering
On one row, the toolbar holds from left to right: Clear, Collapse, Error Pause, the search box, Members, Net, the three counts, View and the gear. A narrow window splits it into two rows (search, Members and Net move to the second); narrower still, View, Net, then Collapse and Error Pause move into the [gear menu](#gear-menu), and the gear turns blue while a filter or switch in it is on. Search, Members and the counts stay on the toolbar at any width.
- **Clear**: clear logs immediately. Its dropdown to the right lets you check **auto-clear timings** — on entering Play / on recompile / on build (all on by default, matching the native Console).
- **Collapse**: collapse repeated logs from the same member with identical content, showing the count as a badge on the right.
- **Error Pause**: pause playback when an Error / exception occurs (Play mode only).
- **Search box**: live text filtering with the matches highlighted; by default a case-insensitive substring match. The `.*`, `Aa` and `Stack` buttons next to it switch on **Regular expression**, **Match case** and **Search stack traces too**; these options are kept for the next time, the search text is not. While a regex is invalid or too slow, the search text turns red, a line above the list says why, and the search uses plain text.
- **Members**: opens the member window; it changes what is shown only. Each row has a check box, color, name, key, log count and `Only`; `All` and `None` are above, and `Debugx only (hide uncategorized)` below (show only logs printed by Debugx and logs that a [member rule](#member-rules) put under a member). `Admin` and `Unregistered` are listed once they have logs or are hidden. Hidden members are remembered per project, and a member added later shows. The button text is blue while the filter is on.
- **Net**: filter by network tag; the button cycles `Net: All` → `Server` → `Client` and turns blue while it hides logs. The choice is kept for the next time. Logs carry a tag once game code has called `Debugx.SetServerCheck`, and the button appears once a tagged log has arrived.
- **Log / Warning / Error**: three type toggles with **counts**; click to toggle whether that level is shown. A count is the number of logs that pass the Members, Debugx only, Net and search filters, so switching a level off doesn't change its number (counts over 999 show as `999+`).
- **View**: `Time` (per-row time column), `Frame number` (off by default; after the time, the frame the log was printed in, `-` for logs from a background thread, from a `MonoBehaviour`'s constructor or field initializer, from a device, and those taken over from the native Console such as compile messages), `Member tags` (on by default; off, rows show the log's original text with its `[Debugx][Sig: signature]`), `Internal calls in stack traces` (off by default; on, the detail pane always shows the frames without a source file instead of folding them), `Lines per row` (1 - 5, default 1).

Lines under the toolbar appear only when there is something to say:
- `DEBUG_X` is not defined for the active platform.
- In Play mode, `Print logs` or `Print member logs` is off, or only one member prints: the line says which, and `Turn Back On` restores printing.
- The Members, Debugx only or Net filter hides logs: how many, and how many of them are errors, with a tag per filter that removes it and `Clear All`.
- The regex is invalid or too slow.
- Logs have been dropped since the last Clear: `Dropped the oldest N logs (keeps M)` when the buffer was full, `Dropped N logs` when they arrived too fast.

![](Documents/console_editor_toolbar_1.png)
<!-- Screenshot placeholder: close-up of the editor Console toolbar, with each button labeled -->

### List & Detail Panel
- Each row shows: type icon, timestamp (optional), frame number (optional), member tag, net tag, message, collapse count. The member tag stands for the `[Debugx][Sig: signature]` the log starts with, in the member's color; **click it to show only that member**. `Unregistered` and `Uncategorized` logs have none. Tags only change the display: what is copied, searched and written to the log file stays the same.
- When a search matches the member's name, the row's tag gets a bright border; when it matches only the stack trace, the row ends with `In stack`.
- A message takes one line by default (line breaks show as spaces); with `Lines per row` set to 2 - 5 the row shows its first lines at the message's own line breaks (no word wrap), ending in `…` when there is more.
- **Single-click** selects and shows the full message and stack in the detail pane below; **double-click** (or Enter) jumps to the source location of the first business script frame in the stack. Clicking a compile message highlights its script in the Project window.
- When a log has a [`context` object](#print-methods), a **single-click** also highlights the object in the Hierarchy / Project window, and clicking the row again highlights it again; a collapsed row highlights the object of its oldest log. Moving with the arrow keys, or selecting several rows with `Ctrl/Cmd` or `Shift`, doesn't highlight. Plain `Debug.Log(message, context)` logs, exceptions and engine messages highlight as well: their object is looked up in Unity's own console store when you click. Nothing is highlighted if the native Console was cleared, if the log can't be told apart from identical ones, or if it is very old or very long.
- The line above the details has the time, frame number, tags, source location (click to open) and `Copy`. Below are the message and your own calls; frames without a source file (engine and Debugx internals) are folded into `N more internal calls`, which a click opens. When no frame has a source file, all are shown.
- In the detail pane, the `path:line` at the end of a stack frame that carries source info is shown as a **hyperlink**; clicking it opens that file and line in an external editor.
- **Multi-select copy** is supported: `Ctrl/Cmd + C` copies the selected items (with stack), `Ctrl/Cmd + Shift + C` copies only the message.
- **Right-click menu**: open the source, show only this member, hide this member, and copy the message, the stack or both.
- **Shortcuts** (while the Console has the focus): `Ctrl/Cmd + F` goes to the search box, `Esc` clears the search, `F8` / `Shift + F8` go to the next / previous error, Enter opens the source.
- Drag the divider between the list and the detail pane to resize them; the height is kept across domain reloads and reopening the window, and comes back when a short window or the lines above had squeezed it.
- The list **auto-scrolls to the newest when pinned to the bottom**; scrolling up pauses auto-scroll, and scrolling back to the bottom resumes it. While scrolled up, `↓ N new` at the bottom counts the logs that arrived; click it to go back to the newest.
- Logs are **persisted across recompiles / domain reloads** (cleared after an editor restart); compile errors are mirrored in automatically, and on consecutive compile failures only the latest batch is kept (matching the native Console).

### Logs from Devices
Logs of a Development Build connected to the editor (a device, an emulator or a build on this computer) also show in the editor's Debugx Console, grouped by member, and are filtered, searched and collapsed like the editor's own:
1. Make a Development Build and keep the `DEBUG_X` macro.
2. Run it and pick the device in the dropdown at the top of the Profiler window or the native Console. A build made with Autoconnect Profiler connects by itself.
3. Keep the Debugx Console window open. The native Console doesn't have to be.

Each message starts with the device's name, such as `AndroidPlayer "Pixel"`. Note that:
- Members are told by the `[Sig: signature]` in the log: **a member with Write name in logs (`LogSignature`) off can't be recognized and stays in `Uncategorized`**, as do logs not printed by Debugx, which a **Text starts with** [member rule](#member-rules) can put under a member.
- Key, color and header come from the members currently configured in the editor. A signature that is no longer configured goes to `Unregistered`.
- By default Unity doesn't send the stack traces of device logs to the editor, so the detail pane usually shows none.
- If nothing arrives, check that `Player Logging` isn't turned off in the same dropdown of the native Console.

### Gear Menu
The gear at the right end of the toolbar opens:
- **While playing (changes what is printed)** (only in Play mode): `Print logs`, `Print member logs`, `Print only` (pick a member, or Off). These rewrite `Debugx`'s runtime state live. (Set per-member switches and minimum levels in `Preferences -> Debugx` or in game code.)
- **Logs to keep**: how many logs the buffer holds. A number below what it holds now first says how many would be lost, and takes effect with `Shrink`.
- **Replace the native Console** and **Enable in-game Console in Play** (auto-create the [In-Game Runtime Overlay](#in-game-runtime-overlay) on the next entry into Play; off by default, **editor Play mode only** — on device you must enable it in code, see that section).
- **Language**: Follow system / 中文 / English, shared with the settings pages.
- **Test logs**: `Awake test log` / `Start test log` / `Update test log`, to quickly confirm Debugx is working.
- **Open Log Folder** (`Logs` under the project root), **Configure Members…** and **My Settings…**.

What a narrow window moved off the toolbar — `Collapse`, `Error Pause`, the net filter and the View options — is here too.

![](Documents/console_editor_2.png)
<!-- Screenshot placeholder: editor Console with the gear menu open -->

### In-Game Runtime Overlay
`DebugxRuntimeConsole` is a UI Toolkit-based in-game log overlay for viewing logs directly on device / in builds. It is **off** by default and auto-creates at startup only when the following conditions are met (it can also be [opened mid-run](#opening-mid-run-and-blocking-game-input)):

1. The project has the `DEBUG_X` macro. The overlay's assembly `DebugxLog.Console.Runtime.UI` only compiles when the macro is present, and the Console's shared layer `DebugxLog.Console` only compiles in the Editor or when the macro is present, so a release build without the macro carries no Console code.
2. The runtime-overlay switch `DebugxStaticData.RuntimeConsoleEnabled` is enabled (off by default):
   - **Editor Play mode**: check **Enable in-game Console in Play** in the gear menu of the Debugx Console (takes effect on the next entry into Play).
   - **Device / builds**: the editor checkbox **is not carried into builds**; you must set `DebugxStaticData.RuntimeConsoleEnabled = true` in your game code (a build's `PlayerPrefs` starts empty, off by default).

> [!NOTE]
> The overlay needs a UI Toolkit Panel Settings asset at `Resources/Debugx/Console`. **The plugin already bundles this asset**, so usually no extra action is needed; if it's missing (stripped / deleted), the overlay won't enable and prints a hint in the Console — in that case just create a Panel Settings named `Console` in a `Debugx` subfolder of any `Resources` folder (a `Console` placed directly under `Resources`, as older versions asked for, is still recognized).
>
> Unity packs every `Resources` folder into the build, so a release build without `DEBUG_X` still carries the assets under `Resources/Debugx` (the Panel Settings, the theme and the icons). A Windows 64-bit IL2CPP build measured about 630 KB, most of it the UI Toolkit default theme and font that the theme pulls in. A project that installed the `.unitypackage` under `Assets/` and cares about this size can delete the `Resources/Debugx` folder on its release branch that has no `DEBUG_X`.

Once the conditions are met, the overlay auto-creates after the first scene loads (`DontDestroyOnLoad`), hidden by default. **How to summon / dismiss:**
- Desktop: press the **backquote key** (`` ` `` / `BackQuote`).
- Touch: **tap with three fingers** simultaneously on the screen.
- Universal: the floating **Debugx** button in the corner of the screen; or call `DebugxRuntimeConsole.SetVisible(true/false)` (namespace `DebugxLog.Console.Runtime`) in your game code to bind your own gesture / hotkey; `SetVisible(true)` creates the overlay first when there is none. This class only exists when `DEBUG_X` is defined, so wrap the call in `#if DEBUG_X`, or the project stops compiling once the macro is removed.

> [!NOTE]
> The backquote key and three-finger gesture work with both the legacy **Input Manager** and the new **Input System**. If your project only enables the new Input System, the scene needs an `EventSystem` (with an Input System UI Input Module); otherwise the overlay's buttons don't receive clicks.

The overlay works and looks much like the editor version:

- **Toolbar**: `Clear`, `Collapse`, search, `Members`, an icon and a count for each of the three levels (click one to hide or show that level) and `More`. `.*`, `Aa` and `Stack` next to the search box switch regex, match case and searching stack traces. The counts follow the filters and the search. `Clear` has to be **held for one second** (guards against accidental clears); on a quick tap the button says `Hold to clear`.
- **List**: each row shows its member as a colored tag (instead of `[Debugx][Sig: Name]`) and the network tag as `S` / `C`; what doesn't fit ends in `…`. A mouse click on the member tag shows only that member. A row whose stack trace alone matches the search ends with `In stack`.
- The **Members** popup picks whose logs are **shown**: check boxes, `All`, `None`, `Only` (just this one) and `Debugx only` (hides plain logs that aren't under a member). Which members are hidden is saved.
- The **More** popup has `Show time` (the time column), `Network` (All / Server / Client), `Copy latest 200` (copies the newest 200 rows) and `Settings…`.
- While a filter hides logs, a line under the toolbar says how many; click a chip such as `Only Blur ×` in it to drop that filter. The button that holds the filter turns blue too.
- The switches in the **Settings** popup **directly rewrite real print behavior**: `Print logs`, `Print member logs`, `Print only` (a single member), per-member switches under `Print from` and, to the right of each member, its lowest level (three icons; the bright ones print, a press goes to the next level). Below them are the buffer capacity, `Logs to keep`, and the folder of the `Log files`.
- **Detail**: appears once a log is selected, with its time, tags, message and stack trace. `Copy` copies the selected logs, `Hide` closes it, and dragging its header changes its height (saved). Internal calls without a source file are folded into `N more internal calls`, which opens them; stack traces in builds usually have no source files at all, and are then shown whole. Source navigation is not supported at runtime.
- On desktop, `Ctrl+Click` toggles a row, `Shift+Click` selects a range, `Ctrl/Cmd+C` copies the selection with stack traces (add `Shift` for messages only), and clicking an empty area clears the selection; on touch, a tap selects a single row.
- A popup closes with `Done` or a press anywhere outside it. That press reaches neither the logs nor the game.


![](Documents/console_ingame_1.png)

**Size and position**


- On desktop, drag the `Debugx` handle in the top left to move the panel and its bottom right corner to resize it (320 × 220 at least). Position and size are saved, and the panel stays on the screen when the resolution changes.
- Left of the close button in the top right is **maximize / restore**. Maximized fills the safe area; restored takes 66% of it unless you resized it, and no less than 320 × 220 (all of it if that doesn't fit). Phones start maximized and desktops don't; your choice is saved.
- The floating button and the panel stay inside the **safe area** (clear of notches and rounded corners) and adjust after a rotation or resolution change.
- On a narrow panel (less than 640 logical units wide, such as a phone) `Collapse` and the three search options are in `More`, which is blue while a search option or the network filter is on. Below 420 the toolbar takes two rows and `More` reads `•••`; below 400 the rows leave out the time, which the detail has.
- On a short panel (less than 320 high, such as a phone in landscape) the detail is to the right of the list and takes no height from it.
- While the panel is closed, the floating button shows how many errors (Error / Exception / Assert, startup ones included) have arrived and turns red; opening the panel resets it.
- When the list is scrolled up, `+N` at its bottom counts the logs that arrived since it left the bottom and pass the current filter; tap it to go back to the bottom.

<!-- Screenshot placeholder: the in-game runtime overlay on device / in Play mode (toolbar + log list + detail) -->

> [!TIP]
> The runtime overlay's ring buffer defaults to 4000 entries; change it under **More > Settings…** > `Logs to keep` (applies on Enter).

#### Opening Mid-Run and Blocking Game Input
When there is no overlay yet, `DebugxRuntimeConsole.SetVisible(true)` creates it and then shows it, without a restart and whatever `RuntimeConsoleEnabled` says (the setting isn't changed; it only decides whether the overlay is created at startup). **Logs from before it was created were not captured and are not in the overlay**; to see the logs of the startup, have it created at startup with `RuntimeConsoleEnabled`.

`DebugxRuntimeConsole.IsVisible` tells whether the panel is open, and the `VisibilityChanged` event is raised with the new value each time it changes, however the panel was opened or closed; disabling or destroying the overlay counts as closing. For example, to block the game's input while the panel is open:

```csharp
using UnityEngine;
#if DEBUG_X
using DebugxLog.Console.Runtime;
#endif

public class BlockInputWhileConsoleOpen : MonoBehaviour
{
    public Behaviour gameInput; // the component that reads the game input

#if DEBUG_X
    private void OnEnable()
    {
        DebugxRuntimeConsole.VisibilityChanged += OnConsoleVisibility;
        OnConsoleVisibility(DebugxRuntimeConsole.IsVisible); // it may be open already
    }

    private void OnDisable() => DebugxRuntimeConsole.VisibilityChanged -= OnConsoleVisibility; // a static event: always unsubscribe

    private void OnConsoleVisibility(bool visible) => gameInput.enabled = !visible;
#endif
}
```

If your code is in an asmdef of its own, reference `DebugxLog.Console.Runtime.UI`.

## 🧩 DebugxManager
`DebugxManager` is **created automatically** at runtime and usually needs no manual management. Its main job is to handle `LogOutput` operations (start/stop recording, set the output path, etc.).  
`DebugxManager` is auto-created at runtime via `[RuntimeInitializeOnLoadMethod]` only when the `DEBUG_X` macro is present. Its `Create()` method is `virtual` so project subclasses can extend it.

## ⚠️ Notes
> [!TIP]
> 1. You must add the `DEBUG_X` macro to your project to enable Debugx, see [Add the DEBUG_X Macro](#2add-the-debug_x-macro).
> 2. If the `DebugxLogger` class isn't generated after updating the plugin, use the menu `Tools -> Debugx -> Regenerate DebugxLogger Class` to force regeneration.
> 3. Versions before `2.3.0` cannot be updated normally due to changes in folder structure and UPM links — remove the old version and reinstall.
> 4. A project may replace `Debug.unityLogger.logHandler` and add a prefix or suffix (a time, a frame number) to the log text; the Debugx Console still recognizes Debugx logs by member. A `logHandler` that hands logs to another thread before printing them is not supported: Debugx logs printed that way may be grouped under Uncategorized.

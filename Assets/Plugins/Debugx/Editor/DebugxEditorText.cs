using System.Collections.Generic;
using System.Linq;

namespace DebugxLog.Editor
{
    /// <summary>
    /// One interface text in both languages; converts to the one in use (<see cref="DebugxEditorLanguage"/>).
    /// 一条界面文字的中英文；转成字符串时取当前语言。
    /// </summary>
    internal readonly struct UiText
    {
        public readonly string Cn, En;

        public UiText(string cn, string en)
        {
            Cn = cn;
            En = en;
        }

        public override string ToString() => DebugxEditorLanguage.IsChinese ? Cn : En;
        public string Format(params object[] args) => string.Format(ToString(), args);
        public static implicit operator string(UiText text) => text.ToString();
    }

    /// <summary>
    /// Every text of the editor interfaces: the Debugx Console, Project Settings, Preferences and their dialogs.
    /// Setting tooltips start with the name in code.
    /// 编辑器界面的全部文字：Debugx Console、Project Settings、Preferences 与它们的对话框。设置项的 tooltip 首行是代码里的名字。
    /// </summary>
    internal static class EditorText
    {
        // What the search box of a settings window finds: both languages, and the names in code (a tooltip's first line).
        // 设置窗口的搜索框能找到的词：两种语言，以及代码里的名字（tooltip 的首行）。
        internal static IEnumerable<string> Keywords(params UiText[] texts) =>
            texts.SelectMany(t => new[] { t.Cn.Split('\n')[0], t.En.Split('\n')[0] }).Distinct();

        // ---------- Common 通用 ----------
        public static readonly UiText Ok = new UiText("确定", "OK");
        public static readonly UiText Cancel = new UiText("取消", "Cancel");
        public static readonly UiText Yes = new UiText("是", "Yes");
        public static readonly UiText Add = new UiText("添加", "Add");
        public static readonly UiText Copied = new UiText("已复制", "Copied");

        // ---------- DEBUG_X missing, and opening one page from another 缺 DEBUG_X，以及互相打开 ----------
        public static readonly UiText DefineMissing = new UiText(
            "当前平台（{0}）没有定义 DEBUG_X，Debugx 什么都不会打印。",
            "DEBUG_X is not defined for this platform ({0}), so Debugx prints nothing.");
        public static readonly UiText DefinePending = new UiText(
            "已添加 DEBUG_X，等编译完成后生效。有编译错误时，要先修好。",
            "DEBUG_X has been added and takes effect once the scripts compile. Fix any compile errors first.");
        public static readonly UiText AddDefine = new UiText("为 {0} 添加…", "Add for {0}…");
        public static readonly UiText AddDefineTitle = new UiText("添加 DEBUG_X？", "Add DEBUG_X?");
        public static readonly UiText AddDefineConfirm = new UiText(
            "会在 {0} 的 Scripting Define Symbols 末尾加上 DEBUG_X，然后重新编译脚本。原有的宏不变。\n\n改的文件是 {1}，保存项目（File > Save Project）后写入，要随项目提交。",
            "Appends DEBUG_X to the Scripting Define Symbols of {0}, then recompiles the scripts. Existing symbols stay.\n\nThis changes {1}, which is written when the project is saved (File > Save Project); commit it.");
        public static readonly UiText AddDefineStandalone = new UiText(
            "Windows、macOS、Linux 共用这一份。", "Windows, macOS and Linux share this list.");
        public static readonly UiText AddDefineProfileSymbols = new UiText(
            "当前启用的 Build Profile“{0}”有自己的宏。DEBUG_X 只加到各配置共用的 Player 设置，不改这个配置。",
            "The active Build Profile \"{0}\" has symbols of its own. DEBUG_X is only added to the Player settings the profiles share; the profile is not changed.");
        public static readonly UiText AddDefineProfileSettings = new UiText(
            "当前启用的 Build Profile“{0}”有自己的一份 Player 设置，所以只加到这个配置里，其他配置不受影响。",
            "The active Build Profile \"{0}\" has Player settings of its own, so DEBUG_X is only added to that profile; the others are not affected.");
        public static readonly UiText AddDefineFailed = new UiText(
            "没能加上 DEBUG_X。请在 Project Settings > Player > Scripting Define Symbols 里手动添加。",
            "DEBUG_X could not be added. Add it by hand under Project Settings > Player > Scripting Define Symbols.");
        public static readonly UiText ConfigureMembers = new UiText("配置成员…", "Configure Members…");
        public static readonly UiText MySettings = new UiText("我的设置…", "My Settings…");
        public static readonly UiText OpenProjectSettings = new UiText("项目设置…", "Project Settings…");
        public static readonly UiText OpenConsole = new UiText("打开 Console", "Open Console");

        public static readonly UiText Language = new UiText("界面语言", "Language");
        public static readonly UiText LanguageSystem = new UiText("跟随系统", "Follow system");
        public static readonly UiText LanguageChinese = new UiText("中文", "中文");
        public static readonly UiText LanguageEnglish = new UiText("English", "English");
        public static readonly UiText LanguageTooltip = new UiText(
            "本机所有工程共用，管 Debugx Console 与两个设置页。",
            "Shared by every project on this machine; used by the Debugx Console and both settings pages.");

        // ---------- Console toolbar 工具栏 ----------
        public static readonly UiText Clear = new UiText("清空", "Clear");
        public static readonly UiText ClearOptions = new UiText("清空时机选项", "Clear-on options");
        public static readonly UiText ClearOnPlay = new UiText("进入 Play 时清空", "Clear on Play");
        public static readonly UiText ClearOnRecompile = new UiText("重编译时清空", "Clear on Recompile");
        public static readonly UiText ClearOnBuild = new UiText("构建时清空", "Clear on Build");
        public static readonly UiText Collapse = new UiText("折叠", "Collapse");
        public static readonly UiText ErrorPause = new UiText("错误暂停", "Error Pause");
        public static readonly UiText Members = new UiText("成员", "Members");
        public static readonly UiText NetAll = new UiText("网络:全部", "Net: All");
        public static readonly UiText NetServer = new UiText("Server", "Server");
        public static readonly UiText NetClient = new UiText("Client", "Client");
        public static readonly UiText CollapseTooltip = new UiText("把相同的日志合成一行。", "Show identical logs as one row.");
        public static readonly UiText ErrorPauseTooltip = new UiText(
            "Play 中打出错误时暂停，与原生 Console 共用。", "Pause Play mode when an error is logged. Shared with the native Console.");
        public static readonly UiText MembersTooltip = new UiText("按成员过滤，只影响显示。", "Filter by member; view only.");
        public static readonly UiText ViewTooltip = new UiText("列表与详情里显示什么。", "What the list and the detail pane show.");
        public static readonly UiText SettingsTooltip = new UiText("设置", "Settings");
        public static readonly UiText LogCountTooltip = new UiText("显示或藏起普通日志。", "Show or hide logs.");
        public static readonly UiText WarningCountTooltip = new UiText("显示或藏起警告。", "Show or hide warnings.");
        public static readonly UiText ErrorCountTooltip = new UiText("显示或藏起错误。", "Show or hide errors.");
        public static readonly UiText NetTooltip = new UiText(
            "按网络标签过滤：全部 / 仅 Server / 仅 Client。游戏代码调用过 Debugx.SetServerCheck 后日志才带标签。",
            "Filter by network tag: All / Server only / Client only. Logs carry a tag once game code has called Debugx.SetServerCheck.");

        // ---------- Console search 搜索 ----------
        public static readonly UiText SearchRegex = new UiText("正则表达式", "Regular expression");
        public static readonly UiText SearchMatchCase = new UiText("区分大小写", "Match case");
        public static readonly UiText SearchStack = new UiText("连堆栈一起搜", "Search stack traces too");
        public static readonly UiText ListSeparator = new UiText("、", ", ");
        public static readonly UiText SearchStackShort = new UiText("堆栈", "Stack");
        public static readonly UiText Search = new UiText("搜索", "Search");
        public static readonly UiText SearchInvalidRegex =
            new UiText("正则写错，已按普通文本搜索：", "Invalid regex, searching as plain text: ");
        public static readonly UiText SearchSlowRegex =
            new UiText("这个正则太慢，已按普通文本搜索。", "This regex is too slow, searching as plain text.");

        // ---------- Console members and list 成员与列表 ----------
        public static readonly UiText SelectAll = new UiText("全选", "All");
        public static readonly UiText SelectNone = new UiText("全不选", "None");
        public static readonly UiText Only = new UiText("只看", "Only");
        public static readonly UiText ViewOnly = new UiText("只影响显示", "View only");
        public static readonly UiText Unregistered = new UiText("未登记", "Unregistered");
        public static readonly UiText Uncategorized = new UiText("未分类", "Uncategorized");
        public static readonly UiText CopyMessageAndStack = new UiText("复制消息和堆栈", "Copy Message + Stack");
        public static readonly UiText CopyMessage = new UiText("复制消息", "Copy Message");
        public static readonly UiText CopyStack = new UiText("复制堆栈", "Copy Stack");
        public static readonly UiText Copy = new UiText("复制", "Copy");
        public static readonly UiText OpenSource = new UiText("打开源码", "Open Source");
        public static readonly UiText OnlyShow = new UiText("只看 {0}", "Only show {0}");
        public static readonly UiText Hide = new UiText("隐藏 {0}", "Hide {0}");
        public static readonly UiText InStack = new UiText("命中堆栈", "In stack");
        public static readonly UiText NewLogs = new UiText("↓ {0} 条新日志", "↓ {0} new");
        public static readonly UiText FrameOf = new UiText("第 {0} 帧", "frame {0}");
        public static readonly UiText MoreInternalCalls = new UiText("还有 {0} 行内部调用", "{0} more internal calls");
        public static readonly UiText HideInternalCalls = new UiText("收起内部调用", "Hide internal calls");
        public static readonly UiText DetailHint = new UiText(
            "点一条日志看详情　双击打开源码", "Click a log for details, double-click to open its source");
        public static readonly UiText NoMatchingLogs = new UiText("没有符合条件的日志", "No matching logs");
        public static readonly UiText NoLogsYet = new UiText("还没有日志", "No logs yet");
        public static readonly UiText CopyExample = new UiText("复制这行", "Copy This Line");
        public static readonly UiText DroppedOldest = new UiText(
            "已丢弃 {0} 条最旧的日志（最多保留 {1} 条）", "Dropped the oldest {0} logs (keeps {1})");
        public static readonly UiText Dropped = new UiText("已丢弃 {0} 条日志", "Dropped {0} logs");
        public static readonly UiText DroppedTooltip = new UiText(
            "自上次清空起丢弃的日志：缓冲已满时丢最旧的；日志来得太快时丢新来的。",
            "Logs dropped since the last Clear: the oldest ones when the buffer is full, new ones when they arrive too fast.");

        // ---------- Console notices 提示条 ----------
        public static readonly UiText NotPrinted = new UiText("运行中有日志不会打印：{0}。", "Some logs are not being printed: {0}.");
        public static readonly UiText PrintLogsIsOff = new UiText("“打印日志”已关", "Print logs is off");
        public static readonly UiText PrintMemberLogsIsOff = new UiText("“打印成员日志”已关", "Print member logs is off");
        public static readonly UiText OnlyOnePrints = new UiText("只打印 {0}", "only {0} prints");
        public static readonly UiText TurnBackOn = new UiText("重新打开", "Turn Back On");
        public static readonly UiText HiddenByFilters =
            new UiText("过滤藏了 {0} 条，其中错误 {1} 条", "{0} hidden by filters, {1} errors");
        public static readonly UiText ClearFilters = new UiText("全部清除", "Clear All");
        public static readonly UiText ChipOnly = new UiText("只看 {0}", "Only {0}");
        public static readonly UiText ChipHiding = new UiText("不看 {0}", "Hiding {0}");
        public static readonly UiText ChipMembersHidden = new UiText("藏起 {0} 个成员", "{0} members hidden");
        public static readonly UiText ChipNoMember = new UiText("成员全部藏起", "All members hidden");
        public static readonly UiText ChipDebugxOnly = new UiText("只看 Debugx", "Debugx only");

        // ---------- Console view menu “显示”下拉窗 ----------
        public static readonly UiText View = new UiText("显示", "View");
        public static readonly UiText DebugxOnly = new UiText("只看 Debugx（藏起未分类）", "Debugx only (hide uncategorized)");
        public static readonly UiText DebugxOnlyTooltip = new UiText(
            "只显示 Debugx 打印的日志，以及由 Project Settings > Debugx 里的规则归入成员的日志。",
            "Show only logs printed by Debugx, and logs put under a member by a rule in Project Settings > Debugx.");
        public static readonly UiText Time = new UiText("时间", "Time");
        public static readonly UiText TimeTooltip = new UiText("在每行左侧显示日志时间。", "Show the log time at the start of each row.");
        public static readonly UiText FrameNumber = new UiText("帧号", "Frame number");
        public static readonly UiText FrameNumberTooltip = new UiText(
            "在时间后面显示打出日志时的帧号（Time.frameCount）；取不到时显示“-”。",
            "Show the frame (Time.frameCount) the log was printed in, after the time; \"-\" when it isn't known.");
        public static readonly UiText MemberTags = new UiText("成员标签（关掉显示原文）", "Member tags (off: original text)");
        public static readonly UiText MemberTagsTooltip = new UiText(
            "把日志开头的 [Debugx]、[Sig: 名称] 换成标签，单击标签只看这个成员。复制与搜索不受影响。",
            "Shows a tag instead of the [Debugx] and [Sig: Name] a log starts with; click it to show only that member. Copy and search are not affected.");
        public static readonly UiText LinesPerRow = new UiText("每行显示几行", "Lines per row");
        public static readonly UiText LinesPerRowTooltip = new UiText(
            "列表每行显示消息的前几行（按消息里的换行，不自动折行）。",
            "How many lines of the message a list row shows (the message's own line breaks; no word wrap).");
        public static readonly UiText InternalCalls = new UiText("堆栈里的内部调用", "Internal calls in stack traces");
        public static readonly UiText InternalCallsTooltip = new UiText(
            "详情里一直显示没有源文件的帧（引擎与 Debugx 内部），不收起。",
            "Always show the frames without a source file (engine and Debugx internals) in the detail pane.");

        // ---------- Console settings menu 齿轮下拉窗 ----------
        public static readonly UiText LogsToKeep = new UiText("最多保留（条）", "Logs to keep");
        public static readonly UiText LogsToKeepTooltip =
            new UiText("最多保留多少条日志，超出后丢弃最旧的。", "How many logs to keep; the oldest are dropped beyond this.");
        public static readonly UiText ReplaceNativeConsole = new UiText("代替 Unity 自带的 Console", "Replace the native Console");
        public static readonly UiText ReplaceNativeConsoleTooltip = new UiText(
            "开启后，只要本窗口开着，原生 Console 一旦被打开（点击底部状态栏日志、Ctrl+Shift+C、菜单等）就会被关闭，并改为聚焦 Debugx Console；清空本窗口时也会同步清空原生日志与底部状态栏。本窗口只在打开期间采集日志，所以它关着时原生 Console 照常可用。仅影响本机编辑器。",
            "When on and this window is open, Unity's native Console is closed as soon as it opens (clicking the status-bar log, Ctrl+Shift+C, the menu, ...) and the Debugx Console is focused instead; clearing this window also clears the native logs and the bottom status bar. This window only captures logs while it is open, so while it is closed the native Console works as usual. Local editor only.");
        public static readonly UiText InGameConsole = new UiText("Play 时启用游戏内 Console", "Enable in-game Console in Play");
        public static readonly UiText InGameConsoleTooltip = new UiText(
            "控制游戏内覆盖层 Console 是否在进入 Play 时自建（下次 Play 生效）。默认关闭——编辑器里通常用不到（本窗口已够用）。此勾选只存在本机本项目的编辑器设置里，不影响构建；实机需在游戏代码中置 DebugxStaticData.RuntimeConsoleEnabled = true。",
            "Whether the in-game overlay Console self-creates on entering Play (applies next Play). Off by default — usually not needed in the Editor (this window covers it). This tick is only stored in this project's editor settings on this machine and does NOT affect a build; enable it in-build via DebugxStaticData.RuntimeConsoleEnabled = true in game code.");
        public static readonly UiText RuntimeSwitches = new UiText("运行中的开关（真正不打印）", "While playing (changes what is printed)");
        public static readonly UiText PrintLogs = new UiText("打印日志", "Print logs");
        public static readonly UiText PrintMemberLogs = new UiText("打印成员日志", "Print member logs");
        public static readonly UiText PrintOnly = new UiText("只打印", "Print only");
        public static readonly UiText Off = new UiText("不限", "Off");
        public static readonly UiText LogsWillBeLost = new UiText("会丢掉最旧的 {0} 条日志。", "The oldest {0} logs will be lost.");
        public static readonly UiText Shrink = new UiText("改小", "Shrink");
        public static readonly UiText TestLogs = new UiText("测试打印", "Test logs");
        public static readonly UiText AwakeTestLog = new UiText("Awake 测试打印", "Awake test log");
        public static readonly UiText StartTestLog = new UiText("Start 测试打印", "Start test log");
        public static readonly UiText UpdateTestLog = new UiText("Update 测试打印", "Update test log");
        public static readonly UiText OpenLogFolder = new UiText("打开日志文件夹", "Open Log Folder");

        // ---------- Settings pages 设置页 ----------
        public static readonly UiText ProjectSettingsNote = new UiText(
            "项目设置，随项目提交，所有人共用。开关与日志文件的值用于打包；在编辑器里，每个人以自己的 Preferences 为准。",
            "Committed with the project and shared by everyone. The switches and log file options apply to builds; in the editor each person uses their own Preferences.");
        public static readonly UiText PreferencesNote = new UiText(
            "只影响你自己在编辑器里看到的，不提交，也不影响打包。",
            "Only affects you, in the editor. Not committed, and not used by builds.");
        public static readonly UiText InspectorNote = new UiText(
            "禁止直接修改配置资源文件，请通过 Edit > Project Settings > Debugx 界面修改。",
            "Do not modify the configuration asset directly. Please use the Edit > Project Settings > Debugx page to make changes.");

        public static readonly UiText AutoSave = new UiText("自动保存", "Auto save");
        public static readonly UiText AutoSaveTooltip = new UiText(
            "自动保存配置资源，自动保存时在修改内容时会有卡顿。",
            "Automatically save the configuration asset. There may be a lag while content is being modified.");
        public static readonly UiText Unsaved = new UiText("有改动没保存", "Unsaved changes");
        public static readonly UiText Save = new UiText("保存", "Save");
        public static readonly UiText AssetReadOnly = new UiText(
            "{0} 是只读的，改动还没有保存，也没有重新生成 DebugxLogger。把它签出（或去掉只读），再点“保存”。",
            "{0} is read-only, so the changes are not saved and DebugxLogger is not regenerated yet. Check the file out (or make it writable), then press Save.");
        public static readonly UiText StoredIn = new UiText("设置保存在", "Stored in");

        public static readonly UiText Reset = new UiText("重置", "Reset");
        public static readonly UiText ResetSwitches = new UiText("重置开关与日志文件…", "Reset Switches and Log Files…");
        public static readonly UiText ResetSwitchesNote = new UiText(
            "也会重置每个成员的打印、最低级别、写上名称", "Also resets each member's Print, Lowest level and Write name");
        public static readonly UiText ResetSwitchesConfirm = new UiText(
            "确认要重置开关与日志文件选项吗？\n成员不会被删除，但每个成员的打印、最低级别和“日志里写上名称”也会重置。",
            "Reset the switches and log file options?\nNo member is removed, but each member's Print, Lowest level and Write name in logs are reset too.");
        public static readonly UiText ResetMemberSwitches = new UiText("只重置成员的开关…", "Reset Member Switches Only…");
        public static readonly UiText ResetMemberSwitchesNote = new UiText(
            "打印、最低级别、写上名称；名称、Key、颜色不动", "Print, Lowest level and Write name; names, keys and colors stay");
        public static readonly UiText ResetMemberSwitchesConfirm = new UiText(
            "确认要重置所有成员的开关吗？", "Reset the switches of all members?");
        public static readonly UiText RestorePresets = new UiText("还原预设成员…", "Restore Preset Members…");
        public static readonly UiText RestorePresetsNote = new UiText(
            "只动 Normal 与 Master，全部字段", "Normal and Master only, every field");
        public static readonly UiText RestorePresetsConfirm = new UiText(
            "确认要还原所有预设成员吗？", "Restore all preset members?");

        public static readonly UiText More = new UiText("更多", "More");
        public static readonly UiText ReassignColors = new UiText("重新分配颜色…", "Reassign Colors…");
        public static readonly UiText ReassignColorsNote = new UiText(
            "自定义成员按数量平均分开色相", "Spreads the custom members evenly over the hues");
        public static readonly UiText ReassignColorsConfirm = new UiText(
            "确认要重分配所有自定义成员的颜色吗？", "Reassign the colors of all custom members?");
        public static readonly UiText AdaptColors = new UiText("颜色配合当前皮肤…", "Adapt Colors to Editor Skin…");
        public static readonly UiText AdaptColorsNote = new UiText(
            "所有成员；改的是项目设置，会影响其他人", "All members; changes the project settings, so everyone gets them");
        public static readonly UiText AdaptColorsConfirm = new UiText(
            "确认要按当前编辑器皮肤调整所有成员的颜色吗？", "Adapt the colors of all members to the current editor skin?");
        public static readonly UiText RegenerateLogger = new UiText("重新生成 DebugxLogger", "Regenerate DebugxLogger");
        public static readonly UiText RegenerateLoggerNote = new UiText(
            "保存时会自动生成，成员和代码对不上时才用", "Done on every save; only for when members and code don't match");

        public static readonly UiText SwitchesAtStartup = new UiText("启动时的开关", "Switches at Startup");
        public static readonly UiText TipEnableLog = new UiText(
            "enableLogDefault\n启动时是否打印日志。", "enableLogDefault\nWhether logs are printed when the game starts.");
        public static readonly UiText TipEnableLogMember = new UiText(
            "enableLogMemberDefault\n启动时是否打印成员日志。", "enableLogMemberDefault\nWhether member logs are printed when the game starts.");
        public static readonly UiText AllowUnregistered = new UiText("没登记的成员也能打印", "Allow unregistered members");
        public static readonly UiText TipAllowUnregistered = new UiText(
            "allowUnregisteredMember\n用没登记过的 Key 打印时是否照样打印。",
            "allowUnregisteredMember\nWhether a log with a key no member has is still printed.");
        public static readonly UiText PrintOnlyOneMember = new UiText("只打印一个成员", "Print only one member");
        public static readonly UiText TipPrintOnlyOneMember = new UiText(
            "logThisKeyMemberOnlyDefault\n启动时只打印这个成员。选中的成员已被删除时等于不限。",
            "logThisKeyMemberOnlyDefault\nPrint only this member when the game starts. A deleted member counts as off.");

        public static readonly UiText DuplicateKeys = new UiText(
            "Key 重复：{0}。共用 Key 的成员会显示成同一个成员、一起开关。改成不同的 Key 之前，不会重新生成 DebugxLogger。",
            "Duplicate keys: {0}. Members sharing a key print as the same member and are switched together. DebugxLogger is not regenerated until each member has its own key.");
        public static readonly UiText AddMember = new UiText("新增成员", "Add Member");
        public static readonly UiText FindMember = new UiText("找成员", "Find member");
        public static readonly UiText NoMemberFound = new UiText("没有符合的成员", "No matching member");
        public static readonly UiText NoCustomMembers = new UiText("还没有自定义成员", "No custom members yet");
        public static readonly UiText Preset = new UiText("预设", "preset");
        public static readonly UiText SelectAMember = new UiText(
            "点一行，在这里改名称、Key、前缀文字等。", "Click a row to edit its name, key, header text and more here.");
        public static readonly UiText PresetLocked = new UiText("预设成员，名称与 Key 不能改", "Preset: its name and key can't be changed");
        public static readonly UiText NoMethods = new UiText("这个名称生成不了方法", "No methods can be made from this name");
        public static readonly UiText RulesFollowKey = new UiText("改了以后，成员规则会跟着改", "Member rules follow a change");
        public static readonly UiText WriteNameHint = new UiText(
            "关掉后，真机日志认不出成员", "If off, a device's logs can't be assigned to the member");
        public static readonly UiText DeleteMember = new UiText("删除成员…", "Delete Member…");
        public static readonly UiText DeleteMemberConfirm = new UiText(
            "确认要删除成员 {0} 吗？它在 DebugxLogger 中的方法会被删除，调用这些方法的代码将无法编译。",
            "Delete member {0}? Its DebugxLogger methods are removed, so code that calls them will no longer compile.");
        public static readonly UiText MoveMember = new UiText("调整成员顺序？", "Move the member?");
        public static readonly UiText MoveMemberConfirm = new UiText(
            "这些成员的名称转成方法名后相同，靠顺序加 _2 区分。调整后，它们在 DebugxLogger 里的方法会变：\n\n{0}\n\n调用这些方法的代码会打到另一个成员名下，或者编译不过。",
            "The names of these members give the same method name, and their order decides which one gets _2. Moving changes their DebugxLogger methods:\n\n{0}\n\nCode that calls them prints as the other member, or no longer compiles.");
        public static readonly UiText MoveAnyway = new UiText("仍然调整", "Move Anyway");

        public static readonly UiText Print = new UiText("打印", "Print");
        public static readonly UiText TipPrint = new UiText(
            "enableDefault\n启动时是否打印这个成员，运行中可在 Debugx Console 里改。",
            "enableDefault\nWhether the member prints at startup; it can be switched while playing.");
        public static readonly UiText LowestLevel = new UiText("最低级别", "Lowest level");
        public static readonly UiText LevelAll = new UiText("全部", "All");
        public static readonly UiText LevelWarnings = new UiText("警告和错误", "Warnings + errors");
        public static readonly UiText LevelErrors = new UiText("只有错误", "Errors only");
        public static readonly UiText MinLevelNote = new UiText(
            "低于最低级别的日志不打印，日志文件里也没有。“打印”关着的成员什么都不打印。",
            "Logs below the lowest level are not printed, nor written to the log file. A member with Print off prints nothing.");
        public static readonly UiText TipLowestLevel = new UiText(
            "minLevelDefault\n与 Debugx Console 里的显示过滤是两回事。",
            "minLevelDefault\nNot the same as the display filters of the Debugx Console.");
        public static readonly UiText Name = new UiText("名称", "Name");
        public static readonly UiText TipName = new UiText("signature\n成员的名称。", "signature\nThe member's name.");
        public static readonly UiText WriteName = new UiText("日志里写上名称", "Write name in logs");
        public static readonly UiText TipWriteName = new UiText(
            "logSignature\n是否在日志文本里写上成员名称。", "logSignature\nWhether the member's name is written into the log text.");
        public static readonly UiText Key = new UiText("Key", "Key");
        public static readonly UiText TipKey = new UiText(
            "key\n调用 Debugx.Log(key, …) 时用的数字。", "key\nThe number used in Debugx.Log(key, …).");
        public static readonly UiText HeaderText = new UiText("前缀文字", "Header text");
        public static readonly UiText TipHeaderText = new UiText(
            "header\n打印时加在消息前面的文字。", "header\nText printed in front of the message.");
        public static readonly UiText MemberColor = new UiText("颜色", "Color");
        public static readonly UiText TipMemberColor = new UiText("color\n日志的颜色。", "color\nThe color of the member's logs.");
        public static readonly UiText AdaptColor = new UiText("适配皮肤", "Adapt");
        public static readonly UiText AdaptColorTooltip = new UiText(
            "按当前编辑器皮肤调整这个颜色：Dark 皮肤时变亮，Light 皮肤时变暗。",
            "Re-tint this color for the current editor skin: brighter in Dark mode, darker in Light mode.");

        public static readonly UiText MemberRules = new UiText("成员规则", "Member Rules");
        public static readonly UiText MemberRulesNote = new UiText(
            "把插件、引擎和 Debug.Log 的日志归到某个成员，从上往下取第一条匹配的。只影响 Debugx Console 里的显示与过滤，而且只影响之后的日志。",
            "Puts logs from plugins, the engine and Debug.Log under a member; the first match from the top wins. Only affects display and filtering in the Debugx Console, and only later logs.");
        public static readonly UiText TipRules = new UiText(
            "memberRules\n文字开头：日志文本的开头。命名空间：打印日志的代码的命名空间，含子命名空间。程序集：它所在的程序集，不带 .dll。后两种需要日志有堆栈。",
            "memberRules\nText starts with: the start of the log's text. Namespace: that of the code that logged, child namespaces included. Assembly: its assembly, without .dll. The last two need the log to have a stack trace.");
        public static readonly UiText RuleType = new UiText("类型", "Type");
        public static readonly UiText RuleMatch = new UiText("匹配什么（区分大小写）", "Match (case-sensitive)");
        public static readonly UiText RuleMember = new UiText("归到", "Member");
        public static readonly UiText RuleTextStart = new UiText("文字开头", "Text starts with");
        public static readonly UiText RuleNamespace = new UiText("命名空间", "Namespace");
        public static readonly UiText RuleAssembly = new UiText("程序集", "Assembly");
        public static readonly UiText RuleTextStartHint = new UiText(
            "填日志开头的几个字，例如 [UI]", "The first characters of the log, e.g. [UI]");
        public static readonly UiText RuleNamespaceHint = new UiText("填命名空间，例如 Vendor.Lib", "A namespace, e.g. Vendor.Lib");
        public static readonly UiText RuleAssemblyHint = new UiText(
            "填程序集，例如 Vendor.Lib.Runtime", "An assembly, e.g. Vendor.Lib.Runtime");
        public static readonly UiText DeletedMember = new UiText("已删除 ({0})", "deleted ({0})");
        public static readonly UiText RulesWithoutEffect = new UiText(
            "标红的规则不生效：成员已被删除，或内容只有空格。",
            "The rules in red have no effect: the member was deleted, or the text is only spaces.");

        public static readonly UiText LogFiles = new UiText("日志文件", "Log Files");
        public static readonly UiText WriteLogFiles = new UiText("写日志文件", "Write log files");
        public static readonly UiText TipWriteLogFiles = new UiText(
            "logOutput\n把日志写到本地文件（启动前设置，运行中改无效）。编辑器中写到项目的 Logs 文件夹，真机上的目录随平台。",
            "logOutput\nWrite logs to local files (set before the game starts). In the editor they go to the project's Logs folder; on a device the folder depends on the platform.");
        public static readonly UiText StackTraces = new UiText("哪些日志带上堆栈", "Include stack traces for");
        public static readonly UiText TipStackTraces = new UiText(
            "enableLogStackTrace, enableWarningStackTrace, enableErrorStackTrace\n日志文件里，哪几种日志带上堆栈。",
            "enableLogStackTrace, enableWarningStackTrace, enableErrorStackTrace\nWhich logs have their stack trace in the log file.");
        public static readonly UiText StackTraceLogs = new UiText("普通", "Logs");
        public static readonly UiText StackTraceWarnings = new UiText("警告", "Warnings");
        public static readonly UiText StackTraceErrors = new UiText("错误", "Errors");
        public static readonly UiText RecordNonDebugx = new UiText("也写入不是 Debugx 打的日志", "Also write non-Debugx logs");
        public static readonly UiText TipRecordNonDebugx = new UiText(
            "recordAllNonDebugxLogs\n关闭时也会写入非 Debugx 的 Error、Exception 和 Assert。",
            "recordAllNonDebugxLogs\nNon-Debugx errors, exceptions and asserts are written even when this is off.");

        // ---------- Preferences ----------
        public static readonly UiText Interface = new UiText("界面", "Interface");
        public static readonly UiText WhichMembersPrint = new UiText("打印哪些成员", "Which Members Print");
        public static readonly UiText EnableAll = new UiText("全开", "All On");
        public static readonly UiText DisableAll = new UiText("全关", "All Off");
        public static readonly UiText NoMembers = new UiText("没有配置任何成员。", "No members have been configured.");
        public static readonly UiText DifferentFromProject = new UiText("{0} 项与项目不同", "{0} differ from project");
        public static readonly UiText DifferentShort = new UiText("{0} 项不同", "{0} differ");
        public static readonly UiText SameAsProject = new UiText("与项目一致", "Same as project");
        public static readonly UiText ProjectValue = new UiText("项目：{0}", "Project: {0}");
        public static readonly UiText ValueOn = new UiText("开", "on");
        public static readonly UiText ValueOff = new UiText("关", "off");
        public static readonly UiText ValueNone = new UiText("都不带", "none");
        public static readonly UiText Prints = new UiText("打印", "prints");
        public static readonly UiText PrintsNot = new UiText("不打印", "doesn't print");
        public static readonly UiText Revert = new UiText("还原", "Revert");
        public static readonly UiText RevertSwitchTooltip = new UiText(
            "改成与项目相同的值。项目以后再改，这里不会跟着变。",
            "Sets it to the project's value. It doesn't follow later changes of the project.");
        public static readonly UiText RevertMemberTooltip = new UiText(
            "删掉你给这个成员单独设的打印与最低级别，以后跟着项目走。",
            "Removes your own Print and Lowest level for this member; from then on it follows the project.");
        public static readonly UiText RevertAll = new UiText("全部还原", "Revert All");
        public static readonly UiText RevertAllConfirm = new UiText(
            "把你的设置还原成和项目一样？\n\n开关与日志文件：改成与项目相同的值，项目以后再改，不会跟着变。\n成员的打印与最低级别：删掉你自己的记录，以后跟着项目走。\n\n界面语言不变。",
            "Make your settings the same as the project's?\n\nSwitches and log files: set to the project's values; they don't follow later changes of the project.\nPrint and Lowest level of the members: your own are removed; from then on they follow the project.\n\nThe language stays.");

        // ---------- Tools menu dialog 菜单对话框 ----------
        public static readonly UiText CreateAssetTitle = new UiText("创建 Debugx 项目配置资源", "Create DebugxProjectSettings Asset");
        public static readonly UiText CreateAssetOverwrite = new UiText(
            "Debugx 项目配置资源已经存在，是否创建一个新的并覆盖？",
            "The DebugxProjectSettings asset already exists. Create a new one and overwrite it?");
    }
}

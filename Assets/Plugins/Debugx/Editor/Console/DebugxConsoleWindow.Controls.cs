using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — member filter (B1) and the runtime source switches + test toggles absorbed from the old
    /// DebugxConsole control panel. Kept in a partial file to keep the main viewer file focused.
    /// Debugx Console —— 成员过滤（B1），以及从旧 DebugxConsole 控制面板吸收来的运行时源头开关 + 测试开关。
    /// 拆到 partial 文件，让主查看器文件保持聚焦。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private ToolbarButton _memberButton;
        private ToolbarButton _netButton;
        private ToolbarToggle _editorPanelToggle;
        private VisualElement _editorPanel;
        private bool _editorPanelVisible;

        // ---------- Member filter (B1) ----------

        private void ShowMemberMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(L("全部", "All")), _criteria.VisibleMemberKeys == null, () =>
            {
                _criteria.VisibleMemberKeys = null;
                OnCriteriaChanged();
            });
            menu.AddSeparator(string.Empty);

            foreach (KeyValuePair<int, string> item in MemberMenuItems())
            {
                int key = item.Key;
                menu.AddItem(new GUIContent(item.Value), IsMemberVisible(key), () => ToggleMember(key));
            }

            menu.ShowAsContext();
        }

        // The members in the menu (key, text), each with its number of logs in the buffer.
        // 菜单里的各成员（key，文字），带各自在缓冲里的日志条数。
        private List<KeyValuePair<int, string>> MemberMenuItems()
        {
            var items = new List<KeyValuePair<int, string>>();
            void Add(int key, string name) =>
                items.Add(new KeyValuePair<int, string>(key, $"{name} ({_store.Statistics.CountForMember(key)})"));

            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            if (settings != null && settings.members != null)
            {
                foreach (DebugxMemberInfo m in settings.members)
                {
                    if (m == null) continue;
                    Add(m.key, $"[{m.key}] {(string.IsNullOrEmpty(m.signature) ? "Member" : m.signature)}");
                }
            }

            // Pseudo-members that are NOT in the configured member list but still appear as entries. They must be listed
            // here (and in BuildAllMemberKeySet) or narrowing the filter would silently and unrecoverably hide them.
            // Admin = LogAdm channel (key 0); Unregistered = a log from an unknown key; Uncategorized = non-Debugx logs.
            // (The runtime Console derives these from the buffer, so this keeps the two front-ends consistent.)
            // 不在配置成员列表里、但仍会作为条目出现的伪成员。必须在此列出（并纳入 BuildAllMemberKeySet），否则收窄过滤会静默且
            // 不可恢复地隐藏它们。Admin = LogAdm 通道（key 0）；Unregistered = 未知 key 的日志；Uncategorized = 非 Debugx 日志。
            //（运行时 Console 从缓冲派生这些项，故此举使两个前端保持一致。）
            if (settings != null && settings.AdminInfo != null)
                Add(settings.AdminInfo.key, $"[{settings.AdminInfo.key}] {settings.AdminInfo.signature}");
            Add(DebugxRawLog.UnregisteredKey, L("未注册", "Unregistered"));
            Add(DebugxLogEntry.UncategorizedKey, L("未分类", "Uncategorized"));
            return items;
        }

        private bool IsMemberVisible(int key)
            => _criteria.VisibleMemberKeys == null || _criteria.VisibleMemberKeys.Contains(key);

        private void ToggleMember(int key)
        {
            HashSet<int> keys = _criteria.VisibleMemberKeys;
            if (keys == null)
            {
                // Was "all": materialize the full set so unchecking this one narrows the selection.
                // 原为“全部”：先具体化为全集，取消勾选此项即为收窄选择。
                keys = BuildAllMemberKeySet();
                _criteria.VisibleMemberKeys = keys;
            }

            if (!keys.Remove(key)) keys.Add(key);
            OnCriteriaChanged();
        }

        // Shared with the runtime Console so both narrow the same member universe (pseudo-members included).
        // 与运行时 Console 共用，使两边收窄的是同一个成员全集（含伪成员）。
        private static HashSet<int> BuildAllMemberKeySet() => LogFilterCriteria.CreateAllMemberKeySet();

        // ---------- Net tag filter ----------

        // All -> Server -> Client, like the runtime Console. 全部→Server→Client，与运行时 Console 一致。
        private void CycleNetTag()
        {
            switch (_criteria.NetTagMode)
            {
                case NetTagFilterMode.All: _criteria.NetTagMode = NetTagFilterMode.Server; break;
                case NetTagFilterMode.Server: _criteria.NetTagMode = NetTagFilterMode.Client; break;
                default: _criteria.NetTagMode = NetTagFilterMode.All; break;
            }
            UpdateNetButtonText();
            OnCriteriaChanged();
        }

        private void UpdateNetButtonText()
        {
            switch (_criteria.NetTagMode)
            {
                case NetTagFilterMode.Server: _netButton.text = L("网络:服务端", "Net: S"); break;
                case NetTagFilterMode.Client: _netButton.text = L("网络:客户端", "Net: C"); break;
                default: _netButton.text = L("网络:全部", "Net: All"); break;
            }
            _netButton.tooltip = L("按网络标签过滤：全部 / 仅 Server / 仅 Client。游戏代码调用过 Debugx.SetServerCheck 后日志才带标签。",
                "Filter by network tag: All / Server only / Client only. Logs carry a tag once game code has called Debugx.SetServerCheck.");
        }

        // ---------- Clear dropdown (native-style Clear-on options) ----------

        private void ShowClearMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(L("进入 Play 时清空", "Clear on Play")), _clearOnPlay,
                () => { _clearOnPlay = !_clearOnPlay; SavePrefs(); });
            menu.AddItem(new GUIContent(L("重编译时清空", "Clear on Recompile")), _clearOnRecompile,
                () => { _clearOnRecompile = !_clearOnRecompile; SavePrefs(); });
            menu.AddItem(new GUIContent(L("构建时清空", "Clear on Build")), _clearOnBuild,
                () => { _clearOnBuild = !_clearOnBuild; SavePrefs(); });
            menu.ShowAsContext();
        }

        // ---------- Search options ----------

        // The menu of the search box's magnifier; rebuilt when the language changes. 搜索框放大镜的菜单；切换语言时重建。
        private void BuildSearchMenu()
        {
            DropdownMenu menu = _searchField.menu;
            menu.ClearItems();
            AddOption(L("正则表达式", "Regular Expression"), () => _criteria.Search.UseRegex, on => _criteria.Search.UseRegex = on);
            AddOption(L("区分大小写", "Match Case"), () => _criteria.Search.CaseSensitive, on => _criteria.Search.CaseSensitive = on);
            AddOption(L("搜索堆栈", "Search Stack Trace"), () => _criteria.Search.SearchStackTrace, on => _criteria.Search.SearchStackTrace = on);

            void AddOption(string text, Func<bool> get, Action<bool> set) => menu.AppendAction(text,
                _ => { set(!get()); OnCriteriaChanged(); },
                _ => get() ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
        }

        // Tooltip and text color of the search box: the options that are on (they persist, the text doesn't), and why the regex
        // is not in use. 搜索框的 tooltip 与文字颜色：已开启的选项（选项会保留，搜索文字不会），以及正则为何没有生效。
        private void UpdateSearchState()
        {
            LogFilter filter = _store.Filter;
            _shownSearchError = filter.SearchError;

            var on = new List<string>();
            if (_criteria.Search.UseRegex) on.Add(L("正则表达式", "Regular Expression"));
            if (_criteria.Search.CaseSensitive) on.Add(L("区分大小写", "Match Case"));
            if (_criteria.Search.SearchStackTrace) on.Add(L("搜索堆栈", "Search Stack Trace"));
            string tip = on.Count > 0
                ? L("已开启：", "On: ") + string.Join(L("、", ", "), on) + "\n"
                : string.Empty;
            tip += L("点放大镜设置搜索选项。", "Click the magnifier for search options.");

            switch (_shownSearchError)
            {
                case SearchError.InvalidRegex:
                    tip = L("正则写错，已按普通文本搜索：", "Invalid regex, searching as plain text: ") + filter.InvalidRegexMessage + "\n" + tip;
                    break;
                case SearchError.RegexTooSlow:
                    tip = L("这个正则太慢，已按普通文本搜索。", "This regex is too slow, searching as plain text.") + "\n" + tip;
                    break;
            }
            _searchField.tooltip = tip;
            _searchField.Q(TextField.textInputUssName).style.color = _shownSearchError == SearchError.None
                ? new StyleColor(StyleKeyword.Null)
                : DebugxConsoleStyle.SearchErrorColor;
        }

        // ---------- Runtime source switches + Test (absorbed from the old DebugxConsole) ----------

        private VisualElement BuildEditorPanel()
        {
            var panel = new VisualElement();
            panel.style.display = DisplayStyle.None; // hidden until the Runtime toggle is turned on. 打开“运行时”开关前隐藏。
            panel.style.paddingLeft = 6;
            panel.style.paddingRight = 6;
            panel.style.paddingTop = 4;
            panel.style.paddingBottom = 4;
            panel.style.borderBottomWidth = 1;
            panel.style.borderBottomColor = DebugxConsoleStyle.EditorPanelBorderColor;
            return panel;
        }

        // Set in OnEnable for the first update to load the rules: the settings asset may not be loadable yet while the editor
        // starts or reloads scripts. 在 OnEnable 里置位，由第一次更新加载规则：编辑器启动或重载脚本期间，设置资源可能还加载不出来。
        private bool _memberRulesStale;

        private void ApplyMemberRules()
        {
            _memberRulesStale = false;
            DebugxProjectSettingsAsset asset = DebugxProjectSettingsAsset.Instance;
            _store.Collector.SetMemberRules(asset != null
                ? asset.memberRules?.Select(r => new LogMemberRule((LogMemberRuleType)r.type, r.match, r.memberKey))
                : null);
        }

        // Fired when project settings are (re)applied; refresh what depends on them.
        // 项目设置（重新）应用时触发；刷新依赖它们的内容。
        private void OnSettingsApplied()
        {
            ApplyMemberRules();
            if (_editorPanelVisible) RefreshEditorPanel();
            Repaint();
        }

        // Rebuilds the runtime panel from the current Debugx state and play-mode. Called on show / play-mode change /
        // settings apply — so it reflects live values at those moments.
        // 依据当前 Debugx 状态与 Play 模式重建运行时面板。在 显示 / Play 模式变化 / 设置应用 时调用，故这些时刻反映最新值。
        private void RefreshEditorPanel()
        {
            if (_editorPanel == null) return;
            _editorPanel.Clear();

            bool playing = Application.isPlaying;

            // --- View / display options (Debugx-Only filter + the ex-toolbar "View" options; always editable) ---
            // --- 视图 / 显示选项（仅Debugx 过滤 + 原顶部栏「视图」选项；始终可编辑）---
            var viewTitle = new Label(L("视图", "View"));
            viewTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _editorPanel.Add(viewTitle);

            // Debugx Only: filters the list to logs of a member; independent of the runtime switches below.
            // 仅Debugx：把列表过滤为属于成员的日志；与下方运行时开关无关。
            var onlyDebugxToggle = new Toggle(L("仅Debugx", "Debugx Only")) { value = _criteria.OnlyDebugx };
            onlyDebugxToggle.tooltip = L("仅显示 Debugx 打印的日志，以及由 Project Settings > Debugx 里的规则归入成员的日志。",
                "Show only logs printed by Debugx, and logs put under a member by a rule in Project Settings > Debugx.");
            onlyDebugxToggle.RegisterValueChangedCallback(evt =>
            {
                _criteria.OnlyDebugx = evt.newValue;
                OnCriteriaChanged();
            });
            _editorPanel.Add(onlyDebugxToggle);

            // Show Timestamp: toggles the per-row time column. 显示时间戳：显隐每行的时间列。
            var showTimestamp = new Toggle(L("显示时间戳", "Show Timestamp")) { value = _showTimestamp };
            showTimestamp.tooltip = L("在每行左侧显示日志时间。", "Show the log time at the start of each row.");
            showTimestamp.RegisterValueChangedCallback(evt =>
            {
                _showTimestamp = evt.newValue;
                SavePrefs();
                _listView?.RefreshItems(); // re-bind rows to show/hide the timestamp column. 重绑行以显隐时间戳列。
            });
            _editorPanel.Add(showTimestamp);

            var showFrame = new Toggle(L("显示帧号", "Show Frame Count")) { name = "show-frame", value = _showFrame };
            showFrame.tooltip = L("在时间后面显示打出日志时的帧号（Time.frameCount）；取不到时显示“-”。",
                "Show the frame (Time.frameCount) the log was printed in, after the time; \"-\" when it isn't known.");
            showFrame.RegisterValueChangedCallback(evt =>
            {
                _showFrame = evt.newValue;
                SavePrefs();
                _listView?.RefreshItems();
            });
            _editorPanel.Add(showFrame);

            var rowLines = new SliderInt(L("每行行数", "Lines per Row"), 1, DebugxConsoleStyle.ListMaxLines)
                { name = "row-lines", value = _rowLines, showInputField = true };
            rowLines.tooltip = L("列表每行显示消息的前几行（按消息里的换行，不自动折行）。",
                "How many lines of the message a list row shows (the message's own line breaks; no word wrap).");
            rowLines.style.maxWidth = 300;
            rowLines.RegisterValueChangedCallback(evt => SetRowLines(evt.newValue));
            _editorPanel.Add(rowLines);

            // Stack: Script Only — the detail stack shows only script frames (hide engine / Debugx-internal frames).
            // 堆栈：仅脚本——详情堆栈仅显示脚本帧（隐藏引擎/Debugx 内部帧）。
            var stackScriptOnly = new Toggle(L("堆栈：仅脚本", "Stack: Script Only")) { value = _stackScriptOnly };
            stackScriptOnly.tooltip = L("详情堆栈仅显示脚本帧，隐藏引擎/Debugx 内部帧。", "Show only script frames in the detail stack; hide engine / Debugx-internal frames.");
            stackScriptOnly.RegisterValueChangedCallback(evt =>
            {
                _stackScriptOnly = evt.newValue;
                SavePrefs();
                RefreshSelectedDetail();
            });
            _editorPanel.Add(stackScriptOnly);

            // Buffer capacity: applied on Enter / focus loss (isDelayed), so typing a new number doesn't shrink the buffer
            // at every keystroke. 缓冲容量：按回车/失焦时才生效（isDelayed），避免输入新数字时每个键都收缩缓冲。
            var capacity = new IntegerField(L("缓冲容量（条）", "Buffer Capacity")) { value = _store.Capacity, isDelayed = true };
            capacity.tooltip = L("最多保留多少条日志，超出后丢弃最旧的。", "How many logs to keep; the oldest are dropped beyond this.");
            capacity.RegisterValueChangedCallback(evt =>
            {
                BufferCapacityPref = evt.newValue;
                _store.Capacity = BufferCapacityPref;
                capacity.SetValueWithoutNotify(_store.Capacity);
                ForceRefresh();
            });
            _editorPanel.Add(capacity);

            // Replace native Console: redirect any focus of Unity's Console (e.g. clicking the status-bar log) here.
            // 替代原生 Console：把原生 Console 的任何聚焦（如点击状态栏日志）转到本窗口。
            var redirectNative = new Toggle(L("替代原生 Console", "Replace Native Console")) { value = NativeConsoleRedirect.Enabled };
            redirectNative.tooltip = L(
                "开启后，只要本窗口开着，原生 Console 一旦被打开（点击底部状态栏日志、Ctrl+Shift+C、菜单等）就会被关闭，并改为聚焦 Debugx Console；清空本窗口时也会同步清空原生日志与底部状态栏。本窗口只在打开期间采集日志，所以它关着时原生 Console 照常可用。仅影响本机编辑器。",
                "When on and this window is open, Unity's native Console is closed as soon as it opens (clicking the status-bar log, Ctrl+Shift+C, the menu, ...) and the Debugx Console is focused instead; clearing this window also clears the native logs and the bottom status bar. This window only captures logs while it is open, so while it is closed the native Console works as usual. Local editor only.");
            redirectNative.RegisterValueChangedCallback(evt => NativeConsoleRedirect.Enabled = evt.newValue);
            redirectNative.style.marginBottom = 6;
            _editorPanel.Add(redirectNative);

            // Description moved to the toggle's tooltip (hover) instead of an inline hint label below it.
            // 说明移到开关的 tooltip（悬停显示），不再用其下方的行内提示标签。
            var runtimeConsoleToggle = new Toggle(L("启用游戏内 Console", "Enable in-game Console"))
                { value = DebugxStaticData.RuntimeConsoleEnabled };
            runtimeConsoleToggle.tooltip = L(
                "控制游戏内覆盖层 Console 是否在进入 Play 时自建（下次 Play 生效）。默认关闭——编辑器里通常用不到（本窗口已够用）。此勾选只存在本机本项目的编辑器设置里，不影响构建；实机需在游戏代码中置 DebugxStaticData.RuntimeConsoleEnabled = true。",
                "Whether the in-game overlay Console self-creates on entering Play (applies next Play). Off by default — usually not needed in the Editor (this window covers it). This tick is only stored in this project's editor settings on this machine and does NOT affect a build; enable it in-build via DebugxStaticData.RuntimeConsoleEnabled = true in game code.");
            runtimeConsoleToggle.RegisterValueChangedCallback(evt => DebugxStaticData.RuntimeConsoleEnabled = evt.newValue);
            runtimeConsoleToggle.style.marginBottom = 6;
            _editorPanel.Add(runtimeConsoleToggle);

            // --- Runtime source switches (only meaningful in Play mode) ---
            var runtimeGroup = new VisualElement();
            runtimeGroup.SetEnabled(playing);

            var title = new Label(L("运行时开关", "Runtime Switches"));
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            runtimeGroup.Add(title);

            var enableLog = new Toggle(L("Log 总开关 (EnableLog)", "Master log switch (EnableLog)")) { value = Debugx.enableLog };
            enableLog.RegisterValueChangedCallback(evt => Debugx.enableLog = evt.newValue);
            runtimeGroup.Add(enableLog);

            var enableLogMember = new Toggle(L("成员 Log 总开关 (EnableLogMember)", "Member log switch (EnableLogMember)")) { value = Debugx.enableLogMember };
            enableLogMember.RegisterValueChangedCallback(evt => Debugx.enableLogMember = evt.newValue);
            runtimeGroup.Add(enableLogMember);

            // isDelayed: applied on Enter / focus loss, so intermediate keys typed on the way don't take effect.
            // isDelayed：按回车/失焦才生效，避免输入过程中途经的 key 生效。
            var onlyKey = new IntegerField(L("仅打印此 Key (LogThisKeyMemberOnly)", "Only this key (LogThisKeyMemberOnly)")) { value = Debugx.logThisKeyMemberOnly, isDelayed = true };
            onlyKey.RegisterValueChangedCallback(evt => Debugx.logThisKeyMemberOnly = evt.newValue);
            runtimeGroup.Add(onlyKey);

            // Per-member runtime send switches removed here — that surface duplicated the toolbar's Members control for
            // the user's purposes; per-member state is still settable in Preferences > Debugx and via game code.
            // 此处的逐成员运行时发送开关已移除——对用户而言与顶部栏 Members 重复；逐成员状态仍可在 Preferences > Debugx 与游戏代码中设置。
            _editorPanel.Add(runtimeGroup);

            if (!playing)
            {
                var hint = new Label(L("以上仅在游戏运行时可设置。", "The above can only be set during Play mode."));
                hint.style.color = DebugxConsoleStyle.HintColor;
                hint.style.whiteSpace = WhiteSpace.Normal;
                _editorPanel.Add(hint);
            }

            // --- Test log toggles (always editable in the Editor) ---
            var testTitle = new Label(L("测试", "Test"));
            testTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            testTitle.style.marginTop = 5;
            _editorPanel.Add(testTitle);

            var awake = new Toggle(L("Awake 测试打印", "Awake test log")) { value = DebugxStaticData.EnableAwakeTestLog };
            awake.RegisterValueChangedCallback(evt => DebugxStaticData.EnableAwakeTestLog = evt.newValue);
            _editorPanel.Add(awake);

            var start = new Toggle(L("Start 测试打印", "Start test log")) { value = DebugxStaticData.EnableStartTestLog };
            start.RegisterValueChangedCallback(evt => DebugxStaticData.EnableStartTestLog = evt.newValue);
            _editorPanel.Add(start);

            var update = new Toggle(L("Update 测试打印", "Update test log")) { value = DebugxStaticData.EnableUpdateTestLog };
            update.RegisterValueChangedCallback(evt => DebugxStaticData.EnableUpdateTestLog = evt.newValue);
            _editorPanel.Add(update);

            var openLogs = new Button(OpenLogFolder) { name = "open-log-folder", text = L("打开日志文件夹", "Open Log Folder") };
            openLogs.tooltip = DebugxManager.EditorLogDirectory;
            openLogs.style.alignSelf = Align.FlexStart;
            openLogs.style.marginTop = 8;
            openLogs.style.marginLeft = 3;
            _editorPanel.Add(openLogs);

            // --- UI language (moved here from the toolbar): a single button showing the current language; click toggles. ---
            // ToggleLanguage re-localizes the toolbar and (deferred) rebuilds this panel — see ApplyLanguage.
            // --- 界面语言（从顶部栏移来）：一个显示当前语言的按钮，点击切换。ToggleLanguage 会重新本地化工具栏并（延迟）重建本面板，见 ApplyLanguage。 ---
            var langRow = new VisualElement();
            langRow.style.flexDirection = FlexDirection.Row;
            langRow.style.alignItems = Align.Center;
            langRow.style.marginTop = 8;

            var langLabel = new Label(L("界面语言", "UI Language"));
            langLabel.style.marginRight = 6;
            langRow.Add(langLabel);

            // Shows the CURRENT language (中 / EN), not the switch target. 显示当前语言（中 / EN），而非切换目标。
            var langButton = new Button(ToggleLanguage) { text = _chineseUi ? "中" : "EN" };
            langButton.tooltip = L("切换界面语言 (中/英)", "Switch UI language (EN/CN)");
            langButton.style.width = 40;
            langRow.Add(langButton);

            _editorPanel.Add(langRow);
        }

        // The folder is created by the first recording; before that it is made here, so there is something to open.
        // 目录在第一次写日志时才创建；在那之前由这里建好，使之有东西可打开。
        private static void OpenLogFolder()
        {
            string directory = DebugxManager.EditorLogDirectory;
            System.IO.Directory.CreateDirectory(directory);
            EditorUtility.OpenWithDefaultApp(directory);
        }
    }
}

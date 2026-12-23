using System;
using System.Collections.Generic;
using System.Linq;
using DebugxLog.Editor;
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
            menu.AddItem(new GUIContent(EditorText.SelectAll), _criteria.VisibleMemberKeys == null, () =>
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
            Add(DebugxRawLog.UnregisteredKey, EditorText.Unregistered);
            Add(DebugxLogEntry.UncategorizedKey, EditorText.Uncategorized);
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
                case NetTagFilterMode.Server: _netButton.text = EditorText.NetServer; break;
                case NetTagFilterMode.Client: _netButton.text = EditorText.NetClient; break;
                default: _netButton.text = EditorText.NetAll; break;
            }
            _netButton.style.color = _criteria.NetTagMode == NetTagFilterMode.All
                ? new StyleColor(StyleKeyword.Null)
                : DebugxConsoleStyle.FilteringText;
            _netButton.tooltip = EditorText.NetTooltip;
        }

        // ---------- Clear dropdown (native-style Clear-on options) ----------

        private void ShowClearMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(EditorText.ClearOnPlay), _clearOnPlay,
                () => { _clearOnPlay = !_clearOnPlay; SavePrefs(); });
            menu.AddItem(new GUIContent(EditorText.ClearOnRecompile), _clearOnRecompile,
                () => { _clearOnRecompile = !_clearOnRecompile; SavePrefs(); });
            menu.AddItem(new GUIContent(EditorText.ClearOnBuild), _clearOnBuild,
                () => { _clearOnBuild = !_clearOnBuild; SavePrefs(); });
            menu.ShowAsContext();
        }

        // ---------- Search options ----------

        // The menu of the search box's magnifier; rebuilt when the language changes. 搜索框放大镜的菜单；切换语言时重建。
        private void BuildSearchMenu()
        {
            DropdownMenu menu = _searchField.menu;
            menu.ClearItems();
            AddOption(EditorText.SearchRegex, () => _criteria.Search.UseRegex, on => _criteria.Search.UseRegex = on);
            AddOption(EditorText.SearchMatchCase, () => _criteria.Search.CaseSensitive, on => _criteria.Search.CaseSensitive = on);
            AddOption(EditorText.SearchStack, () => _criteria.Search.SearchStackTrace, on => _criteria.Search.SearchStackTrace = on);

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
            if (_criteria.Search.UseRegex) on.Add(EditorText.SearchRegex);
            if (_criteria.Search.CaseSensitive) on.Add(EditorText.SearchMatchCase);
            if (_criteria.Search.SearchStackTrace) on.Add(EditorText.SearchStack);
            string tip = on.Count > 0
                ? EditorText.SearchOptionsOn + string.Join(EditorText.ListSeparator, on) + "\n"
                : string.Empty;
            tip += EditorText.SearchHint;

            switch (_shownSearchError)
            {
                case SearchError.InvalidRegex:
                    tip = EditorText.SearchInvalidRegex + filter.InvalidRegexMessage + "\n" + tip;
                    break;
                case SearchError.RegexTooSlow:
                    tip = EditorText.SearchSlowRegex + "\n" + tip;
                    break;
            }
            _searchField.tooltip = tip;
            _searchField.Q(TextField.textInputUssName).style.color = _shownSearchError == SearchError.None
                ? new StyleColor(StyleKeyword.Null)
                : DebugxConsoleStyle.ErrorText;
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
            var viewTitle = new Label(EditorText.View);
            viewTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _editorPanel.Add(viewTitle);

            // Debugx Only: filters the list to logs of a member; independent of the runtime switches below.
            // 仅Debugx：把列表过滤为属于成员的日志；与下方运行时开关无关。
            var onlyDebugxToggle = new Toggle(EditorText.DebugxOnly) { value = _criteria.OnlyDebugx };
            onlyDebugxToggle.tooltip = EditorText.DebugxOnlyTooltip;
            onlyDebugxToggle.RegisterValueChangedCallback(evt =>
            {
                _criteria.OnlyDebugx = evt.newValue;
                OnCriteriaChanged();
            });
            _editorPanel.Add(onlyDebugxToggle);

            // Show Timestamp: toggles the per-row time column. 显示时间戳：显隐每行的时间列。
            var showTimestamp = new Toggle(EditorText.Time) { value = _showTimestamp };
            showTimestamp.tooltip = EditorText.TimeTooltip;
            showTimestamp.RegisterValueChangedCallback(evt =>
            {
                _showTimestamp = evt.newValue;
                SavePrefs();
                _listView?.RefreshItems(); // re-bind rows to show/hide the timestamp column. 重绑行以显隐时间戳列。
            });
            _editorPanel.Add(showTimestamp);

            var showFrame = new Toggle(EditorText.FrameNumber) { name = "show-frame", value = _showFrame };
            showFrame.tooltip = EditorText.FrameNumberTooltip;
            showFrame.RegisterValueChangedCallback(evt =>
            {
                _showFrame = evt.newValue;
                SavePrefs();
                _listView?.RefreshItems();
            });
            _editorPanel.Add(showFrame);

            var rowLines = new SliderInt(EditorText.LinesPerRow, 1, DebugxConsoleStyle.ListMaxLines)
                { name = "row-lines", value = _rowLines, showInputField = true };
            rowLines.tooltip = EditorText.LinesPerRowTooltip;
            rowLines.style.maxWidth = 300;
            rowLines.RegisterValueChangedCallback(evt => SetRowLines(evt.newValue));
            _editorPanel.Add(rowLines);

            // Whether the detail stack also shows the frames without source (engine / Debugx internals); stored the other way
            // round, as "script only". 详情堆栈是否也显示无源码的帧（引擎/Debugx 内部）；存的是反过来的“仅脚本”。
            var internalCalls = new Toggle(EditorText.InternalCalls) { name = "internal-calls", value = !_stackScriptOnly };
            internalCalls.tooltip = EditorText.InternalCallsTooltip;
            internalCalls.RegisterValueChangedCallback(evt =>
            {
                _stackScriptOnly = !evt.newValue;
                SavePrefs();
                RefreshSelectedDetail();
            });
            _editorPanel.Add(internalCalls);

            // Buffer capacity: applied on Enter / focus loss (isDelayed), so typing a new number doesn't shrink the buffer
            // at every keystroke. 缓冲容量：按回车/失焦时才生效（isDelayed），避免输入新数字时每个键都收缩缓冲。
            var capacity = new IntegerField(EditorText.LogsToKeep) { value = _store.Capacity, isDelayed = true };
            capacity.tooltip = EditorText.LogsToKeepTooltip;
            capacity.RegisterValueChangedCallback(evt =>
            {
                BufferCapacityPref = evt.newValue;
                _store.Capacity = BufferCapacityPref;
                capacity.SetValueWithoutNotify(_store.Capacity);
                _shownDropped = -1; // the dropped line names the capacity. 丢弃提示里写着容量。
                ForceRefresh();
            });
            _editorPanel.Add(capacity);

            // Replace native Console: redirect any focus of Unity's Console (e.g. clicking the status-bar log) here.
            // 替代原生 Console：把原生 Console 的任何聚焦（如点击状态栏日志）转到本窗口。
            var redirectNative = new Toggle(EditorText.ReplaceNativeConsole) { value = NativeConsoleRedirect.Enabled };
            redirectNative.tooltip = EditorText.ReplaceNativeConsoleTooltip;
            redirectNative.RegisterValueChangedCallback(evt => NativeConsoleRedirect.Enabled = evt.newValue);
            redirectNative.style.marginBottom = 6;
            _editorPanel.Add(redirectNative);

            // Description moved to the toggle's tooltip (hover) instead of an inline hint label below it.
            // 说明移到开关的 tooltip（悬停显示），不再用其下方的行内提示标签。
            var runtimeConsoleToggle = new Toggle(EditorText.InGameConsole)
                { value = DebugxStaticData.RuntimeConsoleEnabled };
            runtimeConsoleToggle.tooltip = EditorText.InGameConsoleTooltip;
            runtimeConsoleToggle.RegisterValueChangedCallback(evt => DebugxStaticData.RuntimeConsoleEnabled = evt.newValue);
            runtimeConsoleToggle.style.marginBottom = 6;
            _editorPanel.Add(runtimeConsoleToggle);

            // --- Runtime source switches (only meaningful in Play mode) ---
            var runtimeGroup = new VisualElement();
            runtimeGroup.SetEnabled(playing);

            var title = new Label(EditorText.RuntimeSwitches);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            runtimeGroup.Add(title);

            var enableLog = new Toggle(EditorText.PrintLogs) { value = Debugx.enableLog, tooltip = "Debugx.enableLog" };
            enableLog.RegisterValueChangedCallback(evt => Debugx.enableLog = evt.newValue);
            runtimeGroup.Add(enableLog);

            var enableLogMember = new Toggle(EditorText.PrintMemberLogs)
                { value = Debugx.enableLogMember, tooltip = "Debugx.enableLogMember" };
            enableLogMember.RegisterValueChangedCallback(evt => Debugx.enableLogMember = evt.newValue);
            runtimeGroup.Add(enableLogMember);

            // isDelayed: applied on Enter / focus loss, so intermediate keys typed on the way don't take effect.
            // isDelayed：按回车/失焦才生效，避免输入过程中途经的 key 生效。
            var onlyKey = new IntegerField(EditorText.PrintOnlyKey)
                { value = Debugx.logThisKeyMemberOnly, isDelayed = true, tooltip = "Debugx.logThisKeyMemberOnly" };
            onlyKey.RegisterValueChangedCallback(evt => Debugx.logThisKeyMemberOnly = evt.newValue);
            runtimeGroup.Add(onlyKey);

            // Per-member runtime send switches removed here — that surface duplicated the toolbar's Members control for
            // the user's purposes; per-member state is still settable in Preferences > Debugx and via game code.
            // 此处的逐成员运行时发送开关已移除——对用户而言与顶部栏 Members 重复；逐成员状态仍可在 Preferences > Debugx 与游戏代码中设置。
            _editorPanel.Add(runtimeGroup);

            if (!playing)
            {
                var hint = new Label(EditorText.PlayModeOnly);
                hint.style.color = DebugxConsoleStyle.SecondaryText;
                hint.style.whiteSpace = WhiteSpace.Normal;
                _editorPanel.Add(hint);
            }

            // --- Test log toggles (always editable in the Editor) ---
            var testTitle = new Label(EditorText.TestLogs);
            testTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            testTitle.style.marginTop = 5;
            _editorPanel.Add(testTitle);

            var awake = new Toggle(EditorText.AwakeTestLog) { value = DebugxStaticData.EnableAwakeTestLog };
            awake.RegisterValueChangedCallback(evt => DebugxStaticData.EnableAwakeTestLog = evt.newValue);
            _editorPanel.Add(awake);

            var start = new Toggle(EditorText.StartTestLog) { value = DebugxStaticData.EnableStartTestLog };
            start.RegisterValueChangedCallback(evt => DebugxStaticData.EnableStartTestLog = evt.newValue);
            _editorPanel.Add(start);

            var update = new Toggle(EditorText.UpdateTestLog) { value = DebugxStaticData.EnableUpdateTestLog };
            update.RegisterValueChangedCallback(evt => DebugxStaticData.EnableUpdateTestLog = evt.newValue);
            _editorPanel.Add(update);

            var openLogs = new Button(OpenLogFolder) { name = "open-log-folder", text = EditorText.OpenLogFolder };
            openLogs.tooltip = DebugxManager.EditorLogDirectory;
            var opens = new VisualElement();
            opens.style.flexDirection = FlexDirection.Row;
            opens.style.flexWrap = Wrap.Wrap;
            opens.style.marginTop = 8;
            opens.Add(openLogs);
            opens.Add(new Button(DebugxProjectSettingsProvider.Open) { name = "configure-members", text = EditorText.ConfigureMembers });
            opens.Add(new Button(DebugxPreferencesProvider.Open) { name = "my-settings", text = EditorText.MySettings });
            _editorPanel.Add(opens);

            // --- UI language, shared with the settings pages. 界面语言，与两个设置页共用。 ---
            var language = new DropdownField(EditorText.Language, new List<string>
                { EditorText.LanguageSystem, EditorText.LanguageChinese, EditorText.LanguageEnglish },
                (int)DebugxEditorLanguage.Setting) { name = "language", tooltip = EditorText.LanguageTooltip };
            language.style.marginTop = 8;
            language.style.maxWidth = 300;
            language.RegisterValueChangedCallback(_ => DebugxEditorLanguage.Setting = (DebugxLanguage)language.index);
            _editorPanel.Add(language);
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

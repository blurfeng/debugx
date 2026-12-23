using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DebugxLog.Editor;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// The Editor-side Debugx Console: a UIToolkit log viewer that consumes the shared <see cref="DebugxLogStore"/>.
    /// This is the display layer only — all capture / buffering / filtering / collapsing / stats live in the shared
    /// model layer and are reused by the runtime Console (<c>DebugxRuntimeConsole</c>). Editor-only concerns (source
    /// navigation, Error Pause, Clear on Play) are wired here.
    /// Editor 端的 Debugx Console：消费共享层 <see cref="DebugxLogStore"/> 的 UIToolkit 日志查看器。这里只有显示层——
    /// 采集/缓冲/过滤/折叠/统计都在共享模型层，由运行时 Console（<c>DebugxRuntimeConsole</c>）一同复用。
    /// Editor 专属能力（源码跳转、错误暂停、进入 Play 清空）在此接线。
    /// </summary>
    public partial class DebugxConsoleWindow : EditorWindow
    {
        // Not const: the tests swap it, to stay out of the user's preferences (ConsoleWindowTestBase lists the keys to remove).
        // 不用 const：测试会临时换掉它，不碰用户的偏好（要删的键列在 ConsoleWindowTestBase 里）。
        private static string PrefPrefix = "Debugx.Console.";

        // Logs kept by default; the oldest are dropped beyond this (per-user, Editor panel > View > Buffer Capacity).
        // 默认保留的日志条数；超出后丢弃最旧的（按用户设置，Editor 面板 > 视图 > 缓冲容量）。
        private const int DefaultBufferCapacity = 50000;

        // Each rebuild walks the whole buffer, so new logs refresh the view at most this often (seconds).
        // 每次重建都要遍历整个缓冲，故新日志触发的刷新最短间隔为此值（秒）。
        private const double RebuildInterval = 0.1;
        private double _lastRebuildTime;
        private int _countedBufferVersion = -1; // buffer version the counts were last recomputed for. 上次重算计数时的缓冲版本。
        private bool _isVisible = true; // false while the tab is hidden; the view catches up when shown. 标签页隐藏时为 false；显示时补刷。

        private static int BufferCapacityPref
        {
            get => Mathf.Max(1, EditorPrefs.GetInt(PrefPrefix + "BufferCapacity", DefaultBufferCapacity));
            set => EditorPrefs.SetInt(PrefPrefix + "BufferCapacity", Mathf.Max(1, value));
        }

        [MenuItem("Window/Debugx/DebugxConsole", false, 4)]
        public static void Open()
        {
            var window = GetWindow<DebugxConsoleWindow>();
            // Reuse Unity's native Console tab icon so the window reads as a console at a glance (IconContent auto-picks the light/dark skin variant).
            // 复用原生 Console 的标签页图标，让窗口一眼可辨为控制台（IconContent 会自动匹配明/暗皮肤变体）。
            var icon = EditorGUIUtility.IconContent("UnityEditor.ConsoleWindow").image;
            window.titleContent = new GUIContent("Debugx Console", icon);
            window.minSize = DebugxConsoleStyle.MinWindowSize;
        }

        private DebugxLogStore _store;
        private readonly LogFilterCriteria _criteria = new LogFilterCriteria();
        private readonly List<CollapsedRow> _rows = new List<CollapsedRow>();

        private ListView _listView;
        // Detail pane: one IMGUIContainer draws message+stacktrace as a single selectable rich-text block (native Console
        // style), uniform across Unity versions. 详情面板：一个 IMGUIContainer 将 消息+堆栈 渲染为单个可选中富文本块（原生 Console 风格），各版本一致。
        private IMGUIContainer _detailImgui;
        private DebugxLogEntry _detailEntry;               // current detail entry; cache key + right-click copy target. 当前详情条目；缓存键 + 右键复制目标。
        private Vector2 _detailScrollPos;                  // cached scroll position for the detail block. 详情块缓存滚动位置。
        private string _detailCombinedText = string.Empty; // cached combined rich text (message + hyperlinked stack). 缓存的合并富文本（消息 + 带超链接堆栈）。
        private readonly GUIContent _detailContent = new GUIContent(string.Empty); // reused for CalcHeight/GetRect (no per-repaint alloc). 复用于 CalcHeight/GetRect（避免每帧分配）。
        private bool _detailScriptOnlyCache;               // ScriptOnly state the cache was built under; rebuild when it flips. 构建缓存时的 仅脚本 状态；翻转时重建。
        private GUIStyle _detailStyle;                     // lazily built "CN Message" (or fallback) clone. 惰性构建的 "CN Message"（或回退）克隆样式。
        private bool _detailStyleIsProSkin;                // editor skin the style was built under; rebuild when it flips (skin switch doesn't reload the domain). 构建样式时的编辑器皮肤；翻转时重建（切换皮肤不重载脚本域）。
        private ScrollView _listScroll;      // the ListView's internal scroll view, for tail (stick-to-bottom) detection. ListView 内部滚动视图，用于 tail(贴底)检测。
        private bool _stickToBottom = true;  // auto-scroll to newest only while the list is at the bottom. 仅当列表贴底时自动滚到最新。

        private Toolbar _toolbar;
        private VisualElement _searchContainer; // flexible middle region that keeps the right group right-aligned. 弹性中部，使右侧分组保持靠右。
        private ToolbarButton _clearButton;
        private VisualElement _clearDivider; // absolute-positioned line inside Clear's right edge (custom height %). 置于 Clear 右边缘的绝对定位竖线（可自定义高度占比）。
        private ToolbarButton _clearDropdownButton;
        private Label _memberNameLabel, _memberCaretLabel; // Members button split into text + independently-sized caret. Members 按钮拆成文字 + 可独立调大小的三角。
        private ToolbarToggle _collapseToggle, _errorPauseToggle;
        private ToolbarPopupSearchField _searchField; // its magnifier opens the search options. 点放大镜打开搜索选项。
        private SearchError _shownSearchError; // the filter's state the search box was last updated for. 搜索框上次更新时过滤器的状态。
        private Label _droppedLabel; // "N logs dropped" above the list, hidden while N is 0. 列表上方的“已丢弃 N 条”，N 为 0 时隐藏。
        private long _droppedBaseline; // the store's drop counters at the last Clear. 上次清空时 store 的丢弃计数。
        private long _droppedNewBaseline; // the part of it for logs dropped on arrival. 其中“新来就丢掉”的那部分。
        private long _shownDropped;
        private long Dropped => _store.Buffer.DroppedCount + _store.DroppedByBackpressure - _droppedBaseline;
        // Centered "No results for …" overlay shown over the list when an active search matches nothing.
        // 搜索有内容但无匹配时，覆盖在列表上居中显示的 “No results for …” 提示。
        private Label _noResultsLabel;

        // Fixed group widths (per current language) used by the responsive show/hide logic. _wBase is the always-visible
        // left minimum EXCLUDING the counts — the counts' width is measured live in UpdateResponsive (it grows with the
        // digit count) so they are always reserved accurately and never overflow.
        // 供响应式显隐逻辑使用的固定分组宽度（按当前语言）。_wBase 是不含计数按钮的左侧常驻最小宽度——计数按钮宽度随位数增长，
        // 在 UpdateResponsive 内实时测量预留，从而始终精确预留、永不溢出。
        private float _wBase, _wSearch, _wFilters, _wEditorGroup;

        // Native-style count buttons (icon + count) for the three severities.
        // 三个严重级别的原生风格计数按钮（图标 + 计数）。
        private VisualElement _logButton, _warnButton, _errorButton;
        private Label _logCount, _warnCount, _errorCount;

        private int _selectedIndex = -1;
        private bool _clearOnPlay = true;
        private bool _clearOnRecompile = true;
        private bool _clearOnBuild = true;

        // Cached severity icons (loaded from the plugin Resources; shared by list rows and count buttons).
        // 缓存的严重级别图标（从插件 Resources 加载；列表行与计数按钮共用）。
        private Texture _iconLog, _iconWarn, _iconError;
        // Gray "_g" variants used on a count button when that severity's count is 0. 计数为 0 时计数按钮使用的灰色 "_g" 变体。
        private Texture _iconLogGray, _iconWarnGray, _iconErrorGray;
        private Color _logIconTint = Color.white;

        private void OnEnable()
        {
            _store = new DebugxLogStore(BufferCapacityPref);
            // Unity carries private fields across a domain reload. The new store counts from 0, and nothing is selected in it.
            // 域重载会保留私有字段。新 store 从 0 计数，且没有选中项。
            _droppedBaseline = 0;
            _droppedNewBaseline = 0;
            _memberRulesStale = true;
            _selectedIndex = -1;
            _detailCombinedText = string.Empty;
            LoadPrefs();
            SeedPersistedSequence(); // before Start: logs captured from then on get ids past the kept ones. 先于 Start：之后捕获的日志序号排在留存日志之后。
            _store.Start();
            RestorePersistedLogs(); // repopulate the fresh buffer with logs kept across the domain reload. 用跨域重载留存的日志重新填充新缓冲。
            EnableNativeMirror();   // after the restore: restored entries are already paired. 在恢复之后：恢复的条目已配对过。

            EditorApplication.update += OnEditorUpdate;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            CompilationPipeline.compilationStarted += OnCompilationStarted;
            DebugxProjectSettingsAsset.OnApplyTo += OnSettingsApplied;
            DebugxEditorLanguage.Changed += ApplyLanguage;
            EnableCompileMirror();
        }

        private void OnDisable()
        {
            // Stash logs so they survive the coming domain reload / window close. Guarded: if it threw (e.g. out of memory),
            // the unsubscribes below would be skipped and the closed window would keep collecting.
            // 转存日志以熬过即将到来的域重载/关窗。加保护：若它抛异常（如内存不足），下面的取消订阅会被跳过，关掉的窗口会一直采集。
            try { FlushNativeMirror(); SavePersistedLogs(); }
            catch (Exception ex) { Debug.LogError("[Debugx] Console could not keep its logs across the reload: " + ex.Message); }
            if (_store != null) _store.Stop();
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            CompilationPipeline.compilationStarted -= OnCompilationStarted;
            DebugxProjectSettingsAsset.OnApplyTo -= OnSettingsApplied;
            DebugxEditorLanguage.Changed -= ApplyLanguage;
            DisableCompileMirror();
            SavePrefs();
        }

        // Called when the window is closed, not on a domain reload (which only disables it). Logs from while it stays
        // closed are not picked up when it opens again, so drop the reload mark FlushNativeMirror just set.
        // 关窗时调用；域重载只会停用窗口，不会走到这里。窗口关着期间的日志在重新打开时不补抓，故去掉 FlushNativeMirror 刚设下的重载标记。
        private void OnDestroy() => SessionState.EraseBool(NativeReloadPendingKey);

        // The native Console (or the Test Runner) may have changed Error Pause meanwhile. 原生 Console（或 Test Runner）可能已改过 Error Pause。
        private void OnFocus() => _errorPauseToggle?.SetValueWithoutNotify(NativeConsoleRedirect.ErrorPause);

        public void CreateGUI()
        {
            // Severity icons now come from the plugin's Resources (shared with the runtime Console); fall back to Unity's
            // built-in console icons if a Resources file is missing. Gray "_g" variants are shown when a count is 0.
            // 严重级别图标改用插件 Resources（与运行时 Console 共用）；Resources 缺失时回退到 Unity 内置控制台图标。
            // 计数为 0 时显示灰色 "_g" 变体。
            _iconLog = LoadSeverityIcon("Debugx/icon_info", "console.infoicon.sml");
            _iconWarn = LoadSeverityIcon("Debugx/icon_warning", "console.warnicon.sml");
            _iconError = LoadSeverityIcon("Debugx/icon_error", "console.erroricon.sml");
            _iconLogGray = Resources.Load<Texture2D>("Debugx/icon_info_g");
            _iconWarnGray = Resources.Load<Texture2D>("Debugx/icon_warning_g");
            _iconErrorGray = Resources.Load<Texture2D>("Debugx/icon_error_g");
            // The plugin's info icon is near white, invisible on the light skin; Unity's own fallback has its light variant.
            // 插件的信息图标接近白色，浅色皮肤下看不见；Unity 自带的回退图标本身有浅色版。
            _logIconTint = _iconLog != null && _iconLog.name == "icon_info" ? DebugxConsoleStyle.LogIconTint : Color.white;

            VisualElement root = rootVisualElement;
            root.Add(BuildToolbar());
            root.Add(BuildDefineNotice());

            _editorPanel = BuildEditorPanel();
            root.Add(_editorPanel);

            _droppedLabel = new Label();
            _droppedLabel.style.display = DisplayStyle.None;
            _droppedLabel.style.flexShrink = 0;
            _droppedLabel.style.paddingLeft = 6;
            _droppedLabel.style.color = DebugxConsoleStyle.SecondaryText;
            _shownDropped = 0;
            root.Add(_droppedLabel);

            var split = new TwoPaneSplitView(1, DebugxConsoleStyle.DetailPaneHeight, TwoPaneSplitViewOrientation.Vertical);
            split.style.flexGrow = 1;
            split.viewDataKey = "debugx-console-split"; // keeps the dragged height across reloads and reopening. 拖动后的高度跨重载、关窗保留。
            split.Add(BuildListPane());

            // The visible divider is the detail pane's TOP BORDER: it sits exactly on the list/detail boundary, moves with
            // the splitter, and cleanly masks the seam so no list-row sliver bleeds below the line. The split view's own
            // floating dragline is hidden in StyleDetailDivider; its anchor is kept only as an invisible drag grab-strip.
            // 可见分隔线用详情面板的“上边框”绘制：正好落在列表/详情边界、随拖拽移动、干净遮住接缝，列表行残余不会漏到线下方。
            // 拆分视图自带的浮动 dragline 在 StyleDetailDivider 里隐藏；其 anchor 仅作不可见的拖拽抓取条。
            VisualElement detailPane = BuildDetailPane();
            detailPane.style.borderTopWidth = DebugxConsoleStyle.DetailDividerThickness;
            detailPane.style.borderTopColor = DebugxConsoleStyle.Separator;
            split.Add(detailPane);

            // Neutralize the split view's floating dragline + size its grab-strip; (re)applied on geometry changes because
            // those internal elements are only created on the split view's first layout pass.
            // 中和拆分视图的浮动 dragline 并设置抓取条大小；这些内部元素首次布局才创建，故在几何变化时（重复）应用。
            split.RegisterCallback<GeometryChangedEvent>(_ => StyleDetailDivider(split));
            root.Add(split);

            ApplyCriteriaToStore();
            ForceRefresh();
        }

        // ---------- Toolbar ----------

        private VisualElement BuildToolbar()
        {
            var toolbar = new Toolbar();
            _toolbar = toolbar;
            // Recompute which optional groups fit whenever the toolbar is resized.
            // 工具栏尺寸变化时重算可选分组的显隐。
            toolbar.RegisterCallback<GeometryChangedEvent>(_ => UpdateResponsive());

            // Two-group layout so the counts are STRUCTURALLY protected, not just reserved by width math:
            //  - leftGroup: flex-grow + flex-shrink + overflow:hidden. It absorbs ALL narrowing; when the window is too
            //    small its right edge (the search side) is clipped rather than the counts.
            //  - countsGroup: flex-shrink 0, pinned to the far right. It is laid out independently of leftGroup, so no
            //    amount of overflow inside leftGroup can ever push the counts off-screen.
            // The responsive show/hide logic still hides optional buttons INSIDE leftGroup for usability.
            // 采用左右两组布局，让计数在结构上被保护，而非仅靠宽度数学预留：
            //  - leftGroup：flex-grow + flex-shrink + overflow:hidden。它吸收全部收缩；窗口过小时被裁的是它的右缘（搜索侧），而非计数。
            //  - countsGroup：flex-shrink 0，固定贴最右。它独立于 leftGroup 布局，故 leftGroup 内部再怎么溢出都无法把计数挤出屏幕。
            // 响应式显隐逻辑仍作用于 leftGroup 内部的可选按钮，用于提升可用性。
            var leftGroup = new VisualElement();
            leftGroup.style.flexDirection = FlexDirection.Row;
            leftGroup.style.flexGrow = 1;
            leftGroup.style.flexShrink = 1;
            leftGroup.style.minWidth = 0;
            leftGroup.style.overflow = Overflow.Hidden;
            // No explicit height: as a direct toolbar child it stretches to the toolbar's height (align-items:stretch),
            // exactly as the buttons did when they were direct children. 不设显式高度：作为工具栏直接子级，它按 align-items:stretch
            // 拉伸到工具栏高度，与按钮此前作为直接子级时一致。

            _clearButton = new ToolbarButton(OnClearClicked);
            // Divider line lives inside the Clear button (right edge) so its % height resolves against a real,
            // sized parent; styled in StyleClearSplit. 分隔线作为 Clear 按钮的子元素置于右边缘，其百分比高度可对
            // 一个有确定尺寸的父级解析；样式见 StyleClearSplit。
            _clearDivider = new VisualElement { pickingMode = PickingMode.Ignore };
            _clearButton.Add(_clearDivider);
            leftGroup.Add(_clearButton);

            // Native-style: a dropdown arrow next to Clear with the "Clear on ..." options.
            // 原生风格：Clear 旁的下拉三角，内含“清空时机”选项。
            _clearDropdownButton = new ToolbarButton(ShowClearMenu) { text = "▼" };
            leftGroup.Add(_clearDropdownButton);

            _collapseToggle = MakeToggle(string.Empty, CollapseFromPrefs(), evt =>
            {
                _store.CollapseMode = evt.newValue ? LogCollapser.Mode.ByMemberAndMessage : LogCollapser.Mode.Off;
                SavePrefs();
                ForceRefresh();
            });
            leftGroup.Add(_collapseToggle);

            // The native Console's own flag: the two Consoles can't disagree, and errors pause play even while this window
            // is closed, like the native Console. 直接用原生 Console 的标志：两个 Console 不会各管各的，且本窗口关着时遇错也会暂停，与原生一致。
            _errorPauseToggle = MakeToggle(string.Empty, NativeConsoleRedirect.ErrorPause,
                evt => NativeConsoleRedirect.ErrorPause = evt.newValue);
            _errorPauseToggle.SetEnabled(NativeConsoleRedirect.ErrorPauseAvailable);
            leftGroup.Add(_errorPauseToggle);

            // Members dropdown, then the Editor toggle to its right, sit in the LEFT group before the search.
            // (View options and UI language moved into the Editor panel — see RefreshEditorPanel.)
            // 成员下拉，其右侧是 Editor 开关，放在左侧分组、搜索栏之前。（视图选项与界面语言已移入 Editor 面板，见 RefreshEditorPanel。）
            _memberButton = new ToolbarButton(ShowMemberMenu);
            // Text + caret as separate children so the caret can be sized independently (a small native-style triangle).
            // 文字与三角拆成两个子元素，让三角可独立设定大小（接近原生的小三角）。
            _memberNameLabel = new Label { pickingMode = PickingMode.Ignore };
            _memberCaretLabel = new Label("▼") { pickingMode = PickingMode.Ignore };
            _memberButton.Add(_memberNameLabel);
            _memberButton.Add(_memberCaretLabel);
            leftGroup.Add(_memberButton);

            _netButton = new ToolbarButton(CycleNetTag);
            leftGroup.Add(_netButton);

            _editorPanelToggle = MakeToggle(string.Empty, false, evt =>
            {
                _editorPanelVisible = evt.newValue;
                _editorPanel.style.display = _editorPanelVisible ? DisplayStyle.Flex : DisplayStyle.None;
                if (_editorPanelVisible) RefreshEditorPanel();
            });
            leftGroup.Add(_editorPanelToggle);

            _searchField = new ToolbarPopupSearchField();
            _searchField.RegisterValueChangedCallback(evt =>
            {
                _criteria.Search.Text = evt.newValue;
                OnCriteriaChanged();
            });

            // The search is the LAST child of leftGroup and flex-grows to fill leftGroup's leftover, so it (not the
            // buttons) absorbs the width and is the first thing clipped when the window narrows. leftGroup itself
            // flex-grows within the toolbar, keeping countsGroup pinned to the far right (blank gap when search hides).
            // 搜索栏是 leftGroup 的最后一个子元素，flex-grow 填充 leftGroup 剩余空间，故由它（而非按钮）吸收宽度、窗口变窄时最先被裁。
            // leftGroup 本身在工具栏内 flex-grow，使 countsGroup 始终贴最右（搜索隐藏时中间留白）。
            _searchContainer = new VisualElement();
            _searchContainer.style.flexDirection = FlexDirection.Row;
            _searchContainer.style.flexGrow = 1;
            _searchContainer.style.flexShrink = 1;
            _searchContainer.style.minWidth = 0;
            _searchContainer.style.alignItems = Align.Center;
            _searchContainer.style.overflow = Overflow.Hidden;
            // Divider hairline on the search area's LEFT edge (same color/width as the other toolbar separators).
            // Its width is toggled with the search's visibility in UpdateResponsive, so no stray line remains when the
            // search is hidden. The left padding gives the search box the same breathing room from the divider as
            // SearchRightSpace gives it from the counts on the right.
            // 搜索区左边缘的分隔细线（与其它工具栏分隔线同色同宽）。其宽度在 UpdateResponsive 里随搜索显隐切换，避免搜索隐藏时
            // 残留竖线。左内边距让搜索框与分隔线之间的留白，与右侧 SearchRightSpace 对称。
            _searchContainer.style.borderLeftColor = DebugxConsoleStyle.Separator;
            _searchContainer.style.paddingLeft = DebugxConsoleStyle.SearchRightSpace;
            _searchContainer.Add(_searchField);
            leftGroup.Add(_searchContainer);
            toolbar.Add(leftGroup);

            // Count buttons live in their own flex-shrink-0 group pinned to the far right. Because this group is laid out
            // independently of leftGroup, the counts can never be clipped no matter how narrow the window gets.
            // 计数按钮放在自己的 flex-shrink 0 分组中、固定贴最右。该分组独立于 leftGroup 布局，故无论窗口多窄，计数都不会被裁切。
            var countsGroup = new VisualElement();
            countsGroup.style.flexDirection = FlexDirection.Row;
            countsGroup.style.flexGrow = 0;
            countsGroup.style.flexShrink = 0; // never shrinks — this is what guarantees the counts stay on-screen. 永不收缩——这正是计数常驻的保证。

            _logButton = MakeCountButton(_iconLog, out _logCount, () =>
            {
                _criteria.ShowLog = !_criteria.ShowLog;
                UpdateCountButtonStates();
                OnCriteriaChanged();
            });
            _warnButton = MakeCountButton(_iconWarn, out _warnCount, () =>
            {
                _criteria.ShowWarning = !_criteria.ShowWarning;
                UpdateCountButtonStates();
                OnCriteriaChanged();
            });
            _errorButton = MakeCountButton(_iconError, out _errorCount, () =>
            {
                _criteria.ShowError = !_criteria.ShowError;
                UpdateCountButtonStates();
                OnCriteriaChanged();
            });
            countsGroup.Add(_logButton);
            countsGroup.Add(_warnButton);
            countsGroup.Add(_errorButton);
            toolbar.Add(countsGroup);

            ApplyLanguage();
            UpdateCountButtonStates();
            return toolbar;
        }

        // Builds a native-Console-style count button: severity icon + a count label, toggling the type filter.
        // 构建原生 Console 风格的计数按钮：严重级别图标 + 计数标签，点击切换该类型过滤。
        private VisualElement MakeCountButton(Texture icon, out Label countLabel, Action onClick)
        {
            var btn = new VisualElement();
            btn.AddToClassList("unity-toolbar-button");
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.paddingLeft = 5;
            btn.style.paddingRight = 5;

            var img = new Image { name = "count-icon", image = icon, scaleMode = ScaleMode.ScaleToFit };
            img.style.width = DebugxConsoleStyle.CountIconSize;
            img.style.height = DebugxConsoleStyle.CountIconSize;
            img.style.marginRight = DebugxConsoleStyle.CountIconMarginRight;
            img.style.flexShrink = 0;

            countLabel = new Label("0");
            countLabel.style.unityTextAlign = TextAnchor.MiddleLeft;

            btn.Add(img);
            btn.Add(countLabel);
            btn.RegisterCallback<ClickEvent>(_ => onClick());
            // When the count text changes width (e.g. 9 -> 999+), re-evaluate the responsive layout so the wider counts
            // are reserved and stay on-screen even without a window resize. Idempotent, so no layout thrash.
            // 当计数文字宽度变化（如 9 -> 999+）时重跑响应式布局，使更宽的计数被预留、无需缩放窗口也能留在屏幕内。幂等，不会抖动。
            btn.RegisterCallback<GeometryChangedEvent>(_ => UpdateResponsive());
            return btn;
        }

        private static ToolbarToggle MakeToggle(string text, bool value, EventCallback<ChangeEvent<bool>> onChange)
        {
            var toggle = new ToolbarToggle { text = text, value = value };
            toggle.RegisterValueChangedCallback(onChange);
            return toggle;
        }

        // ---------- List pane ----------

        private VisualElement BuildListPane()
        {
            _listView = new ListView
            {
                fixedItemHeight = RowHeight,
                selectionType = SelectionType.Multiple, // multi-select so Ctrl+C can copy several rows. 多选，便于 Ctrl+C 复制多行。
                makeItem = MakeRow,
                bindItem = BindRow,
                itemsSource = _rows,
            };
            _listView.style.flexGrow = 1;
            _listView.selectionChanged += OnSelectionChanged;
            _listView.itemsChosen += OnItemsChosen;
            _listView.RegisterCallback<KeyDownEvent>(OnListKeyDown); // Ctrl/Cmd+C copy. Ctrl/Cmd+C 复制。
            // Hide ListView's built-in "List is empty" placeholder on every layout pass.
            // 每次布局时隐藏 ListView 内置的“List is empty”占位。
            _listView.RegisterCallback<GeometryChangedEvent>(_ => HideListEmptyLabel());

            // Wrap the list so a centered "No results" overlay can sit on top of it (shown by UpdateNoResultsLabel when a
            // search matches nothing). PickingMode.Ignore lets clicks pass through to the list's own empty-area handling.
            // 用容器包裹列表，以便在其上叠加居中的 “No results” 提示（由 UpdateNoResultsLabel 在搜索无匹配时显示）。
            // PickingMode.Ignore 让点击穿透到列表自身的空白区处理逻辑。
            var wrapper = new VisualElement();
            wrapper.style.flexGrow = 1;
            wrapper.style.minHeight = DebugxConsoleStyle.ListMinHeight; // a saved detail height can't squeeze the list away. 保存的详情高度不能把列表挤没。
            wrapper.Add(_listView);

            // Shows the search text, where 2022.3 would turn "\n" and "\t" into line breaks and tabs. 显示搜索词，否则 2022.3 会把 "\n"、"\t" 变成换行和制表符。
            _noResultsLabel = new Label { enableRichText = false, parseEscapeSequences = false, pickingMode = PickingMode.Ignore };
            _noResultsLabel.style.position = Position.Absolute;
            _noResultsLabel.style.left = 0;
            _noResultsLabel.style.right = 0;
            _noResultsLabel.style.top = 0;
            _noResultsLabel.style.bottom = 0;
            _noResultsLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _noResultsLabel.style.color = DebugxConsoleStyle.SecondaryText;
            _noResultsLabel.style.fontSize = ConsoleListUtil.NoResultsFontSize;
            _noResultsLabel.style.display = DisplayStyle.None;
            wrapper.Add(_noResultsLabel);
            wrapper.Add(BuildEmptyState());
            LocalizeFirstUse();

            return wrapper;
        }

        private VisualElement MakeRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 4;
            row.style.paddingRight = 4;

            var icon = new Image { name = "icon", scaleMode = ScaleMode.ScaleToFit };
            icon.style.alignSelf = Align.FlexStart; // stays with the first line of a taller row. 行更高时仍与首行对齐。
            icon.style.marginTop = (DebugxConsoleStyle.ListItemHeight - DebugxConsoleStyle.RowIconSize) / 2f;
            icon.style.width = DebugxConsoleStyle.RowIconSize;
            icon.style.height = DebugxConsoleStyle.RowIconSize;
            icon.style.marginRight = DebugxConsoleStyle.RowIconMarginRight;
            icon.style.flexShrink = 0;

            // Timestamp + message are drawn by IMGUI, not UIToolkit Labels: on 2022.3 UIToolkit can only render editor text
            // through SDF font atlases (no hinting), which looks blurry at 11px — especially CJK. IMGUI uses the OS-rasterized
            // hinted glyphs, i.e. exactly what the native Console shows. Picking is ignored so clicks / right-click reach the row.
            // 时间戳 + 消息由 IMGUI 绘制而非 UIToolkit Label：2022.3 的 UIToolkit 只能用 SDF 字体图集（无 hinting）渲染编辑器文字，
            // 11px 下发虚，中文尤甚；IMGUI 用系统光栅化的 hinted 字形，与原生 Console 一致。忽略拾取，使点击/右键仍落到行上。
            var rowText = new RowText();
            var text = new IMGUIContainer { name = "text", userData = rowText, pickingMode = PickingMode.Ignore };
            text.onGUIHandler = () => DrawRowText(text, rowText);
            text.style.flexGrow = 1;
            text.style.alignSelf = Align.Stretch;
            text.style.overflow = Overflow.Hidden;

            var badge = new Label { name = "badge" };
            badge.style.flexShrink = 0;
            badge.style.minWidth = 22;
            badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            // Rounded pill background behind the collapse count, like the native Console. The row is Center-aligned, so
            // the badge hugs its text vertically and reads as a small pill rather than a full-height bar.
            // 折叠计数后的圆角药丸背景，仿原生 Console。行是 Center 对齐，故徽标按文字高度收缩，呈小药丸而非撑满整行的竖条。
            badge.style.backgroundColor = DebugxConsoleStyle.BadgeBgColor;
            badge.style.paddingLeft = DebugxConsoleStyle.BadgePaddingH;
            badge.style.paddingRight = DebugxConsoleStyle.BadgePaddingH;
            badge.style.paddingTop = DebugxConsoleStyle.BadgePaddingV;
            badge.style.paddingBottom = DebugxConsoleStyle.BadgePaddingV;
            badge.style.borderTopLeftRadius = DebugxConsoleStyle.BadgeCornerRadius;
            badge.style.borderTopRightRadius = DebugxConsoleStyle.BadgeCornerRadius;
            badge.style.borderBottomLeftRadius = DebugxConsoleStyle.BadgeCornerRadius;
            badge.style.borderBottomRightRadius = DebugxConsoleStyle.BadgeCornerRadius;

            row.Add(icon);
            row.Add(text);
            row.Add(badge);
            row.AddManipulator(new ContextualMenuManipulator(evt => BuildRowContextMenu(evt, row))); // right-click copy. 右键复制。
            row.RegisterCallback<PointerDownEvent>(evt => OnRowPointerDown(evt, row)); // click highlights the context object. 单击高亮 context 物体。
            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            if (index < 0 || index >= _rows.Count) return;
            CollapsedRow row = _rows[index];
            DebugxLogEntry e = row.Entry;

            element.userData = index; // consumed by the row's context menu. 供该行右键菜单读取。

            var icon = element.Q<Image>("icon");
            icon.image = IconFor(e.LogType);
            TintRowIcon(icon);

            var text = element.Q<IMGUIContainer>("text");
            var rt = (RowText)text.userData;
            rt.Time = _showTimestamp ? TimestampText(e) : null;
            rt.Frame = _showFrame ? FrameText(e) : null;
            rt.Lines = _rowLines;
            rt.Rich = LineText(e.RichText, _rowLines);
            // Search matches get a blue background drawn behind them (list rows only; IMGUI can't render <mark>).
            // 搜索命中处在其后绘制蓝色底（仅列表行；IMGUI 不支持 <mark>）。
            rt.Visible = ConsoleListUtil.FindHits(rt.Rich, _store.Filter, rt.Hits, rt.HitLengths);
            SplitHits(rt.Visible, rt.Hits, rt.HitLengths, rt.Segments);
            rt.Widths.Clear(); // new text / hits: measure again on the next repaint. 新文本/命中：下次重绘时重新测量。
            text.MarkDirtyRepaint(); // IMGUIContainer only redraws when marked dirty. IMGUIContainer 仅在标脏后重绘。

            var badge = element.Q<Label>("badge");
            if (row.Count > 1)
            {
                badge.text = ConsoleListUtil.CountText(row.Count);
                badge.style.display = DisplayStyle.Flex;
            }
            else
            {
                badge.style.display = DisplayStyle.None;
            }
        }

        /// <summary>Per-row text bound by BindRow and drawn by DrawRowText. 由 BindRow 绑定、DrawRowText 绘制的行文本数据。</summary>
        private sealed class RowText
        {
            /// <summary>Timestamp text; null = column hidden. 时间戳文本；null = 隐藏该列。</summary>
            public string Time;
            /// <summary>Frame number text; null = column hidden. 帧号文本；null = 隐藏该列。</summary>
            public string Frame;
            /// <summary>Lines a row shows. 每行显示的行数。</summary>
            public int Lines;
            /// <summary>Rich message, its line breaks kept when <see cref="Lines"/> is more than one. 富文本消息，<see cref="Lines"/> 大于 1 时保留换行。</summary>
            public string Rich;
            /// <summary>Tag-stripped message, set only when there are search hits. 去标签后的消息，仅在有搜索命中时设置。</summary>
            public string Visible;
            /// <summary>Search hit starts in <see cref="Visible"/>. 搜索命中在 <see cref="Visible"/> 中的起点。</summary>
            public readonly List<int> Hits = new List<int>();
            /// <summary>Length of each hit. 每个命中的长度。</summary>
            public readonly List<int> HitLengths = new List<int>();
            /// <summary>The hits cut at line breaks, in order; see <see cref="SplitHits"/>. 按换行切开的命中，按先后排列；见 <see cref="SplitHits"/>。</summary>
            public readonly List<(int Line, int LineStart, int Start, int End)> Segments =
                new List<(int, int, int, int)>();
            /// <summary>
            /// Measured text widths from the line start to the start / end (x, y) of each segment, negative until measured;
            /// segments past the right edge are not measured. They only depend on the text and the style, so repaints (every
            /// tick during a log flood) don't re-measure.
            /// 各段起点/终点到所在行首的文本宽度（x, y），未测量时为负；超出右边缘的段不测量。它们只取决于文本与样式，故重绘（日志刷屏时
            /// 每帧都有）不再重复测量。
            /// </summary>
            public readonly List<Vector2> Widths = new List<Vector2>();
            /// <summary>The skin <see cref="Widths"/> was measured with. 测量 <see cref="Widths"/> 时的皮肤。</summary>
            public bool WidthsProSkin;
        }

        // The text of a row that shows the message's first lines; one line is the shared single-line text. Each line gets the
        // single row's character budget, so a long first line doesn't hide the next ones.
        // 显示消息前几行的行文本；只有一行时用共享的单行文本。每行都有单行的字符额度，使很长的首行不会挤掉后面几行。
        private static string LineText(string richText, int lines)
        {
            if (lines <= 1) return ConsoleListUtil.RowText(richText);
            if (string.IsNullOrEmpty(richText)) return string.Empty;

            int end = richText.Length;
            while (end > 0 && (richText[end - 1] == '\n' || richText[end - 1] == '\r')) end--; // nothing to show there. 那里没有内容。
            int max = Math.Min(end, ConsoleTextUtil.RowTextMaxLength * lines);
            int cut = max;
            for (int i = 0, breaks = 0; i < max; i++)
                if (richText[i] == '\n' && ++breaks == lines) { cut = i; break; }

            string s = cut < end ? ConsoleTextUtil.Truncate(richText, cut)
                : end < richText.Length ? richText.Substring(0, end) : richText;
            return s.Replace('\r', ' ');
        }

        // Cut each hit at the line breaks of the visible text: (line, where the line starts, part's start, part's end).
        // 按可见文本的换行切开各处命中：（行号、该行起点、该段起点、该段终点）。
        private static void SplitHits(string visible, List<int> hits, List<int> lengths,
            List<(int Line, int LineStart, int Start, int End)> segments)
        {
            segments.Clear();
            if (visible == null) return;
            int line = 0, lineStart = 0, newline = visible.IndexOf('\n');
            for (int i = 0; i < hits.Count; i++)
            {
                int start = hits[i], end = start + lengths[i];
                while (start < end)
                {
                    while (newline >= 0 && newline < start)
                    {
                        line++;
                        lineStart = newline + 1;
                        newline = visible.IndexOf('\n', lineStart);
                    }
                    int stop = newline >= 0 && newline < end ? newline : end;
                    if (stop > start) segments.Add((line, lineStart, start, stop));
                    start = stop + 1;
                }
            }
        }

        private static GUIStyle s_rowStyle, s_rowLinesStyle, s_rowMeasureStyle, s_rowTimeStyle;
        private static bool s_rowStyleProSkin;
        private static float s_rowLineHeight;
        private static Color s_rowHighlightColor;

        // Draw one row's timestamp, frame number and message with IMGUI (native-Console-sharp text), search hits as blue
        // boxes behind it.
        // 用 IMGUI 绘制一行的时间戳、帧号与消息（与原生 Console 同样清晰），搜索命中在文字后绘制蓝色底块。
        private static void DrawRowText(IMGUIContainer container, RowText rt)
        {
            if (Event.current.type != EventType.Repaint || rt.Rich == null) return;

            if (s_rowStyle == null || s_rowStyleProSkin != EditorGUIUtility.isProSkin)
            {
                s_rowStyleProSkin = EditorGUIUtility.isProSkin; // rebuild on skin switch so the text color follows. 切换皮肤时重建，使文字颜色跟随。
                s_rowStyle = new GUIStyle(EditorStyles.label)
                {
                    richText = true, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(2, 2, 0, 0), margin = new RectOffset(),
                };
                s_rowLinesStyle = new GUIStyle(s_rowStyle) { alignment = TextAnchor.UpperLeft };
                s_rowMeasureStyle = new GUIStyle(s_rowStyle) { richText = false, padding = new RectOffset() };
                s_rowTimeStyle = new GUIStyle(s_rowMeasureStyle) { padding = s_rowStyle.padding };
                s_rowTimeStyle.normal.textColor = DebugxConsoleStyle.SecondaryText;
                s_rowLineHeight = s_rowMeasureStyle.CalcHeight(new GUIContent("A\nA"), 100f)
                    - s_rowMeasureStyle.CalcHeight(new GUIContent("A"), 100f);
                ColorUtility.TryParseHtmlString("#" + ConsoleListUtil.SearchHighlightHex, out s_rowHighlightColor);
            }

            Rect r = container.contentRect;
            // The columns stay level with the first line. 各列与首行对齐。
            float firstLineHeight = rt.Lines > 1 ? DebugxConsoleStyle.ListItemHeight : r.height;
            if (rt.Time != null) DrawColumn(ref r, rt.Time, DebugxConsoleStyle.TimestampWidth, firstLineHeight);
            if (rt.Frame != null) DrawColumn(ref r, rt.Frame, DebugxConsoleStyle.FrameWidth, firstLineHeight);
            float textTop = rt.Lines > 1
                ? r.y + Mathf.Floor((DebugxConsoleStyle.ListItemHeight - s_rowLineHeight) / 2f) : r.y;

            if (rt.Visible != null)
            {
                // Hit x-offsets are measured on the tag-stripped text: exact for <color>, ~1px off after <b>/<i>.
                // 命中横向偏移在去标签文本上测量：<color> 下精确，<b>/<i> 之后约有 1px 偏差。
                if (rt.WidthsProSkin != s_rowStyleProSkin)
                {
                    rt.Widths.Clear();
                    rt.WidthsProSkin = s_rowStyleProSkin;
                }

                float textX = r.x + s_rowStyle.padding.left, textRight = r.xMax - s_rowStyle.padding.right;
                int fullLine = -1; // its remaining hits are past the right edge. 该行余下的命中都在右边缘之外。
                for (int i = 0; i < rt.Segments.Count; i++)
                {
                    if (i == rt.Widths.Count) rt.Widths.Add(new Vector2(-1f, -1f));
                    (int line, int lineStart, int start, int end) = rt.Segments[i];
                    if (line == fullLine) continue;
                    Vector2 w = rt.Widths[i];
                    if (w.x < 0f)
                        rt.Widths[i] = w = new Vector2(MeasureRowText(rt.Visible, lineStart, start),
                            MeasureRowText(rt.Visible, lineStart, end));
                    float x0 = textX + w.x;
                    if (x0 >= textRight) { fullLine = line; continue; }
                    float x1 = Mathf.Min(textX + w.y, textRight);
                    Rect box = rt.Lines > 1
                        ? new Rect(x0, textTop + line * s_rowLineHeight, x1 - x0, s_rowLineHeight)
                        : new Rect(x0, r.y + 2, x1 - x0, r.height - 4);
                    EditorGUI.DrawRect(box, s_rowHighlightColor);
                }
            }

            if (rt.Lines > 1) GUI.Label(new Rect(r.x, textTop, r.width, r.yMax - textTop), rt.Rich, s_rowLinesStyle);
            else GUI.Label(r, rt.Rich, s_rowStyle);
        }

        private static void DrawColumn(ref Rect r, string text, float width, float height)
        {
            GUI.Label(new Rect(r.x, r.y, width, height), text, s_rowTimeStyle);
            r.xMin += width;
        }

        private static readonly GUIContent s_measureContent = new GUIContent();

        private static float MeasureRowText(string text, int start, int end)
        {
            if (end <= start) return 0f;
            s_measureContent.text = text.Substring(start, end - start);
            return s_rowMeasureStyle.CalcSize(s_measureContent).x;
        }

        // ---------- Detail pane ----------

        private VisualElement BuildDetailPane()
        {
            // One IMGUIContainer renders message + stacktrace as a single selectable rich-text block, matching the native
            // Console: cross-line drag-select + Ctrl/Cmd+C, member colors, and clickable <a href> source links
            // (SelectableLabel routes clicks through EditorGUI.DoTextField -> hyperLinkClicked -> the global file-opener).
            // Uniform on 2021.3 and 2022+, so no version split; right-click copy is handled inside the IMGUI handler.
            // 一个 IMGUIContainer 将 消息+堆栈 渲染为单个可选中富文本块，对齐原生 Console：跨行拖选 + Ctrl/Cmd+C、成员着色、
            // 可点击的 <a href> 源码链接（SelectableLabel 的点击经 EditorGUI.DoTextField -> hyperLinkClicked -> 全局打开文件）。
            // 2021.3 与 2022+ 一致，无需版本分支；右键复制在 IMGUI 处理器内实现。
            _detailImgui = new IMGUIContainer(OnDetailGUI);
            _detailImgui.style.flexGrow = 1;  // fill the pane so the inner scroll view gets real height. 填满面板，使内部滚动视图获得实际高度。
            _detailImgui.style.minHeight = 0; // allow shrinking inside the split pane. 允许在分栏内收缩。
            return _detailImgui;
        }

        // Entry point on selection change and ClearConsole. Stores the entry, rebuilds the combined rich text under the
        // current ScriptOnly filter, resets scroll, and forces one repaint (data changed outside the IMGUI event loop).
        // 选中变化与 ClearConsole 的入口。存条目、按当前 仅脚本 过滤重建合并富文本、重置滚动，并强制一次重绘（数据在 IMGUI 事件循环外变化）。
        private void UpdateDetail(DebugxLogEntry e)
        {
            _detailEntry = e;
            RebuildDetailText();
            _detailScrollPos = Vector2.zero;
            _detailImgui?.MarkDirtyRepaint();
        }

        // Build the cached combined rich text: message (RichText, member colors) + each visible stack frame, with source
        // frames wrapped as <a href="path" line="n">raw</a> so the native hyperlink handler navigates on click. Respects
        // the ScriptOnly (IsStackFrameVisible) filter and records the ScriptOnly state the cache was built under.
        // 构建缓存的合并富文本：消息（RichText，成员色）+ 每个可见堆栈帧，源码帧包成 <a href="path" line="n">raw</a>，
        // 使原生超链接处理器点击可跳转。遵循 仅脚本(IsStackFrameVisible) 过滤，并记录构建时的 仅脚本 状态。
        private void RebuildDetailText()
        {
            _detailScriptOnlyCache = _stackScriptOnly;

            DebugxLogEntry e = _detailEntry;
            if (e == null)
            {
                _detailCombinedText = string.Empty;
                _detailContent.text = string.Empty;
                return;
            }

            var sb = new StringBuilder();
            sb.Append(e.RichText);

            List<StackFrameInfo> frames = StackTraceParser.Parse(e.StackTrace);
            foreach (StackFrameInfo frame in frames)
            {
                if (frame.HideInCallstack) continue;       // [HideInCallstack] forwarder frames are always dropped. [HideInCallstack] 转发帧始终剔除。
                if (!IsStackFrameVisible(frame)) continue; // Script-Only / Full toggle (View menu). 仅脚本/完整 切换（视图菜单）。
                sb.Append('\n').Append(BuildStackFrameRichLine(frame));
            }
            _detailCombinedText = sb.ToString();
            _detailContent.text = _detailCombinedText;
        }

        // One stacktrace line as rich text. For a source frame, ONLY the "path:line" text inside the trailing "(at …)" is
        // wrapped as <a href="FilePath" line="Line">path:line</a> — the method signature and the "(at"/")" punctuation stay
        // plain, matching the native Console (which only underlines the location, not the whole line). The link span is
        // located on the RawLine itself so its visible text and exact spacing are preserved; href/line use the already-parsed
        // FilePath/Line. Only the attribute's own quote is escaped. An unexpected shape leaves the whole line plain.
        // 一行堆栈的富文本。对源码帧，仅把结尾 "(at …)" 括号内的 "路径:行号" 包成 <a href="FilePath" line="Line">路径:行号</a>——
        // 方法签名与 "(at"/")" 标点保持普通文本，对齐原生 Console（只给位置加下划线，而非整行）。在 RawLine 上定位链接片段以保留其
        // 可见文本与原始空格；href/line 用已解析的 FilePath/Line。仅转义属性内的引号。形态异常则整行保持普通文本。
        private static string BuildStackFrameRichLine(StackFrameInfo frame)
        {
            if (!frame.HasSource) return frame.RawLine;

            string raw = frame.RawLine;
            int atIdx = raw.LastIndexOf("(at ", StringComparison.Ordinal);
            int closeIdx = raw.LastIndexOf(')');
            if (atIdx < 0 || closeIdx <= atIdx + 4) return raw; // no locatable "(at path:line)" span. 找不到可定位的 "(at 路径:行号)" 片段。

            int pathStart = atIdx + 4;                                        // just past "(at ". 紧跟 "(at " 之后。
            string prefix = raw.Substring(0, pathStart);                     // "Type:Method () (at "
            string pathText = raw.Substring(pathStart, closeIdx - pathStart); // "Assets/Foo/Bar.cs:42"
            string suffix = raw.Substring(closeIdx);                          // ")" (+ any trailing whitespace). ")"（及尾随空白）。
            string href = (frame.FilePath ?? string.Empty).Replace("\"", "&quot;");
            return $"{prefix}<a href=\"{href}\" line=\"{frame.Line}\">{pathText}</a>{suffix}";
        }

        // IMGUI handler for the detail block. IMGUIContainer doesn't scroll, so we host a GUILayout scroll view; the
        // SelectableLabel is sized to full content height via CalcHeight, renders selectable rich text (member colors +
        // clickable <a href> source links), and a right-click Copy All / Copy Stack menu is offered.
        // 详情块的 IMGUI 处理器。IMGUIContainer 不自滚，故内置一个 GUILayout 滚动视图；SelectableLabel 用 CalcHeight 撑到内容全高，
        // 渲染可选中富文本（成员色 + 可点击的 <a href> 源码链接），并提供右键 复制全部 / 复制堆栈 菜单。
        private void OnDetailGUI()
        {
            // Safety: if the ScriptOnly filter changed since the last rebuild, refresh the cache. 安全：仅脚本 过滤若已变则刷新缓存。
            if (_detailScriptOnlyCache != _stackScriptOnly) RebuildDetailText();

            GUIStyle style = DetailStyle;
            string text = _detailCombinedText;

            // Usable content width = container width - vertical scrollbar (~16) - style L/R padding; fall back to the view
            // width before the first layout (width <= 1). 可用内容宽度 = 容器宽 - 竖直滚动条(~16) - 样式左右内边距；首次布局前(宽<=1)回退视图宽。
            float w = _detailImgui != null ? _detailImgui.contentRect.width : 0f;
            if (w <= 1f) w = EditorGUIUtility.currentViewWidth;
            float wrapWidth = Mathf.Max(1f, w - 16f - style.padding.horizontal);
            float h = style.CalcHeight(_detailContent, wrapWidth);

            _detailScrollPos = GUILayout.BeginScrollView(_detailScrollPos);
            Rect labelRect = GUILayoutUtility.GetRect(_detailContent, style, GUILayout.ExpandWidth(true), GUILayout.Height(h));

            // Right-click => Copy All / Copy Stack. Handle before SelectableLabel so the event isn't swallowed. Built in
            // IMGUI because a UIToolkit ContextualMenuManipulator on an IMGUIContainer is unreliable.
            // 右键 => 复制全部 / 复制堆栈。须在 SelectableLabel 之前处理以免被吞。用 IMGUI，因 IMGUIContainer 上的 UIToolkit 右键菜单不可靠。
            if (Event.current.type == EventType.ContextClick && labelRect.Contains(Event.current.mousePosition))
            {
                ShowDetailContextMenu();
                Event.current.Use();
            }

            // SelectableLabel: cross-line drag-select + Ctrl/Cmd+C; richText keeps member colors; <a> clicks route through
            // EditorGUI.DoTextField -> hyperLinkClicked -> the global file-opener (we do not subscribe -> no double-open).
            // SelectableLabel：跨行拖选 + Ctrl/Cmd+C；richText 保留成员色；<a> 点击经 EditorGUI.DoTextField -> hyperLinkClicked -> 全局打开文件（我们不订阅 -> 不会重复打开）。
            EditorGUI.SelectableLabel(labelRect, text, style);

            // Trailing pad inside the scroll content so the last wrapped line fully clears the viewport bottom when scrolled
            // down — CalcHeight can under-measure the wrapped height by up to ~a line, otherwise clipping half the last row.
            // 滚动内容末尾的留白，使下滚到底时最后一折行完整露出——否则 CalcHeight 对折行高度可能少算近一行、裁掉最后一行的一半。
            GUILayout.Space(DebugxConsoleStyle.DetailBottomPad);

            GUILayout.EndScrollView();
        }

        // The detail text style: native Console's "CN Message" (already richText + wordWrap), cloned before mutating so we
        // don't leak tweaks into the shared skin; falls back to a rich-text label clone if the style name is absent.
        // Rebuilt when the editor skin flips: switching Dark/Light does NOT reload the script domain, so a once-cached
        // skin-dependent text color goes stale (the same trap ColorDispenser avoids). We also force the default
        // (non-<color>) text color to the current skin's standard label color for every SelectableLabel state — otherwise
        // stack-trace and Uncategorized lines (which carry no <color> tag) render in whatever color the cached clone
        // happened to hold, e.g. black-on-dark after a Light->Dark switch. Member <color> spans still override it.
        // 详情文本样式：原生 Console 的 "CN Message"（本就 richText + wordWrap），修改前克隆以免污染共享皮肤；样式缺失则回退到富文本 label 克隆。
        // 皮肤翻转时重建：切换 Dark/Light 不会重载脚本域，故一次性缓存的皮肤相关文字色会过期（ColorDispenser 规避的同一陷阱）。
        // 并强制把默认（无 <color>）文字色设为当前皮肤的标准 label 色，覆盖 SelectableLabel 各状态——否则堆栈与未分类行（不带
        // <color> 标签）会沿用缓存克隆里的颜色，如 Light→Dark 切换后在暗色底上呈黑字。成员的 <color> 片段仍会覆盖此默认色。
        private GUIStyle DetailStyle
        {
            get
            {
                bool isDark = EditorGUIUtility.isProSkin;
                if (_detailStyle == null || _detailStyleIsProSkin != isDark)
                {
                    GUIStyle src = GUI.skin.FindStyle("CN Message");
                    _detailStyle = src != null
                        ? new GUIStyle(src) { richText = true, wordWrap = true }
                        : new GUIStyle(EditorStyles.label) { richText = true, wordWrap = true, padding = new RectOffset(6, 6, 6, 6) };

                    // Skin-correct default text color for all states SelectableLabel may draw in (normal + when the label
                    // is focused/selected). 各状态（普通 + 选中/聚焦时）都用与当前皮肤匹配的默认文字色。
                    Color textColor = EditorStyles.label.normal.textColor;
                    _detailStyle.normal.textColor = textColor;
                    _detailStyle.focused.textColor = textColor;
                    _detailStyle.active.textColor = textColor;
                    _detailStyle.hover.textColor = textColor;

                    _detailStyleIsProSkin = isDark;
                }
                return _detailStyle;
            }
        }

        // Right-click copy menu of the current detail entry. 当前详情条目的右键复制菜单。
        private void ShowDetailContextMenu()
        {
            DebugxLogEntry e = _detailEntry;
            if (e == null) return;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(EditorText.CopyMessageAndStack), false,
                () => CopyEntries(new List<DebugxLogEntry> { e }, withStack: true));
            if (!string.IsNullOrEmpty(e.StackTrace))
                menu.AddItem(new GUIContent(EditorText.CopyStack), false,
                    () => EditorGUIUtility.systemCopyBuffer = StackTraceParser.StripHiddenFrames(e.StackTrace));
            menu.ShowAsContext();
        }

        // The visible divider is the detail pane's top border (set in CreateGUI), so here we only neutralize the split
        // view's own floating dragline: make the anchor + line fully transparent (inline styles also kill the theme's
        // :hover recolor) and shrink the anchor to a small drag grab-strip. This stops a list-row sliver from showing in
        // the (previously themed) anchor band below the seam, while the splitter stays draggable.
        // 可见分隔线改由详情面板的上边框绘制（见 CreateGUI），这里只中和拆分视图自带的浮动 dragline：把 anchor 与 line 全透明
        // （内联样式同时消除主题的 :hover 变色），并把 anchor 收成小的拖拽抓取条。这样接缝下方那条（原本有主题底色的）anchor 带
        // 不再露出列表行残余，同时分隔线仍可拖拽。
        private static void StyleDetailDivider(TwoPaneSplitView split)
        {
            VisualElement anchor = split.Q(className: "unity-two-pane-split-view__dragline-anchor");
            if (anchor != null)
            {
                anchor.style.backgroundColor = Color.clear;
                anchor.style.height = DebugxConsoleStyle.DetailDividerGrabSize; // shrink the invisible grab/hover band. 收窄不可见的抓取/悬停带。
            }

            VisualElement line = split.Q(className: "unity-two-pane-split-view__dragline");
            if (line != null) line.style.backgroundColor = Color.clear; // hidden; the detail pane's top border is the real line. 隐藏；真正的分隔线是详情面板的上边框。
        }

        // ---------- Refresh / update loop ----------

        private void OnEditorUpdate()
        {
            if (_store == null) return;
            if (_memberRulesStale) ApplyMemberRules();
            PumpCompileMirror();           // may inject compiler/import entries into the collector queue. 可能向采集队列注入编译器/导入条目。
            _store.Pump();                 // drains them (and live-channel entries) into the buffer. 将它们（及 live 通道条目）排空进缓冲。
            NoteDroppedLogs();
            PumpNativeMirror();            // native-only rows, matched against the live entries just drained. 纯原生行，与刚排空的 live 条目配对。
            if (_listView == null) return; // UI not built yet (OnEnable runs before CreateGUI). UI 尚未构建。
            if (_revealText != null) TryReveal();

            // Throttled, and skipped while hidden: user actions still refresh at once through ForceRefresh.
            // 限频，且隐藏时跳过：用户操作仍经 ForceRefresh 立即刷新。
            double now = EditorApplication.timeSinceStartup;
            if (!_isVisible || now - _lastRebuildTime < RebuildInterval) return;

            // Reading history in a full buffer: every new log evicts the oldest and shifts every row, so the rows being read
            // would keep sliding away. Only the counts follow; the list catches up once scrolled back to the bottom.
            // Except when highlighting gave the search regex up: the rows still follow it.
            // 缓冲已满时上翻查看历史：每条新日志都会挤掉最旧的一条、让所有行前移，正在看的行会一直滑走。此时只更新计数，滚回底部后列表再补刷。
            // 高亮时放弃了搜索正则则除外：列表还是按正则过滤的。
            if (!_stickToBottom && ListCanScroll() && _store.Buffer.Count >= _store.Capacity
                && _store.Filter.SearchError == _shownSearchError)
            {
                _lastRebuildTime = now;
                // Only when logs came in: a recount walks the whole buffer. 仅在有新日志时：重算要遍历整个缓冲。
                if (_store.Buffer.Version != _countedBufferVersion)
                {
                    _countedBufferVersion = _store.Buffer.Version;
                    _store.Statistics.Recompute(_store.Buffer);
                    UpdateCounts();
                }
                return;
            }

            if (_store.TryRebuildView())
            {
                _lastRebuildTime = now;
                RefreshView();
            }
        }

        private void OnBecameVisible() => _isVisible = true;
        private void OnBecameInvisible() => _isVisible = false;

        private void OnCriteriaChanged()
        {
            SavePrefs();
            ApplyCriteriaToStore();
            UpdateSearchState();
            ForceRefresh();
        }

        private void ApplyCriteriaToStore()
        {
            _store.SetFilterCriteria(_criteria);
        }

        private void ForceRefresh()
        {
            _store.MarkViewDirty();
            _store.TryRebuildView();
            RefreshView();
        }

        // ---------- Reveal (status-bar click) ----------

        // First line (rich text stripped) of the log to select, set by RevealEntry; null when nothing is pending.
        // 待选中日志的首行（已去富文本），由 RevealEntry 设置；无待处理时为 null。
        private string _revealText;
        private double _revealUntil;
        // The log may still be on its way: queued, or a native-only row waiting for the mirror's next poll.
        // 日志可能还在路上：仍在队列中，或是等待镜像下次轮询的纯原生行。
        private const double RevealWaitSeconds = 2;
        // shortcut: only the newest entries are searched, since the status bar shows the latest log; raise it if a burst
        // of logs right after the click can push the clicked one further back.
        // 捷径：只搜最新的若干条，因为状态栏显示的是最新日志；若点击后紧跟的大量日志会把它挤得更靠前，再调大。
        private const int RevealSearchDepth = 500;

        /// <summary>
        /// Select (and scroll to) the newest log whose first line matches <paramref name="text"/>, e.g. the status-bar
        /// message the user clicked. Waits briefly if that log hasn't reached the buffer yet; does nothing if the current
        /// filters hide it.
        /// 选中（并滚动到）首行与 <paramref name="text"/> 匹配的最新日志，例如用户点击的状态栏消息。若该日志尚未进入缓冲则稍等；
        /// 被当前过滤隐藏时不做任何事。
        /// </summary>
        internal void RevealEntry(string text)
        {
            _revealText = FirstLine(ConsoleTextUtil.StripRichText(text));
            _revealUntil = EditorApplication.timeSinceStartup + RevealWaitSeconds;
            _nextNativePoll = 0; // a native-only message may still be waiting for a slow-paced scan. 纯原生消息可能还在等间隔拉长的扫描。
        }

        private void TryReveal()
        {
            if (_revealText.Length == 0 || EditorApplication.timeSinceStartup > _revealUntil)
            {
                _revealText = null;
                return;
            }

            LogRingBuffer buf = _store.Buffer;
            DebugxLogEntry target = null;
            for (int i = buf.Count - 1; i >= 0 && i >= buf.Count - RevealSearchDepth && target == null; i--)
            {
                // RichText is what Unity logged (Debugx logs included), so it matches the status bar's text.
                // RichText 即 Unity 收到的日志串（Debugx 日志也是），故与状态栏文字一致。
                if (FirstLine(ConsoleTextUtil.StripRichText(buf[i].RichText)).StartsWith(_revealText, StringComparison.Ordinal))
                    target = buf[i];
            }
            if (target == null) return; // not arrived yet: retry next tick. 尚未到达：下一帧重试。
            _revealText = null;

            ForceRefresh();
            LogCollapser.Mode mode = _store.CollapseMode;
            LogCollapser.RowKey id = LogCollapser.RowIdentity(target, mode);
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Entry == null || !LogCollapser.RowIdentity(_rows[i].Entry, mode).Equals(id)) continue;
                _stickToBottom = false; // keep the selected row in view instead of tailing. 让选中行留在视野内，而不是尾随最新。
                _listView.SetSelection(i);
                _listView.ScrollToItem(i);
                return;
            }
        }

        private static string FirstLine(string s)
        {
            int nl = s.IndexOf('\n');
            return (nl >= 0 ? s.Substring(0, nl) : s).Trim();
        }

        private readonly ListSelectionKeeper _selection = new ListSelectionKeeper();

        private void RefreshView()
        {
            // Remember the whole selection (and the primary row) before the rows are rebuilt: see ListSelectionKeeper.
            // 重建行列表前记下整份选中（以及主选中行）：见 ListSelectionKeeper。
            _selection.Capture(_rows, _listView.selectedIndices, _selectedIndex, _store.CollapseMode);

            // Before the rows are bound: binding can give the regex up too, which the next tick then shows and refilters for.
            // 在绑定行之前：绑定时也可能放弃正则，留给下一帧显示并重新过滤。
            if (_store.Filter.SearchError != _shownSearchError) UpdateSearchState();

            _rows.Clear();
            IReadOnlyList<CollapsedRow> src = _store.Rows;
            for (int i = 0; i < src.Count; i++)
                _rows.Add(src[i]);

            _listView.RefreshItems();
            HideListEmptyLabel();
            UpdateCounts();
            ReconcileSelection();

            // Tail: auto-scroll to the newest entry only while the list is stuck to the bottom (native behaviour).
            // Scrolling up pauses the tail; scrolling back to the bottom resumes it (see OnListScrolled).
            // Tail：仅当列表贴底时自动滚到最新条目（对标原生）。上滚暂停 tail，回到底部恢复（见 OnListScrolled）。
            EnsureListScrollHook();
            if (_stickToBottom && _rows.Count > 0)
                _listView.ScrollToItem(_rows.Count - 1);

            UpdateNoResultsLabel();
            UpdateEmptyState();
        }

        // Put the selection captured by RefreshView back on the same entries, so the highlight, the detail pane and Copy keep
        // referring to them after eviction/filtering shifts the rows; surviving rows keep their multi-selection. Clears when
        // none survive. SetSelectionWithoutNotify avoids re-firing OnSelectionChanged.
        // 把 RefreshView 记下的选中放回同一批条目上，使淘汰/过滤导致行偏移后，高亮、详情与 Copy 仍指向它们；幸存行保留多选。
        // 全部消失时清除。SetSelectionWithoutNotify 避免再次触发 OnSelectionChanged。
        private void ReconcileSelection()
        {
            List<int> kept = _selection.Reconcile(_rows, out int primaryIndex);
            if (kept == null) return; // nothing was selected. 原本无选中。

            if (kept.Count == 0)
            {
                _selectedIndex = -1;
                _listView.ClearSelection();
                UpdateDetail(null);
                return;
            }

            _selectedIndex = primaryIndex >= 0 ? primaryIndex : kept[0];
            _listView.SetSelectionWithoutNotify(kept);
            TintRowIcons();
            // Primary was evicted but other rows survive: show the new primary's detail so it stays coherent.
            // 主选中被淘汰但其它行幸存：改显示新的主选中详情，保持一致。
            if (primaryIndex < 0)
                UpdateDetail(_rows[_selectedIndex].Entry);
        }

        // Lazily hook the ListView's internal scroll view to track whether it is at the bottom. Retried each refresh
        // until the scroll view exists. If it never resolves, _stickToBottom stays true (always tails) — safe fallback.
        // 惰性挂接 ListView 内部滚动视图以跟踪是否贴底。每次刷新重试直到滚动视图存在。若始终解析不到，_stickToBottom 保持 true
        //（始终 tail）——安全降级。
        private void EnsureListScrollHook()
        {
            if (_listScroll != null || _listView == null) return;
            _listScroll = _listView.Q<ScrollView>();
            if (_listScroll == null) return;
            _listScroll.verticalScroller.valueChanged += OnListScrolled;
            // RefreshView calls ScrollToItem synchronously in the same frame the rows changed, before the ScrollView has
            // recomputed its content height / scroller.highValue, so it lands one item short of the bottom — and never
            // corrects once the log stream stops (no further RefreshView fires). Re-run ScrollToItem when the content
            // geometry has actually been recomputed (highValue now fresh) so it reaches the true bottom.
            // RefreshView 在改行的同一帧同步调用 ScrollToItem，早于 ScrollView 重算内容高度/scroller.highValue，故会差最新一行——
            // 且日志流一停就不再触发 RefreshView、永久停在差一点处。待内容几何真正重算后（highValue 已刷新）再补一次，落到真正底部。
            _listScroll.contentContainer.RegisterCallback<GeometryChangedEvent>(OnListContentGeometryChanged);
            // The view can get shorter while the content stays the same, e.g. when the "N logs dropped" line appears above it.
            // 内容不变时视口也可能变矮，如上方出现“已丢弃 N 条”时。
            _listScroll.contentViewport.RegisterCallback<GeometryChangedEvent>(OnListContentGeometryChanged);
        }

        // Fires after the list content or its viewport has been laid out (e.g. new rows added). Only tails when stuck to the
        // bottom, so a user who scrolled up to read history is left alone. Scrolling shifts the content by transform, not
        // layout, so it does not re-trigger this — no feedback loop.
        // 列表内容或视口完成布局后触发（如新增行）。仅在贴底时尾随，故上滚查看历史的用户不受打扰。滚动改的是 transform 而非布局，
        // 不会再次触发本回调——无反馈环。
        private void OnListContentGeometryChanged(GeometryChangedEvent evt)
        {
            // The row height changed while scrolled up: put the same row back at the top. 上翻时改了行高：把原来的首个可见行放回顶部。
            if (_pendingTopRow >= 0f)
            {
                _listScroll.scrollOffset = new Vector2(_listScroll.scrollOffset.x, _pendingTopRow * _listView.fixedItemHeight);
                _pendingTopRow = -1f;
                _stickToBottom = false; // a shorter list may have clamped the old offset to its bottom. 列表变矮时旧偏移可能被钳到底部。
                return;
            }

            // A list that fits is at its bottom: follow new rows again once it overflows, or a filter that left a few rows
            // after scrolling up would leave the list stuck at the top.
            // 放得下的列表就算在底部：之后行数超出一屏时要继续追新，否则上翻后过滤到只剩几行，列表会停在顶部。
            if (!ListCanScroll()) _stickToBottom = true;
            if (!_stickToBottom || _rows.Count == 0) return;
            _listView.ScrollToItem(_rows.Count - 1);
        }

        private void OnListScrolled(float value)
        {
            if (_listScroll == null) return;
            Scroller s = _listScroll.verticalScroller;
            _stickToBottom = value >= s.highValue - 1f; // at (or within 1px of) the bottom. 处于（或距）底部 1px 内。
        }

        // Whether the rows overflow the view, i.e. there is a scroll position to lose. When they all fit, no scroll event
        // fires to resume tailing, so a list paused off the bottom would stay frozen.
        // 行是否超出视图，即是否存在会丢失的滚动位置。全部放得下时不会触发滚动事件来恢复尾随，停在非底部的列表会一直冻结。
        private bool ListCanScroll() => _listScroll != null && _listScroll.verticalScroller.highValue >= 1f;

        private void UpdateCounts()
        {
            LogStatistics s = _store.Statistics;
            _logCount.text = ConsoleListUtil.CountText(s.LogCount);
            _warnCount.text = ConsoleListUtil.CountText(s.WarningCount);
            _errorCount.text = ConsoleListUtil.CountText(s.ErrorCount);

            // Gray "_g" icon when that severity's count is 0; colored icon otherwise (gray missing → keep colored).
            // 某类型计数为 0 时用灰色 "_g" 图标；否则用彩色（灰色缺失则保持彩色）。
            SetCountIcon(_logButton, s.LogCount, _iconLog, _iconLogGray);
            Image logIcon = _logButton.Q<Image>("count-icon");
            if (logIcon != null) logIcon.tintColor = _logIconTint;
            SetCountIcon(_warnButton, s.WarningCount, _iconWarn, _iconWarnGray);
            SetCountIcon(_errorButton, s.ErrorCount, _iconError, _iconErrorGray);
            UpdateDroppedLabel();
        }

        // Builds the text only when the number changes. 仅在数字变化时拼字符串。
        private void UpdateDroppedLabel()
        {
            if (_droppedLabel == null) return;
            long dropped = Dropped;
            if (dropped == _shownDropped) return;
            _shownDropped = dropped;
            // "Oldest" is only true while the full buffer is all that dropped any. 只有全是缓冲满了丢的，才能说“最旧的”。
            _droppedLabel.text = _store.DroppedByBackpressure > _droppedNewBaseline
                ? EditorText.Dropped.Format(dropped)
                : EditorText.DroppedOldest.Format(dropped, _store.Capacity);
            _droppedLabel.tooltip = EditorText.DroppedTooltip;
            _droppedLabel.style.display = dropped > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void SetCountIcon(VisualElement btn, int count, Texture colored, Texture gray)
        {
            Image img = btn?.Q<Image>("count-icon");
            if (img != null) img.image = (count == 0 && gray != null) ? gray : colored;
        }

        private void UpdateCountButtonStates()
        {
            SetCountActive(_logButton, _criteria.ShowLog);
            SetCountActive(_warnButton, _criteria.ShowWarning);
            SetCountActive(_errorButton, _criteria.ShowError);
        }

        private static void SetCountActive(VisualElement btn, bool active)
        {
            if (btn != null) btn.style.opacity = active ? 1f : DebugxConsoleStyle.CountInactiveOpacity;
        }

        private void ApplyLanguage()
        {
            if (_clearButton == null) return; // not built yet. 界面还没建。
            _clearButton.text = EditorText.Clear;
            _clearDropdownButton.tooltip = EditorText.ClearOptions;
            _collapseToggle.text = EditorText.Collapse;
            _errorPauseToggle.text = EditorText.ErrorPause;
            _memberNameLabel.text = EditorText.Members;
            _editorPanelToggle.text = EditorText.EditorPanel;
            UpdateNetButtonText();
            BuildSearchMenu();
            UpdateSearchState();
            _shownDropped = -1; // re-localize. 重新本地化。
            UpdateDroppedLabel();
            UpdateNoResultsLabel();
            LocalizeFirstUse();

            ApplyToolbarLayout();

            // The view options and the language live in the Editor panel; re-localize it too when it's open. Deferred, as the
            // change can come from the language dropdown inside it. 视图选项与语言在 Editor 面板里；面板打开时一并重建。
            // 延迟执行，因为改动可能就来自面板里的语言下拉。
            if (_editorPanelVisible && _editorPanel != null)
                _editorPanel.schedule.Execute(RefreshEditorPanel);
        }

        // Fixed width per item (differs by language) + centered content, so all toolbar items align consistently.
        // 每个条目固定宽度（随语言不同）+ 内容居中，使工具栏所有条目对齐一致。
        private void ApplyToolbarLayout()
        {
            float clear = Wc(DebugxConsoleStyle.ClearWidth);
            float clearDropdown = DebugxConsoleStyle.ClearDropdownWidth;
            float collapse = Wc(DebugxConsoleStyle.CollapseWidth);
            float errorPause = Wc(DebugxConsoleStyle.ErrorPauseWidth);
            float runtime = Wc(DebugxConsoleStyle.EditorWidth);
            float members = Wc(DebugxConsoleStyle.MembersWidth);
            float net = Wc(DebugxConsoleStyle.NetWidth);
            float countMin = Wc(DebugxConsoleStyle.CountWidth);

            // Clear + divider + dropdown arrow styled together to match the native Clear dropdown.
            // Clear + 分隔线 + 下拉三角一起做成与原生 Clear 下拉一致的外观。
            StyleClearSplit(_clearButton, _clearDivider, _clearDropdownButton, clear, clearDropdown);
            StyleItem(_collapseToggle, collapse);
            StyleItem(_errorPauseToggle, errorPause);
            StyleItem(_editorPanelToggle, runtime);
            StyleMemberDropdown(_memberButton, _memberNameLabel, _memberCaretLabel, members);
            StyleItem(_netButton, net);

            // Count buttons: width grows with the number, but never below CountWidth.
            // 计数按钮：宽度随数字增长，但不小于 CountWidth。
            StyleCountItem(_logButton, countMin);
            StyleCountItem(_warnButton, countMin);
            StyleCountItem(_errorButton, countMin);

            // Search: fills the middle (flex-grow), shrinks to SearchMinWidth, then the responsive logic hides it.
            // 搜索栏：伸展填充中部（flex-grow），可收缩至 SearchMinWidth，再窄则由响应式逻辑隐藏。
            _searchField.style.flexGrow = 1;
            _searchField.style.flexShrink = 1;
            _searchField.style.flexBasis = DebugxConsoleStyle.SearchWidth;
            _searchField.style.minWidth = DebugxConsoleStyle.SearchMinWidth;
            _searchField.style.marginRight = DebugxConsoleStyle.SearchRightSpace;

            // Counts are NOT baked into _wBase: their auto width grows with the digit count, so they are reserved live
            // from resolvedStyle in UpdateResponsive (see CountsWidth). Baking a fixed estimate here let big numbers
            // overflow and clip the counts. 计数按钮不并入 _wBase：其自适应宽度随位数增长，改在 UpdateResponsive 里按
            // resolvedStyle 实时预留（见 CountsWidth）。此处若固定估算，大数字会溢出并裁掉计数。
            _wBase = clear + clearDropdown + collapse;
            _wSearch = DebugxConsoleStyle.SearchMinWidth + DebugxConsoleStyle.SearchRightSpace;
            _wFilters = members + net;
            _wEditorGroup = runtime + errorPause;

            UpdateResponsive();
        }

        private static float Wc(LangWidth w) => DebugxEditorLanguage.IsChinese ? w.Cn : w.En;

        // Fixed-width toolbar item with horizontally + vertically centered text.
        // 固定宽度的工具栏条目，文字水平 + 垂直居中。
        private static void StyleItem(VisualElement el, float width)
        {
            if (el == null) return;
            el.style.width = width;
            el.style.minWidth = width;
            el.style.maxWidth = width;
            el.style.flexShrink = 0;
            el.style.flexGrow = 0;
            el.style.paddingLeft = DebugxConsoleStyle.ItemPadding;
            el.style.paddingRight = DebugxConsoleStyle.ItemPadding;
            el.style.justifyContent = Justify.Center;
            el.style.alignItems = Align.Center;
            el.style.unityTextAlign = TextAnchor.MiddleCenter;
            CenterChildText(el);
            SetLeftDivider(el); // uniform left-side hairline divider (see SetLeftDivider for why left). 统一的左侧细线分隔（为何用左侧见 SetLeftDivider）。
        }

        // Count button: min width = CountWidth, actual width auto (content-driven); content centered.
        // 计数按钮：最小宽度 = CountWidth，实际宽度自适应（随内容）；内容居中。
        private static void StyleCountItem(VisualElement el, float minWidth)
        {
            if (el == null) return;
            el.style.minWidth = minWidth;
            el.style.width = StyleKeyword.Auto;
            el.style.maxWidth = StyleKeyword.None;
            el.style.flexShrink = 0;
            el.style.flexGrow = 0;
            el.style.paddingLeft = DebugxConsoleStyle.ItemPadding;
            el.style.paddingRight = DebugxConsoleStyle.ItemPadding;
            el.style.justifyContent = Justify.Center;
            el.style.alignItems = Align.Center;
            SetLeftDivider(el); // count buttons are right-aligned, so their hairline sits on the LEFT. 计数按钮右对齐，细线画在左侧。
        }

        // Force text children (labels) to center, overriding toolbar USS that left-aligns them.
        // 强制文字子元素（Label）居中，覆盖工具栏 USS 默认的左对齐。
        private static void CenterChildText(VisualElement el)
        {
            el.Query<TextElement>().ForEach(t =>
            {
                t.style.unityTextAlign = TextAnchor.MiddleCenter;
                t.style.flexGrow = 1;
            });
        }

        // Uniform toolbar separators: every item draws its divider as a single LEFT-side hairline of the same width +
        // color, and zeroes its other three borders. The LEFT side matters — Unity's native toolbar gives items a
        // margin-left of -1px so adjacent borders overlap/collapse; a RIGHT border gets covered by the next item and
        // vanishes, while a LEFT border moves WITH the item and stays visible. One border per seam also means two
        // borders can never stack into a thick line. The first item (Clear) and the caret clear their own left border
        // afterward — their seam is drawn by the custom child divider line instead.
        // 统一的工具栏分隔线：每个条目都把分隔线画成左侧一条同宽同色的细线，其余三边置零。用左侧很关键——Unity 原生工具栏给
        // 条目设了 -1px 的 margin-left 让相邻边框重叠折叠；右边框会被后一个条目盖住而消失，左边框则随条目移动、始终可见。
        // 每条接缝只有一条边框，也不会叠成粗线。第一个条目（Clear）与三角随后各自清掉左边框——它们之间改由自绘竖线分隔。
        private static void SetLeftDivider(VisualElement el)
        {
            if (el == null) return;
            el.style.borderTopWidth = 0;
            el.style.borderBottomWidth = 0;
            el.style.borderRightWidth = 0;
            el.style.borderLeftWidth = DebugxConsoleStyle.ToolbarDividerWidth;
            el.style.borderLeftColor = DebugxConsoleStyle.Separator;
        }

        // Style the Clear button + hairline divider + dropdown caret to read like the native console's Clear
        // dropdown: "Clear" and a "▼" caret each centered in their own zone, separated by a dark vertical
        // hairline. Behaviour is unchanged (main = clear, caret = menu).
        // 将 Clear 按钮 + 细分隔线 + 下拉三角做成原生 Console 的 Clear 下拉外观：“Clear” 与 “▼” 各自在自己
        // 的区域内居中，中间用一条深色竖直细线分隔。行为不变（主体=清空，三角=菜单）。
        private static void StyleClearSplit(ToolbarButton main, VisualElement divider, ToolbarButton arrow, float mainWidth, float arrowWidth)
        {
            if (main != null)
            {
                StyleItem(main, mainWidth);
                main.style.marginRight = 0;
                main.style.borderLeftWidth = 0;  // first toolbar item — no leading divider; Clear|caret is drawn by the divider child. 工具栏第一个条目——前面不画分隔线；Clear|三角 由 divider 子元素绘制。
                main.style.paddingRight = 0;      // so the divider child sits exactly on the right edge (boundary with the caret). 使分隔线子元素正好落在右边缘（与三角的交界）。
            }

            if (divider != null)
            {
                // Absolute child pinned to the right edge; top/bottom percent insets set its height proportion.
                // 绝对定位、贴右边缘；上下百分比内缩决定其高度占比。
                float inset = (100f - DebugxConsoleStyle.ClearDividerHeightPercent) / 2f;
                divider.style.position = Position.Absolute;
                divider.style.right = 0;
                divider.style.top = Length.Percent(inset);
                divider.style.bottom = Length.Percent(inset);
                divider.style.width = DebugxConsoleStyle.ToolbarDividerWidth;
                divider.style.backgroundColor = DebugxConsoleStyle.Separator;
            }

            if (arrow != null)
            {
                StyleItem(arrow, arrowWidth);
                arrow.style.marginLeft = 0;
                arrow.style.borderLeftWidth = 0;
                arrow.style.fontSize = DebugxConsoleStyle.CaretFontSize;
            }
        }

        // Style the Members dropdown: a name label + an independently-sized caret ("▼"), centered as one group.
        // The caret shares CaretFontSize with the Clear caret so both triangles match in size.
        // 设置 Members 下拉：文字标签 + 可独立设定大小的三角（“▼”），作为一个整体居中。三角与 Clear 的三角
        // 共用 CaretFontSize，使两个三角大小一致。
        private static void StyleMemberDropdown(ToolbarButton button, Label name, Label caret, float width)
        {
            if (button != null)
            {
                button.style.width = width;
                button.style.minWidth = width;
                button.style.maxWidth = width;
                button.style.flexShrink = 0;
                button.style.flexGrow = 0;
                button.style.paddingLeft = DebugxConsoleStyle.ItemPadding;
                button.style.paddingRight = DebugxConsoleStyle.ItemPadding;
                button.style.flexDirection = FlexDirection.Row;
                button.style.alignItems = Align.Center;
                button.style.justifyContent = Justify.Center;
                SetLeftDivider(button); // uniform left-side hairline divider. 统一的左侧细线分隔。
            }

            if (name != null)
            {
                name.style.flexGrow = 0;
                name.style.flexShrink = 0;
                name.style.unityTextAlign = TextAnchor.MiddleCenter;
            }

            if (caret != null)
            {
                caret.style.flexGrow = 0;
                caret.style.flexShrink = 0;
                caret.style.marginLeft = 3;
                caret.style.fontSize = DebugxConsoleStyle.CaretFontSize;
                caret.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
        }

        // Progressively hide optional groups when the toolbar is too narrow:
        // search -> (Members + Net) -> (Editor + Error Pause).
        // 工具栏过窄时依次隐藏可选分组：搜索栏 -> (成员 + 网络标签) -> (编辑器 + 错误暂停)。
        private void UpdateResponsive()
        {
            if (_toolbar == null) return;
            float avail = _toolbar.contentRect.width - DebugxConsoleStyle.ResponsiveBuffer; // buffer for item margins. 预留条目间距余量。
            if (avail <= 1f || float.IsNaN(avail)) return;

            // Reserve the counts' ACTUAL current width (they grow with their digit count and must stay visible), so the
            // groups below hide early enough that the counts never overflow the right edge and get clipped.
            // 预留计数按钮的实际当前宽度（随位数增长，且必须常驻），使下方分组足够早地隐藏，让计数永不溢出右边缘被裁切。
            float baseW = _wBase + CountsWidth();

            // Fixed groups (left + right) hide only when they overflow; the flex-grow middle container keeps the right
            // group right-aligned (blank gap in the middle when the search is hidden). Hide order: filters, then runtime.
            // 固定分组（左 + 右）仅在溢出时隐藏；flex-grow 中部容器让右侧分组保持靠右（搜索隐藏时中间留白）。隐藏顺序：过滤组，再运行时组。
            bool showFilters = baseW + _wFilters + _wEditorGroup <= avail;
            bool showEditorPanel = showFilters || baseW + _wEditorGroup <= avail;

            float fixedVisible = baseW
                + (showFilters ? _wFilters : 0f)
                + (showEditorPanel ? _wEditorGroup : 0f);

            // Search shows only if the leftover middle can hold it at its minimum width.
            // 仅当中部剩余空间能容纳搜索栏最小宽度时才显示搜索栏。
            bool showSearch = avail - fixedVisible >= _wSearch;

            SetVisible(_searchField, showSearch);
            // The search area's left divider only makes sense while the search is visible. 搜索区左侧分隔线仅在搜索可见时显示。
            _searchContainer.style.borderLeftWidth = showSearch ? DebugxConsoleStyle.ToolbarDividerWidth : 0f;
            SetVisible(_memberButton, showFilters);
            SetVisible(_netButton, showFilters);
            SetVisible(_editorPanelToggle, showEditorPanel);
            SetVisible(_errorPauseToggle, showEditorPanel);
        }

        // Sum of the three count buttons' resolved (laid-out) widths — their real footprint including the current digit
        // count. resolvedStyle keeps the full width even while an overflowing button is visually clipped, so this stays
        // accurate and lets UpdateResponsive keep them on-screen. Falls back to CountWidth per button before first layout.
        // 三个计数按钮已解析（布局后）宽度之和——含当前位数的真实占位。即便按钮溢出被裁，resolvedStyle 仍保留完整宽度，故此值
        // 始终准确，让 UpdateResponsive 得以把它们留在屏幕内。首次布局前每个按钮回退到 CountWidth。
        private float CountsWidth()
        {
            float min = Wc(DebugxConsoleStyle.CountWidth);
            return CountWidth(_logButton, min) + CountWidth(_warnButton, min) + CountWidth(_errorButton, min);
        }

        private static float CountWidth(VisualElement btn, float min)
        {
            if (btn == null) return min;
            float w = btn.resolvedStyle.width;
            return w > 1f && !float.IsNaN(w) ? w : min; // before layout resolves, width is 0/NaN — use the minimum. 布局解析前宽度为 0/NaN——用最小值。
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el != null) el.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void HideListEmptyLabel()
        {
            if (_listView == null) return;
            VisualElement empty = _listView.Q(className: "unity-collection-view__empty-label")
                                  ?? _listView.Q(className: "unity-list-view__empty-label");
            if (empty != null) empty.style.display = DisplayStyle.None;
        }

        // The centered "No results" overlay, shown when an active search matches nothing (see ConsoleListUtil.NoResultsText).
        // 居中的 “No results” 提示，搜索有内容却无匹配时显示（见 ConsoleListUtil.NoResultsText）。
        private void UpdateNoResultsLabel()
        {
            if (_noResultsLabel == null) return;
            string hint = ConsoleListUtil.NoResultsText(_rows.Count, _criteria.Search);
            _noResultsLabel.text = hint != null ? EditorText.NoMatchingLogs : string.Empty;
            _noResultsLabel.style.display = hint != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------- Events ----------

        private void OnClearClicked() => ClearConsole();

        // Clear the buffer + selection + detail, then refresh. Safe to call from Clear / play-mode / recompile / build.
        // 清空缓冲 + 选中 + 详情并刷新。可安全用于 清空 / 进入Play / 重编译 / 构建。
        internal void ClearConsole()
        {
            if (_store == null) return;
            _store.Clear();
            _droppedBaseline = _store.Buffer.DroppedCount + _store.DroppedByBackpressure;
            _droppedNewBaseline = _store.DroppedByBackpressure;
            bool nativeCleared = NativeConsoleRedirect.ClearNativeIfEnabled(); // also resets the editor status-bar message. 同时重置编辑器状态栏文字。
            ResetNativeMirrorCursor();    // after the native clear above, so its remaining rows aren't mirrored again. 在上面的原生清空之后，使其剩余行不被再次镜像。
            // After the cursor reset, which notices a native clear made elsewhere. 在游标重置之后：它能察觉别处做的原生清空。
            ResetCompileMirrorTracking(nativeCleared); // puts back the compile messages still in the console. 放回仍在控制台里的编译消息。
            _selectedIndex = -1;
            _listView?.ClearSelection();
            if (_detailImgui != null) UpdateDetail(null);
            _stickToBottom = true; // a just-cleared (empty) list should resume tail-following newest logs. 刚清空的（空）列表应恢复尾随最新日志。
            if (_listView != null) ForceRefresh();
        }

        private void OnSelectionChanged(IEnumerable<object> _)
        {
            _selectedIndex = _listView.selectedIndex;
            TintRowIcons();
            if (_selectedIndex >= 0 && _selectedIndex < _rows.Count)
                UpdateDetail(_rows[_selectedIndex].Entry);
            else
                UpdateDetail(null);
        }

        // Highlight the clicked log's context object in the Hierarchy / Project window: on every plain left click, also on the
        // row already selected, like the native Console. Not on selection changes: highlighting clears the search in those
        // windows, so moving with the arrow keys would wipe it at every row.
        // 在 Hierarchy / Project 窗口高亮所点日志的 context 物体：每次普通左键单击都高亮，点已选中的行也一样，与原生 Console 一致。
        // 选中变化时不高亮：高亮会清掉那两个窗口里的搜索，用方向键移动时每一行都会清一次。
        private void OnRowPointerDown(PointerDownEvent evt, VisualElement row)
        {
            if (evt.button != 0 || evt.clickCount != 1 || evt.ctrlKey || evt.commandKey || evt.shiftKey) return;
            int index = row.userData is int i ? i : -1;
            if (index < 0 || index >= _rows.Count) return;
            long id = FindContextId(_rows[index].Entry);
            if (id == 0) return;

            // Look the object up first instead of passing the id on: PingObject(id) clears the search even when the object is
            // gone; a null object does nothing. The inverse of DebugxLogCollector.IdOf.
            // 先按 ID 找到物体，而不是直接传 ID：物体已经不在时，PingObject(id) 仍会清掉搜索；传空物体则什么都不做。与 DebugxLogCollector.IdOf 互逆。
#if UNITY_6000_4_OR_NEWER
            Object context = EditorUtility.EntityIdToObject(EntityId.FromULong((ulong)id));
#elif UNITY_6000_3_OR_NEWER // InstanceIDToObject is obsolete. InstanceIDToObject 已过时。
            Object context = EditorUtility.EntityIdToObject((int)id);
#else
            Object context = EditorUtility.InstanceIDToObject((int)id);
#endif
            EditorGUIUtility.PingObject(context);
        }

        private void OnItemsChosen(IEnumerable<object> _)
        {
            if (_selectedIndex < 0 || _selectedIndex >= _rows.Count) return;
            DebugxLogEntry e = _rows[_selectedIndex].Entry;
            List<StackFrameInfo> frames = StackTraceParser.Parse(e.StackTrace);
            if (StackTraceParser.TryGetNavigationTarget(frames, out StackFrameInfo target))
                OpenSource(target.FilePath, target.Line);
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            // Clear when LEAVING edit mode (like the native Console), not on EnteredPlayMode: that fires after Awake/OnEnable,
            // so clearing there wiped the play session's startup logs (and, via LogEntries.Clear, the status bar's).
            // 在“离开编辑模式”时清空（与原生 Console 一致），而非 EnteredPlayMode：后者在 Awake/OnEnable 之后才触发，
            // 在那里清空会抹掉本次 Play 的启动日志（且经 LogEntries.Clear 连带抹掉状态栏的）。
            if (state == PlayModeStateChange.ExitingEditMode && _clearOnPlay)
                ClearConsole();

            // Runtime source switches are only usable in Play mode; refresh their enabled state.
            // 运行时源头开关仅在 Play 模式可用；刷新其可用状态。
            if (_editorPanelVisible) RefreshEditorPanel();
        }

        private void OnCompilationStarted(object context)
        {
            if (_clearOnRecompile) ClearConsole();
        }

        // Called by the build pre-process hook (see DebugxConsoleBuildClearer).
        // 由构建预处理钩子调用（见 DebugxConsoleBuildClearer）。
        internal void ClearForBuildIfEnabled()
        {
            if (_clearOnBuild) ClearConsole();
        }

        // ---------- Helpers ----------

        private Texture IconFor(LogType type)
        {
            switch (LogStatistics.SeverityOf(type))
            {
                case LogSeverity.Warning: return _iconWarn;
                case LogSeverity.Error: return _iconError;
                default: return _iconLog;
            }
        }

        // A selected row's background is dark enough for the icon's own colour. 选中行的底色够深，图标用原色。
        private void TintRowIcon(Image icon)
        {
            bool dim = _logIconTint != Color.white && icon.image == _iconLog // first: a large selection is slow to search. 先判断：选中很多行时查找慢。
                && !(icon.parent.userData is int i && _listView.selectedIndices.Contains(i));
            icon.tintColor = dim ? _logIconTint : Color.white;
        }

        private void TintRowIcons() => _listView.Query<Image>("icon").ForEach(TintRowIcon);

        // Load a severity icon from the plugin Resources, falling back to a built-in editor console icon when absent.
        // 从插件 Resources 加载严重级别图标，缺失时回退到内置编辑器控制台图标。
        private static Texture LoadSeverityIcon(string resourceName, string builtinName)
        {
            Texture t = Resources.Load<Texture2D>(resourceName);
            return t != null ? t : EditorGUIUtility.IconContent(builtinName).image;
        }

        private static void OpenSource(string filePath, int line)
        {
            if (string.IsNullOrEmpty(filePath)) return;

            if (filePath.StartsWith("Assets/") || filePath.StartsWith("Assets\\"))
            {
                Object obj = AssetDatabase.LoadAssetAtPath<Object>(filePath.Replace('\\', '/'));
                if (obj != null)
                {
                    AssetDatabase.OpenAsset(obj, line);
                    return;
                }
            }

            try
            {
                UnityEditorInternal.InternalEditorUtility.OpenFileAtLineExternal(Path.GetFullPath(filePath), line);
            }
            catch
            {
                // No editor available for this path; ignore. 该路径无可用编辑器；忽略。
            }
        }

        // ---------- Prefs ----------

        private bool CollapseFromPrefs() => EditorPrefs.GetBool(PrefPrefix + "Collapse", false);

        private void LoadPrefs()
        {
            _criteria.ShowLog = EditorPrefs.GetBool(PrefPrefix + "ShowLog", true);
            _criteria.ShowWarning = EditorPrefs.GetBool(PrefPrefix + "ShowWarning", true);
            _criteria.ShowError = EditorPrefs.GetBool(PrefPrefix + "ShowError", true);
            _criteria.OnlyDebugx = EditorPrefs.GetBool(PrefPrefix + "OnlyDebugx", false);
            _criteria.NetTagMode = (NetTagFilterMode)EditorPrefs.GetInt(PrefPrefix + "NetTagMode", (int)NetTagFilterMode.All);
            _criteria.Search.UseRegex = EditorPrefs.GetBool(PrefPrefix + "SearchRegex", false);
            _criteria.Search.CaseSensitive = EditorPrefs.GetBool(PrefPrefix + "SearchMatchCase", false);
            _criteria.Search.SearchStackTrace = EditorPrefs.GetBool(PrefPrefix + "SearchStack", false);
            _clearOnPlay = EditorPrefs.GetBool(PrefPrefix + "ClearOnPlay", true);
            _clearOnRecompile = EditorPrefs.GetBool(PrefPrefix + "ClearOnRecompile", true);
            _clearOnBuild = EditorPrefs.GetBool(PrefPrefix + "ClearOnBuild", true);
            // Older versions kept Error Pause as this window's own setting; carry an enabled one over to the native flag, once
            // per project: the old key is shared by every project on this machine, and one still on an older version keeps
            // writing it, so it is left alone and only a per-project marker says the move was done.
            // 旧版本把 Error Pause 存为本窗口自己的设置；若曾开启，按项目一次性迁移到原生标志：旧键由本机所有项目共用，仍用旧版本的项目
            // 会一直写它，故旧键不动，只用按项目区分的标记记下已迁移。
            string errorPauseMoved = PrefPrefix + "ErrorPauseMoved";
            if (DebugxStaticData.PrefsGetInt(errorPauseMoved, 0) == 0)
            {
                if (EditorPrefs.GetBool(PrefPrefix + "ErrorPause", false)) NativeConsoleRedirect.ErrorPause = true;
                DebugxStaticData.PrefsSetInt(errorPauseMoved, 1);
            }
            // Default to the field initializers (set in the ViewOptions partial) so changing those changes first-run defaults.
            // 默认取字段初始值（在 ViewOptions partial 里设定），改字段即改首次运行默认值。
            _showTimestamp = EditorPrefs.GetBool(PrefPrefix + "ShowTimestamp", _showTimestamp);
            _stackScriptOnly = EditorPrefs.GetBool(PrefPrefix + "StackScriptOnly", _stackScriptOnly);
            _showFrame = EditorPrefs.GetBool(PrefPrefix + "ShowFrame", false);
            _rowLines = Mathf.Clamp(EditorPrefs.GetInt(PrefPrefix + "RowLines", 1), 1, DebugxConsoleStyle.ListMaxLines);
            _store.CollapseMode = CollapseFromPrefs() ? LogCollapser.Mode.ByMemberAndMessage : LogCollapser.Mode.Off;
        }

        private void SavePrefs()
        {
            EditorPrefs.SetBool(PrefPrefix + "ShowLog", _criteria.ShowLog);
            EditorPrefs.SetBool(PrefPrefix + "ShowWarning", _criteria.ShowWarning);
            EditorPrefs.SetBool(PrefPrefix + "ShowError", _criteria.ShowError);
            EditorPrefs.SetBool(PrefPrefix + "OnlyDebugx", _criteria.OnlyDebugx);
            EditorPrefs.SetInt(PrefPrefix + "NetTagMode", (int)_criteria.NetTagMode);
            EditorPrefs.SetBool(PrefPrefix + "SearchRegex", _criteria.Search.UseRegex);
            EditorPrefs.SetBool(PrefPrefix + "SearchMatchCase", _criteria.Search.CaseSensitive);
            EditorPrefs.SetBool(PrefPrefix + "SearchStack", _criteria.Search.SearchStackTrace);
            EditorPrefs.SetBool(PrefPrefix + "ClearOnPlay", _clearOnPlay);
            EditorPrefs.SetBool(PrefPrefix + "ClearOnRecompile", _clearOnRecompile);
            EditorPrefs.SetBool(PrefPrefix + "ClearOnBuild", _clearOnBuild);
            EditorPrefs.SetBool(PrefPrefix + "ShowTimestamp", _showTimestamp);
            EditorPrefs.SetBool(PrefPrefix + "StackScriptOnly", _stackScriptOnly);
            EditorPrefs.SetBool(PrefPrefix + "ShowFrame", _showFrame);
            EditorPrefs.SetInt(PrefPrefix + "RowLines", _rowLines);
            if (_store != null)
                EditorPrefs.SetBool(PrefPrefix + "Collapse", _store.CollapseMode != LogCollapser.Mode.Off);
        }
    }
}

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

        // Logs kept by default; the oldest are dropped beyond this (per-user, gear menu > Logs to keep).
        // 默认保留的日志条数；超出后丢弃最旧的（按用户设置，齿轮菜单 > 最多保留）。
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
            window.minSize = DebugxConsoleStyle.MinWindowSize;
        }

        // Reuses Unity's native Console tab icon so the window reads as a console at a glance, in the variant for the skin: a window keeps
        // its title across a skin change. Not by IconContent, which gives the first one it loaded until the scripts reload.
        // 复用原生 Console 的标签页图标，让窗口一眼可辨为控制台，并取当前皮肤的那一张：换皮肤后窗口仍带着原来的标题。不用 IconContent：
        // 脚本重载之前，它一直给最先载入的那张。
        private void UpdateTitle() =>
            titleContent = new GUIContent("Debugx Console", EditorGUIUtility.FindTexture("UnityEditor.ConsoleWindow"));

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
        private GUIStyle _detailStyle;                     // lazily built "CN Message" (or fallback) clone. 惰性构建的 "CN Message"（或回退）克隆样式。
        private bool _detailStyleIsProSkin;                // editor skin the style was built under; rebuild when it flips (skin switch doesn't reload the domain). 构建样式时的编辑器皮肤；翻转时重建（切换皮肤不重载脚本域）。
        private ScrollView _listScroll;      // the ListView's internal scroll view, for tail (stick-to-bottom) detection. ListView 内部滚动视图，用于 tail(贴底)检测。
        [NonSerialized] private float _lastScrollValue; // the list is built anew after a reload. 重载后列表是重建的。
        private bool _stickToBottom = true;  // auto-scroll to newest only while the list is at the bottom. 仅当列表贴底时自动滚到最新。

        private SearchError _shownSearchError; // the filter's state the search box was last updated for. 搜索框上次更新时过滤器的状态。
        private Label _droppedLabel; // "N logs dropped" above the list, hidden while N is 0. 列表上方的“已丢弃 N 条”，N 为 0 时隐藏。
        private long _droppedBaseline; // the store's drop counters at the last Clear. 上次清空时 store 的丢弃计数。
        private long _droppedNewBaseline; // the part of it for logs dropped on arrival. 其中“新来就丢掉”的那部分。
        private long _shownDropped;
        private long Dropped => _store.Buffer.DroppedCount + _store.DroppedByBackpressure - _droppedBaseline;
        private bool _rowsProSkin; // the skin the rows were bound with. 绑定各行时的皮肤。
        // Centered "No results for …" overlay shown over the list when an active search matches nothing.
        // 搜索有内容但无匹配时，覆盖在列表上居中显示的 “No results for …” 提示。
        private Label _noResultsLabel;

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
        // The plugin's info icon is near white, invisible on the light skin; Unity's own fallback has its light variant.
        // 插件的信息图标接近白色，浅色皮肤下看不见；Unity 自带的回退图标本身有浅色版。
        private Color LogIconTint => _iconLog != null && _iconLog.name == "icon_info" ? DebugxConsoleStyle.LogIconTint : Color.white;

        private const float DetailMinHeight = 30f; // smallest the user can drag it to. 能拖到的最小高度。
        private float _detailHeight; // what the user dragged to, not what the window currently allows. 用户拖的值，不是窗口当前放得下的值。

        private void OnEnable()
        {
            UpdateTitle();
            _store = new DebugxLogStore(BufferCapacityPref);
            // Unity carries private fields across a domain reload. The new store counts from 0, and nothing is selected in it.
            // 域重载会保留私有字段。新 store 从 0 计数，且没有选中项。
            _droppedBaseline = 0;
            _droppedNewBaseline = 0;
            _memberRulesStale = true;
            _popup = null; // does not outlive a reload. 重载后弹窗已经不在。
            minSize = DebugxConsoleStyle.MinWindowSize; // also for a window that comes back with a saved layout. 随布局恢复的窗口也要。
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
        private void OnFocus()
        {
            _errorPauseToggle?.SetValueWithoutNotify(NativeConsoleRedirect.ErrorPause);
            UpdateGear();
        }

        // Unity takes the focus from a control that gets hidden, such as a notice's button by its own click. Without a focused element
        // the window gets no key events, so the list takes over. When the whole window loses the focus, Unity puts it back itself.
        // 控件被隐藏时 Unity 会收走它的焦点，例如点了提示条上的按钮、提示条随之消失。没有元素得到焦点时窗口收不到按键，所以交给列表。
        // 整个窗口失去焦点时不用管，Unity 会自己放回原处。
        private void OnFocusOut(FocusOutEvent evt)
        {
            if (evt.relatedTarget != null) return;
            for (var el = evt.target as VisualElement; el != null; el = el.hierarchy.parent)
            {
                if (el.resolvedStyle.display != DisplayStyle.None) continue;
                rootVisualElement.schedule.Execute(() =>
                {
                    if (rootVisualElement.panel?.focusController.focusedElement == null) _listView.Focus();
                });
                return;
            }
        }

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

            VisualElement root = rootVisualElement;
            root.focusable = true; // a click beside the controls keeps the keys coming. 点在控件以外时，按键仍送到这里。
            root.RegisterCallback<KeyDownEvent>(OnWindowKeyDown, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusOutEvent>(OnFocusOut);
            root.RegisterCallback<ValidateCommandEvent>(OnFindCommand, TrickleDown.TrickleDown);
            root.RegisterCallback<ExecuteCommandEvent>(OnFindCommand, TrickleDown.TrickleDown);
            root.Add(BuildToolbar());
            root.Add(BuildDefineNotice());
            BuildNotices(root);

            var body = new VisualElement { name = "body" };
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.flexBasis = 0;
            body.Add(BuildListPane());

            // The list takes what the detail pane leaves. When that would squeeze the list below its minimum, flexbox shrinks
            // the pane for as long as it has to, and gives its height back afterwards.
            // 列表占详情面板剩下的部分。当列表会被挤到最小高度以下时，flexbox 只在必要期间压缩面板，之后自动恢复高度。
            var detailPane = new VisualElement { name = "detail-pane" };
            detailPane.style.height = _detailHeight;
            detailPane.style.flexShrink = 1;
            detailPane.style.minHeight = 0;
            // The visible divider is the pane's top border. 可见分隔线就是面板的上边框。
            detailPane.style.borderTopWidth = DebugxConsoleStyle.DetailDividerThickness;
            detailPane.style.borderTopColor = DebugxConsoleStyle.Separator;
            detailPane.Add(BuildDetailHeader());
            detailPane.Add(BuildDetailPane());
            detailPane.Add(BuildDetailHint());
            detailPane.Add(BuildDetailGrip(body, detailPane));
            body.Add(detailPane);
            root.Add(body);

            UpdateDetailHeader();
            ApplyLanguage();
            ApplyCriteriaToStore();
            ForceRefresh();
            _listView.Focus(); // keys go to the list until a control is clicked. 点控件之前，按键送到列表。
        }

        // ---------- Toolbar parts (the toolbar itself is in the Toolbar partial) 工具栏部件（工具栏本身在 Toolbar partial）----------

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
            btn.RegisterCallback<ClickEvent>(_ =>
            {
                onClick();
                UpdateCountButtonStates();
                OnCriteriaChanged();
            });
            StyleButton(btn);
            btn.style.justifyContent = Justify.Center;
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
            wrapper.style.flexShrink = 1;
            wrapper.style.flexBasis = 0;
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
            wrapper.Add(BuildNewLogsButton());

            return wrapper;
        }

        private VisualElement MakeRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = RowPadding;
            row.style.paddingRight = RowPadding;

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

            // Laid over the text, which leaves room for them: one IMGUIContainer a row is enough that way.
            // 盖在文字上，文字给它们留出位置：这样每行一个 IMGUIContainer 就够了。
            var tags = new LogTags(this, () => row.userData is int i && i < _rows.Count ? _rows[i].Entry : null);
            tags.style.position = Position.Absolute;
            tags.style.top = Mathf.Floor((DebugxConsoleStyle.ListItemHeight - TagHeight) / 2f);
            tags.RegisterCallback<GeometryChangedEvent>(_ => text.MarkDirtyRepaint());

            Label inStack = MakeTag("in-stack");
            inStack.pickingMode = PickingMode.Ignore;
            inStack.style.marginLeft = TagPadding;
            inStack.style.marginRight = 0;

            var badge = new Label { name = "badge" };
            badge.style.flexShrink = 0;
            badge.style.minWidth = 22;
            badge.style.marginLeft = TagPadding;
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

            rowText.Icon = icon;
            rowText.Tags = tags;
            rowText.InStack = inStack;
            rowText.Badge = badge;
            row.Add(icon);
            row.Add(text); // TextIndex
            row.Add(inStack);
            row.Add(badge);
            row.Add(tags);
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

            RowText rt = TextOf(element);
            // Skipped while nothing it shows changed: every refresh binds the rows in view again.
            // 显示的内容没有变化时跳过：每次刷新都会重新绑定看得见的行。
            var bound = (e, row.Count, _store.Filter.SearchId, (_rowLines, _memberTags, _showTimestamp, _showFrame, _frameColumn,
                EditorGUIUtility.isProSkin, DebugxEditorLanguage.IsChinese));
            if (rt.Bound.Equals(bound))
            {
                StyleRow(element);
                return;
            }
            rt.Bound = bound;
            rt.Icon.image = IconFor(e.LogType);
            rt.Time = _showTimestamp ? TimestampText(e) : null;
            rt.Frame = _showFrame ? FrameText(e) : null;
            rt.TextLeft = (_showTimestamp ? DebugxConsoleStyle.TimestampWidth : 0f)
                + (_showFrame ? rt.FrameWidth = FrameColumnFor(rt.Frame) : 0f);
            rt.Lines = _rowLines;
            rt.Rich = LineText(ConsoleTextUtil.ShownText(e, _memberTags, _showTimestamp, EditorGUIUtility.isProSkin,
                ConsoleTextUtil.RowTextMaxLength * _rowLines), _rowLines);
            rt.RichSelected = null;
            // Search matches get a blue background drawn behind them (list rows only; IMGUI can't render <mark>).
            // 搜索命中处在其后绘制蓝色底（仅列表行；IMGUI 不支持 <mark>）。
            rt.Visible = ConsoleListUtil.FindHits(rt.Rich, _store.Filter, rt.Hits, rt.HitLengths, rt.RichIndex);
            SplitHits(rt.Visible, rt.Hits, rt.HitLengths, rt.Segments);
            rt.Widths.Clear(); // new text / hits: measure again on the next repaint. 新文本/命中：下次重绘时重新测量。
            element[TextIndex].MarkDirtyRepaint(); // IMGUIContainer only redraws when marked dirty. IMGUIContainer 仅在标脏后重绘。

            bool foundInTag = FoundInTag(e, rt);
            rt.HasTags = BindTags(rt.Tags, e, foundInTag);
            rt.Tags.style.left = RowPadding + DebugxConsoleStyle.RowIconSize + DebugxConsoleStyle.RowIconMarginRight + rt.TextLeft;

            bool onlyInStack = rt.Visible == null && !foundInTag && _store.Filter.FoundOnlyInStack(e);
            if (onlyInStack) rt.InStack.text = EditorText.InStack;
            SetVisible(rt.InStack, onlyInStack);

            if (row.Count > 1) rt.Badge.text = ConsoleListUtil.CountText(row.Count);
            SetVisible(rt.Badge, row.Count > 1);
            StyleRow(element);
        }

        /// <summary>
        /// Per-row text bound by BindRow and drawn by DrawRowText, and the row's other parts: looking them up by name would take
        /// most of the time of a bind.
        /// 由 BindRow 绑定、DrawRowText 绘制的行文本数据，以及行的其他部件：按名字查找会占去绑定的大部分时间。
        /// </summary>
        private sealed class RowText
        {
            public Image Icon;
            public LogTags Tags;
            public Label InStack, Badge;
            /// <summary>What the row was last bound to: the entry, its count, the search and the view options. 该行上次绑定的内容：条目、条数、搜索与显示选项。</summary>
            public (DebugxLogEntry, int, int, (int, bool, bool, bool, float, bool, bool)) Bound;
            /// <summary>Whether <see cref="Tags"/> shows any. <see cref="Tags"/> 里有没有显示标签。</summary>
            public bool HasTags;
            /// <summary>What the row was last styled for; null = not yet. 该行上次按什么设的样式；null = 还没设过。</summary>
            public (bool Selected, bool ProSkin)? Styled;
            /// <summary>Timestamp text; null = column hidden. 时间戳文本；null = 隐藏该列。</summary>
            public string Time;
            /// <summary>Frame number text; null = column hidden. 帧号文本；null = 隐藏该列。</summary>
            public string Frame;
            /// <summary>Width of that column. 该列的宽度。</summary>
            public float FrameWidth;
            /// <summary>Width of the two columns together. 两列合计的宽度。</summary>
            public float TextLeft;
            /// <summary>Whether the row is selected. 该行是否选中。</summary>
            public bool Selected;
            /// <summary>Lines a row shows. 每行显示的行数。</summary>
            public int Lines;
            /// <summary>Rich message, its line breaks kept when <see cref="Lines"/> is more than one. 富文本消息，<see cref="Lines"/> 大于 1 时保留换行。</summary>
            public string Rich;
            /// <summary><see cref="Rich"/> without its colours, for a selected row; made when first drawn. 去掉颜色的 <see cref="Rich"/>，选中时用；首次绘制时生成。</summary>
            public string RichSelected;
            /// <summary>Tag-stripped message, set only when there are search hits. 去标签后的消息，仅在有搜索命中时设置。</summary>
            public string Visible;
            /// <summary>Search hit starts in <see cref="Visible"/>. 搜索命中在 <see cref="Visible"/> 中的起点。</summary>
            public readonly List<int> Hits = new List<int>();
            /// <summary>Length of each hit. 每个命中的长度。</summary>
            public readonly List<int> HitLengths = new List<int>();
            /// <summary>Index in <see cref="Rich"/> of each character of <see cref="Visible"/>. <see cref="Visible"/> 每个字符在 <see cref="Rich"/> 中的下标。</summary>
            public readonly List<int> RichIndex = new List<int>();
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
        private static GUIStyle s_selectedRowStyle, s_selectedRowLinesStyle, s_selectedRowTimeStyle;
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
                s_rowMeasureStyle = new GUIStyle(s_rowStyle) { padding = new RectOffset() };
                s_rowTimeStyle = Colored(s_rowStyle, DebugxConsoleStyle.SecondaryText);
                s_selectedRowStyle = Colored(s_rowStyle, Color.white);
                s_selectedRowLinesStyle = Colored(s_rowLinesStyle, Color.white);
                s_selectedRowTimeStyle = Colored(s_rowStyle, DebugxConsoleStyle.SelectedSecondaryText);
                s_rowLineHeight = s_rowMeasureStyle.CalcHeight(new GUIContent("A\nA"), 100f)
                    - s_rowMeasureStyle.CalcHeight(new GUIContent("A"), 100f);
                ColorUtility.TryParseHtmlString("#" + ConsoleListUtil.SearchHighlightHex, out s_rowHighlightColor);
            }

            Rect r = container.contentRect;
            // The columns stay level with the first line. 各列与首行对齐。
            float firstLineHeight = rt.Lines > 1 ? DebugxConsoleStyle.ListItemHeight : r.height;
            GUIStyle columnStyle = rt.Selected ? s_selectedRowTimeStyle : s_rowTimeStyle;
            if (rt.Time != null) GUI.Label(new Rect(r.x, r.y, DebugxConsoleStyle.TimestampWidth, firstLineHeight), rt.Time, columnStyle);
            if (rt.Frame != null)
                GUI.Label(new Rect(r.x + rt.TextLeft - rt.FrameWidth, r.y, rt.FrameWidth, firstLineHeight), rt.Frame, columnStyle);
            r.xMin += rt.TextLeft + (rt.HasTags ? rt.Tags.layout.width : 0f);
            float textTop = rt.Lines > 1
                ? r.y + Mathf.Floor((DebugxConsoleStyle.ListItemHeight - s_rowLineHeight) / 2f) : r.y;

            if (rt.Visible != null)
            {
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
                        rt.Widths[i] = w = new Vector2(MeasureRowText(rt, lineStart, start), MeasureRowText(rt, lineStart, end));
                    float x0 = textX + w.x;
                    if (x0 >= textRight) { fullLine = line; continue; }
                    float x1 = Mathf.Min(textX + w.y, textRight);
                    Rect box = rt.Lines > 1
                        ? new Rect(x0, textTop + line * s_rowLineHeight, x1 - x0, s_rowLineHeight)
                        : new Rect(x0, r.y + 2, x1 - x0, r.height - 4);
                    EditorGUI.DrawRect(box, s_rowHighlightColor);
                }
            }

            string rich = rt.Selected ? rt.RichSelected ?? (rt.RichSelected = s_colorTags.Replace(rt.Rich, string.Empty)) : rt.Rich;
            if (rt.Lines > 1)
                GUI.Label(new Rect(r.x, textTop, r.width, r.yMax - textTop), rich, rt.Selected ? s_selectedRowLinesStyle : s_rowLinesStyle);
            else GUI.Label(r, rich, rt.Selected ? s_selectedRowStyle : s_rowStyle);
        }

        private static GUIStyle Colored(GUIStyle style, Color color)
        {
            var colored = new GUIStyle(style);
            colored.normal.textColor = colored.hover.textColor = color;
            return colored;
        }

        private static readonly GUIContent s_measureContent = new GUIContent();

        // Width of the visible characters start..end. 可见字符 start..end 的宽度。
        private static float MeasureRowText(RowText rt, int start, int end)
        {
            if (end <= start) return 0f;
            s_measureContent.text = RichPart(rt.Rich, rt.RichIndex[start], rt.RichIndex[end]);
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
            _detailImgui.style.minHeight = 0; // allow shrinking inside the pane. 允许在面板内收缩。
            _detailImgui.style.flexBasis = 0;
            return _detailImgui;
        }

        // The strip along the top of the detail pane that drags the divider. 详情面板顶部用来拖分隔线的窄条。
        private VisualElement BuildDetailGrip(VisualElement body, VisualElement pane)
        {
            var grip = new VisualElement { name = "detail-grip" };
            grip.style.position = Position.Absolute;
            grip.style.left = 0;
            grip.style.right = 0;
            grip.style.top = 0;
            grip.style.height = DebugxConsoleStyle.DetailDividerGrabSize;
            // Only for the resize cursor, which UI Toolkit can't set from code. 只为了光标形状：UI Toolkit 在代码里设不了。
            var cursor = new IMGUIContainer(() => EditorGUIUtility.AddCursorRect(
                new Rect(0f, 0f, grip.layout.width, grip.layout.height), MouseCursor.ResizeVertical))
                { pickingMode = PickingMode.Ignore };
            cursor.style.flexGrow = 1;
            grip.Add(cursor);

            float startY = 0f, startHeight = 0f;
            grip.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                startY = evt.position.y;
                startHeight = pane.layout.height;
                grip.CapturePointer(evt.pointerId);
                evt.StopPropagation();
            });
            grip.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!grip.HasPointerCapture(evt.pointerId) || Mathf.Approximately(evt.position.y, startY)) return;
                float max = Mathf.Max(DetailMinHeight, body.layout.height - DebugxConsoleStyle.ListMinHeight);
                _detailHeight = Mathf.Clamp(startHeight + startY - evt.position.y, DetailMinHeight, max);
                pane.style.height = _detailHeight;
            });
            grip.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!grip.HasPointerCapture(evt.pointerId)) return;
                grip.ReleasePointer(evt.pointerId);
                SavePrefs();
            });
            return grip;
        }

        // Entry point on selection change and ClearConsole. Stores the entry, rebuilds the header and the combined rich text,
        // resets scroll, and forces one repaint (data changed outside the IMGUI event loop).
        // 选中变化与 ClearConsole 的入口。存条目、重建标题行与合并富文本、重置滚动，并强制一次重绘（数据在 IMGUI 事件循环外变化）。
        private void UpdateDetail(DebugxLogEntry e)
        {
            if (e != _detailEntry) _internalCallsOpen = false;
            _detailEntry = e;
            UpdateDetailHeader();
            RebuildDetailText();
            _detailScrollPos = Vector2.zero;
            _detailImgui?.MarkDirtyRepaint();
        }

        // Build the cached combined rich text: message (RichText, member colors) + each visible stack frame, with source
        // frames wrapped as <a href="path" line="n">raw</a> so the native hyperlink handler navigates on click.
        // 构建缓存的合并富文本：消息（RichText，成员色）+ 每个可见堆栈帧，源码帧包成 <a href="path" line="n">raw</a>，
        // 使原生超链接处理器点击可跳转。
        private void RebuildDetailText()
        {
            DebugxLogEntry e = _detailEntry;
            if (e == null)
            {
                _detailCombinedText = string.Empty;
                _detailContent.text = string.Empty;
                _foldedCalls = 0;
                return;
            }

            var sb = new StringBuilder();
            sb.Append(ConsoleTextUtil.ShownText(e, _memberTags, true, EditorGUIUtility.isProSkin));
            foreach (StackFrameInfo frame in DetailFrames(e.StackTrace, _showInternalCalls || _internalCallsOpen, out _foldedCalls))
                sb.Append('\n').Append(BuildStackFrameRichLine(frame));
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
            DrawInternalCallsLine(); // a line of its own, so it is never part of a selection. 单独一行，不会混进选中的文字。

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
                menu.AddItem(new GUIContent(EditorText.CopyStack), false, () => CopyStacks(new List<DebugxLogEntry> { e }));
            menu.ShowAsContext();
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
            // Rows and the detail text hold colours of the skin they were made with. 行与详情文字里存着当时皮肤的颜色。
            if (_rowsProSkin != EditorGUIUtility.isProSkin)
            {
                UpdateTitle();
                ForceRefresh();
                UpdateDetailHeader();
                RebuildDetailText();
            }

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
                    _store.Recount();
                    UpdateCounts();
                    UpdateNewLogs();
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
                SelectRow(i);
                return;
            }
        }

        // Where the last jump left the list, until it is scrolled elsewhere. 上次跳转后列表停在哪里；滚到别处后作废。
        [NonSerialized] private float _jumpedTo = float.NaN;
        private bool _jumpAgain; // the list couldn't scroll far enough yet. 列表当时还滚不到那么远。

        private void SelectRow(int index)
        {
            _listView.SetSelection(index);
            JumpTo(index);
        }

        // Keeps the row in view instead of tailing, also when that is at the bottom. Rows added just now can't be scrolled to before
        // they are laid out: OnListContentGeometryChanged then jumps again.
        // 让该行留在视野内，而不是尾随最新，停在底部时也一样。刚加的行要等布局完才滚得到：由 OnListContentGeometryChanged 再跳一次。
        private void JumpTo(int index)
        {
            _listView.ScrollToItem(index);
            _stickToBottom = false; // after the scroll event, which resumes tailing at the bottom. 在滚动事件之后：它在底部会恢复尾随。
            if (_listScroll == null) return;
            _jumpedTo = _listScroll.verticalScroller.value; // the event may come later instead. 滚动事件也可能稍后才来。
            _jumpAgain = !(Mathf.Abs(_listScroll.contentContainer.layout.height - _rows.Count * _listView.fixedItemHeight) < 1f);
            if (_jumpAgain || !AtListEnd()) return;
            // The newest log is in view, so nothing below is left to count; OnListScrolled skips the jump's own event.
            // 最新的日志已在眼前，下面没有要计数的了；跳转自己的滚动事件会被 OnListScrolled 跳过。
            _stickToBottom = true;
            UpdateNewLogs();
            _stickToBottom = false;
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
            _rows.AddRange(_store.Rows);

            _rowsProSkin = EditorGUIUtility.isProSkin;
            _listView.RefreshItems();
            HideListEmptyLabel();
            UpdateCounts();
            ReconcileSelection();

            // Tail: auto-scroll to the newest entry only while the list is stuck to the bottom (native behaviour).
            // Scrolling up pauses the tail; scrolling back to the bottom resumes it (see OnListScrolled).
            // Tail：仅当列表贴底时自动滚到最新条目（对标原生）。上滚暂停 tail，回到底部恢复（见 OnListScrolled）。
            EnsureListScrollHook();
            if (_stickToBottom && _rows.Count > 0) ScrollToNewest();

            UpdateNewLogs();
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
            StyleRows();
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
            if (_jumpAgain)
            {
                _jumpAgain = false;
                if (_selectedIndex >= 0)
                {
                    _pendingRow = -1f;
                    JumpTo(_selectedIndex);
                    return;
                }
            }
            if (_pendingRow >= 0f)
            {
                PlacePendingRow();
                return;
            }

            // A list that fits is at its bottom: follow new rows again once it overflows, or a filter that left a few rows
            // after scrolling up would leave the list stuck at the top.
            // 放得下的列表就算在底部：之后行数超出一屏时要继续追新，否则上翻后过滤到只剩几行，列表会停在顶部。
            // The same for a filter that leaves more than a screenful but ends above the old position: the list is moved to its new end
            // without a scroll event. Not when it got longer: after a jump to a row at the end, Unity 6 lays the list out once more.
            // 过滤后仍超出一屏、但比原来的位置短时也一样：列表被挪到新的末尾，不会触发滚动事件。变长时不算：跳到末尾的行之后，
            // Unity 6 还会再布局一次。
            if (!_stickToBottom && (!ListCanScroll() || (evt.newRect.height < evt.oldRect.height && AtListEnd())))
            {
                _stickToBottom = true;
                UpdateNewLogs();
            }
            if (_stickToBottom && _rows.Count > 0) ScrollToNewest();
        }

        // -1 is the end of the list, whatever the heights. The last row's own index can stop short of it: Unity 2022.3 goes by the list's
        // old height right after a resize, and a row taller than the list is put at its top. OnListScrolled takes that for the user
        // scrolling up. -1 就是列表末尾，与高度无关。用最后一行的序号可能差一点到底：2022.3 在列表刚改过高度时仍按旧高度算；比列表还高的行
        // 则停在行的顶部。OnListScrolled 会把这当成用户往上滚。
        private void ScrollToNewest() => _listView.ScrollToItem(-1);

        // Within 1px of the bottom. 距底部 1px 内。
        private bool AtListEnd() => _listScroll.verticalScroller.value >= _listScroll.verticalScroller.highValue - 1f;

        private void OnListScrolled(float value)
        {
            if (_listScroll == null) return;
            if (value == _jumpedTo) // the jump's own event. 跳转自己的滚动事件。
            {
                _lastScrollValue = value;
                return;
            }
            _jumpedTo = float.NaN;
            _jumpAgain = false;
            Scroller s = _listScroll.verticalScroller;
            // Only scrolling up leaves the bottom. A notice above the list makes it shorter, which moves the end away without the
            // user doing anything. 只有向上滚才算离开底部。上方出现提示条时列表变矮，用户什么都没做，底部却跑远了。
            if (value >= s.highValue - 1f) _stickToBottom = true; // within 1px of the bottom. 距底部 1px 内。
            else if (value < _lastScrollValue) _stickToBottom = false;
            _lastScrollValue = value;
            if (_stickToBottom) UpdateNewLogs();
        }

        // Whether the rows overflow the view, i.e. there is a scroll position to lose. When they all fit, no scroll event
        // fires to resume tailing, so a list paused off the bottom would stay frozen.
        // 行是否超出视图，即是否存在会丢失的滚动位置。全部放得下时不会触发滚动事件来恢复尾随，停在非底部的列表会一直冻结。
        private bool ListCanScroll() => _listScroll != null && _listScroll.verticalScroller.highValue >= 1f;

        private void UpdateCounts()
        {
            SeverityCounts c = _store.Matched;
            bool wider = SetCount(_logCount, c.Log) | SetCount(_warnCount, c.Warning) | SetCount(_errorCount, c.Error);

            // Gray "_g" icon when that severity's count is 0; colored icon otherwise (gray missing → keep colored).
            // 某类型计数为 0 时用灰色 "_g" 图标；否则用彩色（灰色缺失则保持彩色）。
            SetCountIcon(_logButton, c.Log, _iconLog, _iconLogGray);
            Image logIcon = _logButton.Q<Image>("count-icon");
            if (logIcon != null) logIcon.tintColor = c.Log > 0 ? LogIconTint : Color.white; // the gray icon stays gray. 灰图标保持灰色。
            SetCountIcon(_warnButton, c.Warning, _iconWarn, _iconWarnGray);
            SetCountIcon(_errorButton, c.Error, _iconError, _iconErrorGray);

            _seenNetTag |= _store.HasNetTag;
            if (wider || NetShown != _netInLayout) RelayoutToolbar();
            UpdateGear(); // a filter in the gear menu may have been dropped elsewhere. 齿轮里的过滤可能在别处被清掉了。

            UpdateFilterNotice();
            UpdateDroppedLabel();
        }

        private static bool SetCount(Label label, int count)
        {
            string text = ConsoleListUtil.CountText(count);
            if (label.text == text) return false;
            label.text = text;
            return true;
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
            _frameColumn = DebugxConsoleStyle.FrameWidth;
            _stickToBottom = true; // a just-cleared (empty) list should resume tail-following newest logs. 刚清空的（空）列表应恢复尾随最新日志。
            if (_listView != null) ForceRefresh();
        }

        private void OnSelectionChanged(IEnumerable<object> _)
        {
            _selectedIndex = _listView.selectedIndex;
            StyleRows();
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
            DebugxLogEntry e = _rows[index].Entry;
            if (e.Category == LogEntryCategory.Compile)
            {
                // Its script or asset. Only highlighted: the Selection stays. 它的脚本或资源。只高亮，不改变 Selection。
                if (TryGetSource(e, out StackFrameInfo source))
                    EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(source.FilePath.Replace('\\', '/')));
                return;
            }
            long id = FindContextId(e);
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
            if (_selectedIndex >= 0 && _selectedIndex < _rows.Count && TryGetSource(_rows[_selectedIndex].Entry, out StackFrameInfo target))
                OpenSource(target.FilePath, target.Line);
        }

        private static bool TryGetSource(DebugxLogEntry e, out StackFrameInfo target) =>
            StackTraceParser.TryGetNavigationTarget(StackTraceParser.Parse(e.StackTrace), out target);

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            // Clear when LEAVING edit mode (like the native Console), not on EnteredPlayMode: that fires after Awake/OnEnable,
            // so clearing there wiped the play session's startup logs (and, via LogEntries.Clear, the status bar's).
            // 在“离开编辑模式”时清空（与原生 Console 一致），而非 EnteredPlayMode：后者在 Awake/OnEnable 之后才触发，
            // 在那里清空会抹掉本次 Play 的启动日志（且经 LogEntries.Clear 连带抹掉状态栏的）。
            if (state == PlayModeStateChange.ExitingEditMode && _clearOnPlay)
                ClearConsole();
            // Unity drops the log callback in between: subscribe again, and take what was logged meanwhile (by callbacks that ran
            // before this one) from its own store. The scan on the way out leaves only that gap to read.
            // 这两个时刻之间 Unity 会停掉日志回调：重新订阅，其间打的日志（来自比本回调先执行的回调）从它自己的存储里取。
            // 开始退出时先扫描一次，补读时就只剩这段空档。
            if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                bool afterGap = state == PlayModeStateChange.EnteredEditMode;
                if (afterGap) _store.Collector.Resubscribe();
                _store.Pump();
                _nativeScanScriptRows |= afterGap;
                ScanNativeRows();
            }

            // The running game's switches and their notice only exist in Play mode. 运行中的开关与它的提示只在 Play 时有。
            _popup?.Rebuild();
            UpdatePrintNotice();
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
            SyncPrefs(save: false);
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
            var hidden = new HashSet<int>();
            foreach (string key in EditorPrefs.GetString(HiddenMembersKey, string.Empty).Split(','))
                if (int.TryParse(key, out int value)) hidden.Add(value);
            _criteria.HiddenMemberKeys = hidden.Count > 0 ? hidden : null;
            _rowLines = Mathf.Clamp(_rowLines, 1, DebugxConsoleStyle.ListMaxLines);
            _store.CollapseMode = CollapseFromPrefs() ? LogCollapser.Mode.ByMemberAndMessage : LogCollapser.Mode.Off;
        }

        private void SavePrefs()
        {
            SyncPrefs(save: true);
            string hidden = _criteria.HiddenMemberKeys == null ? string.Empty : string.Join(",", _criteria.HiddenMemberKeys);
            if (hidden != EditorPrefs.GetString(HiddenMembersKey, string.Empty))
            {
                if (hidden.Length == 0) EditorPrefs.DeleteKey(HiddenMembersKey);
                else EditorPrefs.SetString(HiddenMembersKey, hidden);
            }
            if (_store == null) return;
            bool collapse = _store.CollapseMode != LogCollapser.Mode.Off;
            if (collapse != CollapseFromPrefs()) EditorPrefs.SetBool(PrefPrefix + "Collapse", collapse);
        }

        // One list for loading and saving, so each default is written once. Saving skips what hasn't changed: typing in the search
        // box saves at every key, and a preference nobody touched stays unset, so a later default still reaches it.
        // 读写共用一张表，每个默认值只写一处。保存时跳过没变的：在搜索框里每打一个字都会保存；没人动过的偏好保持未设置，以后改默认值仍能生效。
        private void SyncPrefs(bool save)
        {
            void Bool(string key, ref bool value, bool fallback)
            {
                bool stored = EditorPrefs.GetBool(PrefPrefix + key, fallback);
                if (!save) value = stored;
                else if (value != stored) EditorPrefs.SetBool(PrefPrefix + key, value);
            }

            void Int(string key, ref int value, int fallback)
            {
                int stored = EditorPrefs.GetInt(PrefPrefix + key, fallback);
                if (!save) value = stored;
                else if (value != stored) EditorPrefs.SetInt(PrefPrefix + key, value);
            }

            Bool("ShowLog", ref _criteria.ShowLog, true);
            Bool("ShowWarning", ref _criteria.ShowWarning, true);
            Bool("ShowError", ref _criteria.ShowError, true);
            Bool("OnlyDebugx", ref _criteria.OnlyDebugx, false);
            int netTagMode = (int)_criteria.NetTagMode;
            Int("NetTagMode", ref netTagMode, (int)NetTagFilterMode.All);
            _criteria.NetTagMode = (NetTagFilterMode)netTagMode;
            Bool("SearchRegex", ref _criteria.Search.UseRegex, false);
            Bool("SearchMatchCase", ref _criteria.Search.CaseSensitive, false);
            Bool("SearchStack", ref _criteria.Search.SearchStackTrace, false);
            Bool("ClearOnPlay", ref _clearOnPlay, true);
            Bool("ClearOnRecompile", ref _clearOnRecompile, true);
            Bool("ClearOnBuild", ref _clearOnBuild, true);
            Bool("ShowTimestamp", ref _showTimestamp, true);
            Bool("ShowFrame", ref _showFrame, false);
            Int("RowLines", ref _rowLines, 1);
            Bool("MemberTags", ref _memberTags, true);
            // Not the older "StackScriptOnly", which was saved whether or not the user ever chose.
            // 不用旧的 "StackScriptOnly"：它不管用户有没有选过都会保存。
            Bool("InternalCalls", ref _showInternalCalls, false);
            float height = EditorPrefs.GetFloat(PrefPrefix + "DetailHeight", DebugxConsoleStyle.DetailPaneHeight);
            if (!save) _detailHeight = height;
            else if (_detailHeight != height) EditorPrefs.SetFloat(PrefPrefix + "DetailHeight", _detailHeight);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — the UIToolkit view. Builds the panel (toolbar, notices, list and detail) with plain runtime
    /// controls only (the Editor's Toolbar* controls live in UnityEditor.UIElements and are unavailable here), binds the
    /// shared <see cref="DebugxLogStore"/> rows, and refreshes on demand. Kept in a partial file so the MonoBehaviour
    /// lifecycle half stays focused. Colors and sizes that a project's own theme must not lose are set here; what only a
    /// style sheet can reach (text fields, check boxes, scroll bars) is in DebugxRuntimeTheme.tss.
    /// 运行时 Console —— UIToolkit 视图。仅用纯运行时控件构建面板（工具栏、提示条、列表与详情）——Editor 的 Toolbar*
    /// 控件位于 UnityEditor.UIElements，此处不可用；绑定共享 <see cref="DebugxLogStore"/> 的行并按需刷新。拆到 partial
    /// 文件让 MonoBehaviour 生命周期那半保持聚焦。工程换了自己的主题也不能丢的颜色与尺寸写在代码里；只有样式表够得着的
    /// （输入框、勾选框、滚动条）写在 DebugxRuntimeTheme.tss 里。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        // Name tag on each list row's root element, so a pointer-down can tell a row click from an empty-area click by
        // walking up from the event target (see OnListPointerDown). 每个列表行根元素的名字标签，使指针按下时可从事件目标
        // 向上回溯来区分行点击与空白区点击（见 OnListPointerDown）。
        private const string RowName = "debugx-row";

        // On everything the Console draws, so the bundled theme can leave the game's own UI alone.
        // Console 画的东西都在它之下，随包的主题据此不影响游戏自己的界面。
        private const string UssClass = "debugx-console";
        private const string ButtonClass = "debugx-button";

        private VisualElement _uiRoot; // holds everything below. 下面这些的容器。
        private VisualElement _openButton;
        private VisualElement _panelRoot;
        private VisualElement _toolbar, _handle, _handleText, _collapseButton, _spacer, _toolbarBreak, _searchBreak, _countGroup;
        private Button _memberButton, _moreButton, _maximizeButton, _closeButton;
        private Button _regexButton, _caseButton, _stackButton;
        private ListView _listView;
        private TextField _searchField;
        private Label _searchPlaceholder;
        private Label _searchHint; // why the search regex is not in use, under the toolbar. 搜索正则为何没有生效，显示在工具栏下方。
        private SearchError _shownSearchError; // the filter's state the hint was last updated for. 提示上次更新时过滤器的状态。
        private VisualElement _filterNotice;
        private Label _hiddenLabel;
        private Button _membersChip, _debugxChip, _netChip; // one per filter; a click drops that filter. 每种过滤一个，点了去掉它。
        // Centered "No results for …" overlay shown over the list when an active search matches nothing.
        // 搜索有内容但无匹配时，覆盖在列表上居中显示的 “No results for …” 提示。
        private Label _noResultsLabel;

        private VisualElement _logButton, _warnButton, _errorButton;
        private Label _logCount, _warnCount, _errorCount;

        // Severity icon set + branding icon, loaded once from Resources. Null when a file is missing → graceful fallback
        // to color-bar rows / colored count text. 严重级别图标集 + 品牌图标，从 Resources 加载一次。文件缺失时为 null →
        // 优雅回退到色条行 / 彩色计数文字。
        private Texture2D _iconLog, _iconWarn, _iconError, _iconArticle;
        private bool _iconsLoaded;
        private bool _useIconRows;

        private ScrollView _listScroll;
        private bool _stickToBottom = true; // auto-scroll to newest only while the list is at the bottom. 仅当列表贴底时自动滚到最新。
        private float _lastScrollValue, _lastViewHeight;
        private bool _showTimestamp = true;  // optional timestamp column (default ON), switched in "More". 可选时间戳列（默认开启），在 “More” 里开关。
        private int _selectedIndex = -1;

        // Hold-to-clear state: a quick tap on Clear does nothing (guards against accidental clears); holding for
        // HoldToClearMs fills _clearFill 0→100% across the button, then clears. The repeating tick is paused on release.
        // 长按清空状态：轻点 Clear 无效（防误触）；按住 HoldToClearMs 会让 _clearFill 在按钮上 0→100% 填充后清空。松手即暂停重复计时。
        // A quick tap leaves the hint on the button for a moment, or nobody could read it. 轻点后提示在按钮上多留一会儿，否则来不及看。
        private const long HoldToClearMs = 1000;
        private const string ClearText = "Clear", HoldText = "Hold to clear";
        private Button _clearButton;
        private VisualElement _clearFill;
        private IVisualElementScheduledItem _clearHoldTick;
        private long _clearHoldStartMs = -1;
        private IVisualElementScheduledItem _clearHintReset;

        // ---------- Build ----------

        private void BuildUI(VisualElement root)
        {
            EnsureIconsLoaded();

            // Let clicks pass through the (empty) root to the game; only interactive children capture input, so the game
            // still receives touches/clicks while the console is hidden. Children remain pickable despite the parent.
            // 让点击穿透（空的）根节点到游戏；仅交互子元素捕获输入，故 Console 隐藏时游戏仍接收触摸/点击。父级 Ignore 不影响子元素可拾取。
            root.pickingMode = PickingMode.Ignore;

            _uiRoot = new VisualElement { pickingMode = PickingMode.Ignore };
            _uiRoot.AddToClassList(UssClass);
            Stretch(_uiRoot);
            _uiRoot.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            root.Add(_uiRoot);

            _safeRoot = new VisualElement { pickingMode = PickingMode.Ignore };
            _safeRoot.style.position = Position.Absolute;
            _safeRoot.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                ClosePopup(); // placed for the old area, which may have moved without the panel changing size. 按旧区域摆放的；区域平移时面板大小可能不变。
                ApplyPlacement();
            });
            _screenSize = default; // apply the safe area to this new element. 让安全区作用到这个新元素上。
            _uiRoot.Add(_safeRoot);
            UpdateSafeArea();

            _openButton = BuildOpenButton();
            _safeRoot.Add(_openButton);

            _panelRoot = BuildPanel();
            _safeRoot.Add(_panelRoot);

            BuildPopup(_uiRoot);
        }

        private VisualElement BuildOpenButton()
        {
            // Branding icon (icon_article) + "Debugx" text. Built as an icon/label row inside the Button rather than using
            // Button.text, so the glyph sits beside the label. 品牌图标（icon_article）+ “Debugx” 文字。以按钮内的图标/文字
            // 行构建，而非用 Button.text，让图标排在文字旁边。
            var btn = new Button(() => SetPanelVisible(true));
            btn.style.position = Position.Absolute;
            btn.style.left = 8;
            btn.style.top = 8;
            btn.style.paddingLeft = 8;
            btn.style.paddingRight = 8;
            btn.style.paddingTop = 3;
            btn.style.paddingBottom = 3;
            btn.style.backgroundColor = DebugxRuntimeConsoleStyle.OpenButtonBg;
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;

            if (_iconArticle != null)
            {
                var img = new Image { image = _iconArticle, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = DebugxRuntimeConsoleStyle.OpenButtonIconSize;
                img.style.height = DebugxRuntimeConsoleStyle.OpenButtonIconSize;
                img.style.marginRight = 4;
                img.style.flexShrink = 0;
                btn.Add(img);
            }

            var label = new Label("Debugx");
            label.style.color = DebugxRuntimeConsoleStyle.TextColor;
            label.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            btn.Add(label);

            _openErrorLabel = new Label { name = "debugx-errors" };
            _openErrorLabel.style.color = Color.white;
            _openErrorLabel.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            _openErrorLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _openErrorLabel.style.marginLeft = 6;
            Show(_openErrorLabel, false);
            _shownErrors = 0;
            btn.Add(_openErrorLabel);
            return btn;
        }

        private VisualElement BuildPanel()
        {
            var panel = _panelRoot = new VisualElement();
            panel.style.position = Position.Absolute; // placed and sized by ApplyPlacement. 位置与大小由 ApplyPlacement 设置。
            panel.style.backgroundColor = DebugxRuntimeConsoleStyle.PanelBg;
            panel.style.flexDirection = FlexDirection.Column;
            panel.style.overflow = Overflow.Hidden; // clip any stray child overflow so nothing spills past the panel/window. 裁剪子元素溢出，杜绝越出面板/窗口。
            SetBorder(panel, DebugxRuntimeConsoleStyle.BorderColor, 1);

            panel.Add(BuildToolbar());
            panel.Add(BuildFilterNotice());
            panel.Add(BuildSearchHint());

            // Manual layout instead of TwoPaneSplitView: the split view's drag handle uses a resize cursor, which at runtime
            // spams "Runtime cursors other than the default cursor need to be defined using a texture".
            // 用手写布局代替 TwoPaneSplitView：分栏的拖拽手柄用 resize 光标，运行时会刷屏 “Runtime cursors ... 需要用贴图定义”。
            _body = new VisualElement();
            _body.style.flexGrow = 1;
            _body.style.flexBasis = 0;
            _body.style.minHeight = 0;
            _body.Add(BuildListPane());
            _body.Add(BuildDetailArea());
            _body.RegisterCallback<GeometryChangedEvent>(_ => ApplyDetailLayout());
            _hasDetail = false;
            panel.Add(_body);

            panel.Add(BuildResizeCorner());

            ApplyMaximized();
            panel.RegisterCallback<GeometryChangedEvent>(OnPanelGeometryChanged);
            return panel;
        }

        private VisualElement BuildToolbar()
        {
            _toolbar = new VisualElement { name = "debugx-toolbar" };
            _toolbar.style.flexDirection = FlexDirection.Row;
            _toolbar.style.flexWrap = Wrap.Wrap; // the rows are broken by ApplyToolbarLayout. 在哪里换行由 ApplyToolbarLayout 决定。
            _toolbar.style.alignItems = Align.Center;
            _toolbar.style.flexShrink = 0;
            _toolbar.style.backgroundColor = DebugxRuntimeConsoleStyle.ToolbarBg;
            _toolbar.style.paddingLeft = 1;
            _toolbar.style.paddingRight = 1;
            _toolbar.style.paddingTop = 1;
            _toolbar.style.paddingBottom = 1;

            _toolbar.Add(BuildMoveHandle());
            _toolbar.Add(BuildClearButton());

            Button collapse = MakeButton("Collapse", () => SetCollapse(_store.CollapseMode == LogCollapser.Mode.Off));
            _toolbar.Add(_collapseButton = collapse);

            BuildSearchField();
            _memberButton = MakeButton("Members", () => OpenPopup(PopupKind.Members));
            _toolbar.Add(_memberButton);

            _countGroup = new VisualElement();
            _countGroup.style.flexDirection = FlexDirection.Row;
            _countGroup.style.flexShrink = 0;
            _logButton = BuildCountButton(_iconLog, DebugxRuntimeConsoleStyle.LogColor, out _logCount, () => _criteria.ShowLog = !_criteria.ShowLog);
            _warnButton = BuildCountButton(_iconWarn, DebugxRuntimeConsoleStyle.WarnColor, out _warnCount, () => _criteria.ShowWarning = !_criteria.ShowWarning);
            _errorButton = BuildCountButton(_iconError, DebugxRuntimeConsoleStyle.ErrorColor, out _errorCount, () => _criteria.ShowError = !_criteria.ShowError);
            _countGroup.Add(_logButton);
            _countGroup.Add(_warnButton);
            _countGroup.Add(_errorButton);
            _toolbar.Add(_countGroup);

            _moreButton = MakeButton("More", ToggleMore, "debugx-more");
            _toolbar.Add(_moreButton);
            _toolbar.Add(_spacer = new VisualElement { pickingMode = PickingMode.Ignore });
            _spacer.style.flexGrow = 1;
            _toolbar.Add(_maximizeButton = BuildMaximizeButton());

            _closeButton = MakeButton("\u00d7", () => SetPanelVisible(false), "debugx-close"); // ×
            _closeButton.style.color = DebugxRuntimeConsoleStyle.CloseColor;
            _closeButton.style.fontSize = 18;
            _closeButton.style.paddingLeft = _closeButton.style.paddingRight = 0;
            _toolbar.Add(_closeButton);

            _toolbar.Add(_toolbarBreak = BuildBreak());
            _toolbar.Add(_searchBreak = BuildBreak());

            // Any of them getting wider or narrower may change which row the search box fits on.
            // 其中任何一个变宽变窄，都可能改变搜索框放在哪一行。
            foreach (VisualElement child in _toolbar.Children())
                child.RegisterCallback<GeometryChangedEvent>(_ => ApplyToolbarLayout());
            return _toolbar;
        }

        // What comes after it in a wrapping row starts a new line. 在可换行的一行里，它后面的内容另起一行。
        private static VisualElement BuildBreak()
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.width = Length.Percent(100);
            line.style.height = 0;
            return line;
        }

        private void SetCollapse(bool on)
        {
            _store.CollapseMode = on ? LogCollapser.Mode.ByMemberAndMessage : LogCollapser.Mode.Off;
            UpdateButtonStates();
            ForceRefresh();
        }

        private void BuildSearchField()
        {
            _searchField = new TextField { name = "debugx-search" };
            // A panel rebuilt after the GameObject was re-enabled (see OnDisable) shows the search still in effect.
            // GameObject 重新启用后重建的面板（见 OnDisable）要显示仍在生效的搜索词。
            _searchField.SetValueWithoutNotify(_criteria.Search.Text ?? string.Empty);
            _searchField.style.flexGrow = 1;
            _searchField.style.flexShrink = 1;
            // Narrower than SearchMinWidth, so that "Hold to clear" has room to grow into. 比 SearchMinWidth 窄，给变长的 “Hold to clear” 留出余地。
            _searchField.style.minWidth = _searchField.style.flexBasis = 30;
            SetMargin(_searchField, 2);
            _searchField.RegisterValueChangedCallback(evt =>
            {
                _criteria.Search.Text = evt.newValue;
                OnCriteriaChanged();
            });

            // TextField has no placeholder of its own in 2022.3. 2022.3 的 TextField 没有自带的占位文字。
            _searchPlaceholder = new Label("Search") { pickingMode = PickingMode.Ignore };
            Stretch(_searchPlaceholder);
            _searchPlaceholder.style.paddingLeft = 7;
            _searchPlaceholder.style.unityTextAlign = TextAnchor.MiddleLeft;
            _searchPlaceholder.style.color = DebugxRuntimeConsoleStyle.PlaceholderColor;
            _searchField.Add(_searchPlaceholder);

            _regexButton = MakeButton(".*", () => SetSearchOption(() => _criteria.Search.UseRegex = !_criteria.Search.UseRegex));
            _caseButton = MakeButton("Aa", () => SetSearchOption(() => _criteria.Search.CaseSensitive = !_criteria.Search.CaseSensitive));
            _stackButton = MakeButton("Stack", () => SetSearchOption(() => _criteria.Search.SearchStackTrace = !_criteria.Search.SearchStackTrace));
            foreach (VisualElement element in new VisualElement[] { _searchField, _regexButton, _caseButton, _stackButton })
                _toolbar?.Add(element);
        }

        private void SetSearchOption(Action change)
        {
            change();
            OnCriteriaChanged();
        }

        // ---------- Notices 提示条 ----------

        // Says how many logs the member, Debugx-only and network filters hide. The search and the level switches need no notice:
        // they are always in view.
        // 说明成员、只看 Debugx、网络三种过滤藏了多少日志。搜索与级别开关一直看得见，不用提示。
        private VisualElement BuildFilterNotice()
        {
            _filterNotice = new VisualElement { name = "debugx-filter-notice" };
            _filterNotice.style.flexDirection = FlexDirection.Row;
            _filterNotice.style.flexWrap = Wrap.Wrap;
            _filterNotice.style.alignItems = Align.Center;
            _filterNotice.style.flexShrink = 0;
            _filterNotice.style.paddingLeft = 4;
            _filterNotice.style.backgroundColor = DebugxRuntimeConsoleStyle.FilterNoticeBg;
            Show(_filterNotice, false);

            _hiddenLabel = new Label();
            _hiddenLabel.style.color = DebugxRuntimeConsoleStyle.FilterNoticeText;
            _hiddenLabel.style.marginLeft = _hiddenLabel.style.marginRight = 4;
            _filterNotice.Add(_hiddenLabel);

            _filterNotice.Add(_membersChip = MakeChip(ShowAllMembers));
            _filterNotice.Add(_debugxChip = MakeChip(() => SetDebugxOnly(false)));
            _filterNotice.Add(_netChip = MakeChip(() => SetNetTag(NetTagFilterMode.All)));
            _debugxChip.text = "Debugx only \u00d7";
            return _filterNotice;
        }

        private Button MakeChip(Action drop)
        {
            Button chip = MakeButton(null, drop);
            chip.RemoveFromClassList(ButtonClass); // stays low on phones too: rows matter there. 手机上也保持矮：那里行数要紧。
            chip.style.height = DebugxRuntimeConsoleStyle.ButtonHeight;
            chip.enableRichText = false; // may hold a member's name. 里面可能有成员名。
            chip.style.backgroundColor = Color.clear;
            chip.style.color = DebugxRuntimeConsoleStyle.FilterNoticeText;
            chip.style.maxWidth = 200;
            chip.style.overflow = Overflow.Hidden;
            chip.style.textOverflow = TextOverflow.Ellipsis;
            SetBorder(chip, DebugxRuntimeConsoleStyle.FilterNoticeText, 1);
            return chip;
        }

        private void UpdateFilterNotice()
        {
            SeverityCounts hidden = _store.Hidden;
            Show(_filterNotice, hidden.Total > 0);
            if (hidden.Total == 0) return;
            _hiddenLabel.text = hidden.Error > 0 ? $"{hidden.Total} hidden, {hidden.Error} errors" : $"{hidden.Total} hidden";
            bool members = MemberFilterActive();
            Show(_membersChip, members);
            if (members) _membersChip.text = MembersChipText() + " \u00d7";
            Show(_debugxChip, _criteria.OnlyDebugx);
            Show(_netChip, _criteria.NetTagMode != NetTagFilterMode.All);
            _netChip.text = _criteria.NetTagMode + " \u00d7";
        }

        private VisualElement BuildSearchHint()
        {
            _searchHint = new Label { enableRichText = false, parseEscapeSequences = false }; // quotes the regex. 会引用正则原文。
            SetMargin(_searchHint, 0);
            _searchHint.style.backgroundColor = DebugxRuntimeConsoleStyle.ErrorNoticeBg;
            _searchHint.style.color = DebugxRuntimeConsoleStyle.ErrorNoticeText;
            _searchHint.style.whiteSpace = WhiteSpace.Normal;
            _searchHint.style.flexShrink = 0;
            _searchHint.style.paddingLeft = _searchHint.style.paddingRight = 8;
            _searchHint.style.paddingTop = _searchHint.style.paddingBottom = 4;
            return _searchHint;
        }

        private void UpdateSearchState()
        {
            LogFilter filter = _store.Filter;
            _shownSearchError = filter.SearchError;
            bool ok = _shownSearchError == SearchError.None;
            _searchHint.text = _shownSearchError == SearchError.InvalidRegex
                ? $"Invalid regex, searching as plain text: {filter.InvalidRegexMessage}"
                : "This regex is too slow, searching as plain text.";
            Show(_searchHint, !ok);
            _searchField.Q(TextField.textInputUssName).style.color = ok
                ? new StyleColor(StyleKeyword.Null)
                : DebugxRuntimeConsoleStyle.ErrorColor;
            Show(_searchPlaceholder, _criteria.Search.IsEmpty);
        }

        // ---------- List pane ----------

        private VisualElement BuildListPane()
        {
            _listView = new ListView
            {
                fixedItemHeight = DebugxRuntimeConsoleStyle.ListItemHeight,
                // Multi-select so Ctrl+click (toggle) / Shift+click (range) + Ctrl/Cmd+C mirror the Editor Console.
                // These modifier gestures are desktop-only; touch still selects a single row by tapping.
                // 多选，使 Ctrl+点击（切换）/ Shift+点击（范围）+ Ctrl/Cmd+C 对齐 Editor 版。组合键仅桌面端；触屏仍是单击选中一行。
                selectionType = SelectionType.Multiple,
                makeItem = MakeRow,
                bindItem = BindRow,
                itemsSource = _rows,
            };
            _listView.style.flexGrow = 1;
            _listView.selectionChanged += OnSelectionChanged;
            _listView.RegisterCallback<KeyDownEvent>(OnListKeyDown); // Ctrl/Cmd+C copy (Shift = message only). Ctrl/Cmd+C 复制（Shift 仅消息）。
            // Deselect on empty-area click. Capture phase on the ListView itself so it always fires (before the ListView's
            // own selection logic) regardless of which internal element is under the pointer. 空白区点击取消选中。注册在
            // ListView 自身的捕获阶段，无论指针下是哪个内部元素都必定触发（早于 ListView 自身的选择逻辑）。
            _listView.RegisterCallback<PointerDownEvent>(OnListPointerDown, TrickleDown.TrickleDown);
            // Hide ListView's built-in "List is empty" placeholder so it never collides with our "No results" overlay.
            // 隐藏 ListView 内置的 “List is empty” 占位，避免与我们的 “No results” 提示重叠。
            _listView.RegisterCallback<GeometryChangedEvent>(_ => HideListEmptyLabel());

            // Wrapper hosting the list + a centered "No results" overlay (see UpdateNoResultsLabel). PickingMode.Ignore lets
            // clicks pass through to the list's own empty-area deselect handling.
            // 容器承载列表 + 居中的 “No results” 提示（见 UpdateNoResultsLabel）。PickingMode.Ignore 让点击穿透到列表自身的空白区取消选中逻辑。
            var wrapper = new VisualElement();
            wrapper.style.flexGrow = 1;
            wrapper.style.flexBasis = 0;
            wrapper.style.minWidth = wrapper.style.minHeight = 0;
            wrapper.Add(_listView);

            _noResultsLabel = new Label { enableRichText = false, parseEscapeSequences = false, pickingMode = PickingMode.Ignore };
            Stretch(_noResultsLabel);
            _noResultsLabel.style.whiteSpace = WhiteSpace.Normal;
            _noResultsLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _noResultsLabel.style.color = DebugxRuntimeConsoleStyle.HintColor;
            _noResultsLabel.style.fontSize = ConsoleListUtil.NoResultsFontSize;
            _noResultsLabel.style.display = DisplayStyle.None;
            wrapper.Add(_noResultsLabel);
            wrapper.Add(BuildNewBelowButton());

            return wrapper;
        }

        // The parts of a list row, found once: rows are bound again at every refresh. 列表行的各部分，只找一次：每次刷新都会重新绑定各行。
        private sealed class RowParts
        {
            public VisualElement Bar;
            public Image Icon;
            public Label Time, Message, InStack, Badge;
            public LogTags Tags;

            // What the row shows now. 这一行现在显示的内容。
            public DebugxLogEntry Entry;
            public int Count, Look;
            public bool Selected;
        }

        // Changes with whatever affects how a log looks in its row besides the log itself: the search, the time column.
        // 除日志本身外，凡是影响它在行里样子的东西变了就加一：搜索、时间列。
        private int _rowLook;

        private readonly HashSet<int> _selectedRows = new HashSet<int>();

        private VisualElement MakeRow()
        {
            var row = new VisualElement { name = RowName }; // tagged so OnListPointerDown can distinguish row vs empty clicks. 打标签，供 OnListPointerDown 区分行/空白点击。
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 4;
            row.style.paddingRight = 4;
            var parts = new RowParts { Look = -1 };
            row.userData = parts;

            // Severity indicator: an info/warning/error icon when the icon set loaded, else a thin color bar fallback
            // (runtime fonts may lack symbol glyphs, and the icons ship as Resources).
            // 严重级别指示：图标集已加载时用 info/warning/error 图标，否则回退为细色条（运行时字体可能缺符号字形，图标随 Resources 分发）。
            if (_useIconRows)
            {
                row.Add(parts.Icon = MakeIcon(null, DebugxRuntimeConsoleStyle.RowIconSize, DebugxRuntimeConsoleStyle.RowIconMarginRight));
            }
            else
            {
                parts.Bar = new VisualElement();
                parts.Bar.style.width = DebugxRuntimeConsoleStyle.SeverityBarWidth;
                parts.Bar.style.flexShrink = 0;
                parts.Bar.style.marginRight = 6;
                parts.Bar.style.alignSelf = Align.Stretch;
                row.Add(parts.Bar);
            }

            // Optional timestamp column, switched in "More". 可选时间戳列，在 “More” 里开关。
            parts.Time = new Label { name = "time" };
            parts.Time.style.width = DebugxRuntimeConsoleStyle.TimestampWidth;
            parts.Time.style.flexShrink = 0;
            parts.Time.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.Add(parts.Time);

            row.Add(parts.Tags = new LogTags(this, () => parts.Entry));

            // Log text is shown as is: by default a Label on 2022.3 turns the "\n" and "\t" in "C:\new\temp" into line breaks and tabs.
            // 日志原样显示：2022.3 的 Label 默认会把 "C:\new\temp" 里的 "\n"、"\t" 变成换行和制表符。
            parts.Message = new Label { name = "msg", enableRichText = true, parseEscapeSequences = false };
            parts.Message.style.flexGrow = 1;
            parts.Message.style.flexShrink = 1;
            parts.Message.style.flexBasis = 0;
            parts.Message.style.minWidth = 0;
            parts.Message.style.overflow = Overflow.Hidden;
            parts.Message.style.textOverflow = TextOverflow.Ellipsis;
            parts.Message.style.whiteSpace = WhiteSpace.NoWrap;
            parts.Message.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.Add(parts.Message);

            // Only the stack trace matches the search, so nothing in the row is marked. 只有堆栈命中搜索，行里没有可标记的地方。
            parts.InStack = MakeTag("in-stack");
            parts.InStack.text = "In stack";
            parts.InStack.style.marginRight = 0;
            parts.InStack.style.marginLeft = 4;
            row.Add(parts.InStack);

            // Rounded pill behind the collapse count, matching the Editor Console. The row is Center-aligned, so the badge hugs
            // its text vertically. 折叠计数后的圆角药丸，与 Editor 版一致。行是 Center 对齐，故徽标按文字高度收缩。
            Label badge = parts.Badge = new Label { name = "badge" };
            badge.style.flexShrink = 0;
            badge.style.minWidth = 22;
            badge.style.marginLeft = 4;
            badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.color = DebugxRuntimeConsoleStyle.TextColor;
            badge.style.backgroundColor = DebugxRuntimeConsoleStyle.BadgeBgColor;
            badge.style.paddingLeft = badge.style.paddingRight = DebugxRuntimeConsoleStyle.BadgePaddingH;
            badge.style.paddingTop = badge.style.paddingBottom = DebugxRuntimeConsoleStyle.BadgePaddingV;
            SetRadius(badge, DebugxRuntimeConsoleStyle.BadgeCornerRadius);
            row.Add(badge);
            return row;
        }

        private bool TimeColumn => _showTimestamp && !(_panelWidth < DebugxRuntimeConsoleStyle.TimeColumnWidth);

        private void BindRow(VisualElement element, int index)
        {
            if (index < 0 || index >= _rows.Count) return;
            CollapsedRow row = _rows[index];
            DebugxLogEntry e = row.Entry;
            var parts = (RowParts)element.userData;
            bool selected = _selectedRows.Contains(index);
            // Most rows show what they already did. 大多数行显示的内容没有变。
            if (parts.Entry == e && parts.Count == row.Count && parts.Selected == selected && parts.Look == _rowLook) return;
            parts.Entry = e;
            parts.Count = row.Count;
            parts.Selected = selected;
            parts.Look = _rowLook;

            if (_useIconRows) parts.Icon.image = SeverityIcon(e.LogType);
            else parts.Bar.style.backgroundColor = SeverityColor(e.LogType);

            Color secondary = selected ? DebugxRuntimeConsoleStyle.SelectedSecondaryText : DebugxRuntimeConsoleStyle.HintColor;
            bool time = TimeColumn;
            Show(parts.Time, time);
            if (time)
            {
                parts.Time.text = ConsoleTextUtil.FormatTime(e.Timestamp);
                parts.Time.style.color = secondary;
            }

            string shown = ConsoleListUtil.RowText(ConsoleTextUtil.ShownText(e, true, time, true, ConsoleTextUtil.RowTextMaxLength));
            // White on blue, whatever color the member has. 选中时蓝底白字，不论成员是什么颜色。
            if (selected) shown = s_colorTags.Replace(shown, string.Empty);
            string marked = ApplySearchHighlight(shown);
            parts.Message.text = marked;
            parts.Message.style.color = selected ? Color.white : DebugxRuntimeConsoleStyle.TextColor;

            bool searching = !_criteria.Search.IsEmpty && ReferenceEquals(marked, shown);
            bool inTag = searching && HasMemberTag(e)
                && ConsoleListUtil.FindHits(MemberName(e), _store.Filter, s_hitStarts, s_hitLengths) != null;
            parts.Tags.Bind(e, inTag);
            bool inStack = searching && !inTag && _store.Filter.FoundOnlyInStack(e);
            Show(parts.InStack, inStack);
            if (inStack)
            {
                parts.InStack.style.color = secondary;
                SetBorder(parts.InStack, secondary, 1);
            }

            Show(parts.Badge, row.Count > 1);
            if (row.Count > 1) parts.Badge.text = ConsoleListUtil.CountText(row.Count);
        }

        private static readonly Regex s_colorTags =
            new Regex("</?color(?:=[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // ---------- Tags 标签 ----------

        private static bool HasMemberTag(DebugxLogEntry e) =>
            e.Category == LogEntryCategory.Member || e.Category == LogEntryCategory.Admin;

        // A signature may hold rich-text tags. 签名里可能有富文本标签。
        private static string MemberName(DebugxLogEntry e) =>
            string.IsNullOrEmpty(e.MemberSignature) ? "Member" : ConsoleTextUtil.StripRichText(e.MemberSignature);

        // The member and net tags of a log, in its row and in the detail pane. 一条日志的成员与网络标签，用在列表行与详情里。
        private sealed class LogTags : VisualElement
        {
            private readonly Label _member = MakeTag("member-tag"), _net = MakeTag("net-tag");
            // What the member tag was last colored for. 成员标签上次按什么上色。
            private (string Signature, string Color, bool Hit) _shown;

            // The tags of the entry that entry() gives at the time of a click. 标签属于点击那一刻 entry() 给出的条目。
            public LogTags(DebugxRuntimeConsole console, Func<DebugxLogEntry> entry)
            {
                name = "tags";
                pickingMode = PickingMode.Ignore;
                style.flexDirection = FlexDirection.Row;
                style.flexShrink = 1;
                style.maxWidth = Length.Percent(60);
                _member.style.maxWidth = DebugxRuntimeConsoleStyle.TagMaxWidth;
                _member.style.flexShrink = 1;
                _member.style.minWidth = 0;
                _net.pickingMode = PickingMode.Ignore;
                // A mouse click shows only the tag's member, as in the Editor Console. Not for fingers: they can't aim at
                // something this small, and a scroll may start on it.
                // 鼠标单击只看该成员，与 Editor 版一致。手指不算：这么小的东西点不准，滚动也可能从它上面开始。
                _member.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.pointerType != UnityEngine.UIElements.PointerType.mouse || evt.button != 0
                        || evt.ctrlKey || evt.commandKey || evt.shiftKey) return;
                    evt.StopPropagation(); // the row isn't selected. 不选中这一行。
                    if (evt.clickCount <= 1 && entry() != null) console.ShowOnlyMember(entry().MemberKey);
                });
                Add(_member);
                Add(_net);
            }

            public void Bind(DebugxLogEntry e, bool searchHit)
            {
                bool hasMember = HasMemberTag(e), hasNet = e.NetTag != NetTag.None;
                Show(_member, hasMember);
                Show(_net, hasNet);
                var shown = (e.MemberSignature, e.ColorHex, searchHit);
                if (hasMember && (_member.text.Length == 0 || !shown.Equals(_shown)))
                {
                    _shown = shown;
                    ConsoleColorUtil.MemberTag(MemberColor(e.ColorHex), true, out Color background, out Color text);
                    _member.text = MemberName(e);
                    _member.style.backgroundColor = background;
                    _member.style.color = text;
                    SetBorder(_member, searchHit ? DebugxRuntimeConsoleStyle.TagHitBorder : background, 1);
                }
                if (!hasNet) return;
                bool server = e.NetTag == NetTag.Server;
                string letter = server ? "S" : "C";
                if (_net.text == letter) return;
                _net.text = letter;
                Color net = server ? DebugxRuntimeConsoleStyle.ServerTag : DebugxRuntimeConsoleStyle.ClientTag;
                _net.style.backgroundColor = net;
                _net.style.color = server ? DebugxRuntimeConsoleStyle.ServerTagText : DebugxRuntimeConsoleStyle.ClientTagText;
                SetBorder(_net, net, 1);
            }
        }

        private static Label MakeTag(string name)
        {
            var tag = new Label { name = name, enableRichText = false, parseEscapeSequences = false };
            tag.style.height = DebugxRuntimeConsoleStyle.TagHeight;
            tag.style.flexShrink = 0;
            SetMargin(tag, 0);
            tag.style.marginRight = 5;
            tag.style.paddingTop = tag.style.paddingBottom = 0;
            tag.style.paddingLeft = tag.style.paddingRight = 4; // plus the border. 另加边框。
            SetRadius(tag, 3);
            tag.style.unityTextAlign = TextAnchor.MiddleLeft;
            tag.style.whiteSpace = WhiteSpace.NoWrap;
            tag.style.overflow = Overflow.Hidden;
            tag.style.textOverflow = TextOverflow.Ellipsis;
            return tag;
        }

        // ---------- Refresh ----------

        private void OnCriteriaChanged()
        {
            _rowLook++;
            ApplyCriteria();
            UpdateSearchState();
            ForceRefresh();
            // The detail pane's search highlight is built from the current query (ApplySearchHighlight), but the
            // survived-primary path in ReconcileSelection deliberately does NOT re-render the detail (the entry is
            // unchanged). So after a search/filter change, refresh the selected detail here to keep its highlight in
            // sync with the list rows. Only fires on user control changes, never per-tick, so there is no flood cost.
            // 详情面板的搜索高亮基于当前查询（ApplySearchHighlight）构建，但 ReconcileSelection 中“主行存活”分支刻意不重绘详情
            //（条目未变）。故搜索/过滤变化后在此刷新选中项详情，使其高亮与列表行一致。仅在用户操作时触发、绝不每帧，故无洪泛开销。
            RefreshSelectedDetail();
        }

        private void RefreshSelectedDetail()
        {
            if (_selectedIndex >= 0 && _selectedIndex < _rows.Count)
                UpdateDetail(_rows[_selectedIndex].Entry);
        }

        private void ApplyCriteria()
        {
            _store.SetFilterCriteria(_criteria);
            UpdateButtonStates();
        }

        // Every button that shows a state. A filter inside a popup would otherwise look like lost logs.
        // 所有带状态的按钮。否则弹层里的过滤会让人以为日志丢了。
        private void UpdateButtonStates()
        {
            SearchQuery search = _criteria.Search;
            SetActive(_collapseButton, _store.CollapseMode != LogCollapser.Mode.Off);
            SetActive(_regexButton, search.UseRegex);
            SetActive(_caseButton, search.CaseSensitive);
            SetActive(_stackButton, search.SearchStackTrace);
            SetActive(_memberButton, _criteria.OnlyDebugx || MemberFilterActive());
            bool foldedOption = !_wide && (search.UseRegex || search.CaseSensitive || search.SearchStackTrace);
            SetActive(_moreButton, _criteria.NetTagMode != NetTagFilterMode.All || foldedOption);
            SetActiveOpacity(_logButton, _criteria.ShowLog);
            SetActiveOpacity(_warnButton, _criteria.ShowWarning);
            SetActiveOpacity(_errorButton, _criteria.ShowError);
        }

        private void ForceRefresh()
        {
            _store.MarkViewDirty();
            _store.TryRebuildView();
            RefreshView();
        }

        private readonly ListSelectionKeeper _selection = new ListSelectionKeeper();

        private void RefreshView()
        {
            // Remember the whole selection (and the primary row) before the rows are rebuilt: see ListSelectionKeeper.
            // 重建行列表前记下整份选中（以及主选中行）：见 ListSelectionKeeper。
            _selection.Capture(_rows, _listView.selectedIndices, _selectedIndex, _store.CollapseMode);

            // Before the rows are bound: binding can give the regex up too, which the next Update then shows and refilters for.
            // 在绑定行之前：绑定时也可能放弃正则，留给下一次 Update 显示并重新过滤。
            bool regexGivenUp = _store.Filter.SearchError != _shownSearchError;
            if (regexGivenUp)
            {
                _rowLook++;
                UpdateSearchState();
            }

            if (!_stickToBottom) RecountNewBelow(); // the filter may have changed. 过滤条件可能变了。
            else if (_store.Buffer.Count > 0) _seenSequence = _store.Buffer[_store.Buffer.Count - 1].SequenceId;

            _rows.Clear();
            _rows.AddRange(_store.Rows);

            _countedVersion = _store.Buffer.Version;
            ReconcileSelection(); // before binding: selected rows look different. 在绑定之前：选中的行样子不同。
            _listView.RefreshItems();
            HideListEmptyLabel();
            UpdateCounts();
            if (regexGivenUp) RefreshSelectedDetail(); // its highlight still follows the regex. 它的高亮还是按正则的。

            // Tail: auto-scroll to newest only while stuck to the bottom (scrolling up pauses it). 贴底时才自动滚到最新（上滚暂停）。
            EnsureListScrollHook();
            if (_stickToBottom && _rows.Count > 0)
                _listView.ScrollToItem(_rows.Count - 1);

            UpdateNoResultsLabel();
        }

        // Hide ListView's built-in "List is empty" placeholder (class name differs across Unity versions) so it never
        // shows under our own overlay. 隐藏 ListView 内置的 “List is empty” 占位（类名随 Unity 版本不同），避免显示在我们提示之下。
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
            _noResultsLabel.text = hint ?? string.Empty;
            _noResultsLabel.style.display = hint != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Put the selection captured by RefreshView back on the same entries (highlight + Copy targets), keeping the detail
        // pane on the primary row, or promoting the first survivor if the primary is gone. Clears everything when all selected
        // entries are gone. SetSelectionWithoutNotify avoids re-firing OnSelectionChanged.
        // 把 RefreshView 记下的选中放回同一批条目上（高亮 + Copy 目标），详情面板保持在主行；主行消失则提升第一个仍存活项。
        // 全部选中条目都消失时清空。SetSelectionWithoutNotify 避免再次触发 OnSelectionChanged。
        private void ReconcileSelection()
        {
            List<int> kept = _selection.Reconcile(_rows, out int primaryIndex);
            if (kept == null) return; // nothing was selected. 原本无选中。

            if (kept.Count == 0)
            {
                // Every selected entry was evicted or filtered out. 所有选中条目都被淘汰或过滤掉。
                _selectedIndex = -1;
                _selectedRows.Clear();
                _listView.ClearSelection();
                UpdateDetail(null);
                return;
            }

            // A surviving primary keeps the detail it already shows. 主行仍在时详情已是此条目。
            _selectedIndex = primaryIndex >= 0 ? primaryIndex : kept[0];
            _selectedRows.Clear();
            _selectedRows.UnionWith(kept);
            _listView.SetSelectionWithoutNotify(kept);
            if (primaryIndex < 0) UpdateDetail(_rows[_selectedIndex].Entry);
        }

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
        }

        // Fires after the list content has been laid out (e.g. new rows added). Only tails when stuck to the bottom, so a
        // user who scrolled up to read history is left alone. Scrolling shifts the content by transform, not layout, so it
        // does not re-trigger this — no feedback loop.
        // 列表内容完成布局后触发（如新增行）。仅在贴底时尾随，故上滚查看历史的用户不受打扰。滚动改的是 transform 而非布局，
        // 不会再次触发本回调——无反馈环。
        private void OnListContentGeometryChanged(GeometryChangedEvent evt)
        {
            // A list that fits is at its bottom: follow new rows again once it overflows, or a filter that left a few rows
            // after scrolling up would leave the list stuck at the top (and Update would stop refreshing it).
            // 放得下的列表就算在底部：之后行数超出一屏时要继续追新，否则上翻后过滤到只剩几行，列表会停在顶部（Update 也不再刷新它）。
            // The same for a filter that leaves more than a screenful but ends above the old position: the list is moved to its new end
            // without a scroll event. 过滤后仍超出一屏、但比原来的位置短时也一样：列表被挪到新的末尾，不会触发滚动事件。
            if (!ListCanScroll() || _listScroll.verticalScroller.value >= _listScroll.verticalScroller.highValue - 1f) StickToBottom();
            if (!_stickToBottom || _rows.Count == 0) return;
            _listView.ScrollToItem(_rows.Count - 1);
        }

        // Clear the selection when the click did NOT land on a data row (i.e. the empty area below the rows), so Copy
        // reverts to Copy-All and the detail pane clears — the native Console does the same. Detection walks up from the
        // event target looking for one of our RowName rows: coordinate-free and version-independent (no reliance on which
        // internal ListView element is under an empty click). A row hit leaves the selection to the ListView.
        // 当点击未落在数据行上（即行下方空白区）时清除选中，使 Copy 回到复制全部、详情清空——原生 Console 亦如此。判定从
        // 事件目标向上回溯查找我们的 RowName 行：不依赖坐标、不依赖版本（无需判断空白点击命中的是哪个 ListView 内部元素）。
        // 命中行则把选中交给 ListView。
        private void OnListPointerDown(PointerDownEvent evt)
        {
            // Not evt.target: on Unity 2022.3 it is the ListView itself, wherever inside it the press lands.
            // 不用 evt.target：Unity 2022.3 里点在哪里，它都是 ListView 自己。
            VisualElement el = _listView.panel.Pick(evt.position);
            while (el != null && el != _listView)
            {
                // Clicked inside a data row → keep selection. Also keep it when the click lands on the ListView's own
                // scrollbar (a Scroller descendant): dragging/clicking the scrollbar to browse history must NOT wipe the
                // current (multi-)selection or the detail/Copy target — only clicks on the empty area below rows should.
                // 点在数据行内 → 保留选中。点在 ListView 自身的滚动条（Scroller 后代）上也保留：用滚动条拖动/点击浏览历史时
                // 不应清空当前（多）选与详情/Copy 目标；只有点击行下方空白区才清空。
                if (el.name == RowName || el is Scroller) return;
                el = el.hierarchy.parent;
            }
            ClearListSelection();
        }

        private void ClearListSelection()
        {
            _selectedIndex = -1;
            _selectedRows.Clear();
            _listView.ClearSelection();
            if (_hasDetail) UpdateDetail(null);
        }

        private void OnListScrolled(float value)
        {
            if (_listScroll == null) return;
            Scroller s = _listScroll.verticalScroller;
            bool wasAtBottom = _stickToBottom;
            // Only scrolling up leaves the bottom. A shorter list (rotation, maximize, "More") moves the end away without the
            // user doing anything; FollowNewest catches up then.
            // 只有向上滚才算离开底部。列表变矮（旋转、最大化、“More”）时用户什么都没做、底部却跑远了，由 FollowNewest 追上。
            // Nor does moving up in a frame that resizes the list: the detail pane settles after it, so the list may be too tall for a moment.
            // 列表高度变化的那一帧里上移也不算：详情的高度晚一步定下来，列表会有一瞬间过高。
            if (value >= s.highValue - 1f) StickToBottom();
            else if (value < _lastScrollValue && _listScroll.contentViewport.layout.height == _lastViewHeight) _stickToBottom = false;
            _lastScrollValue = value;
            if (wasAtBottom && !_stickToBottom) RecountNewBelow(); // some may have arrived since the last refresh. 上次刷新后可能又来了几条。
        }

        private void StickToBottom()
        {
            // Refresh even if no log came in since the last one: only that notes what has been seen, or "+N" would count it again.
            // 上次刷新后没有新日志也要刷新：只有刷新时才记下看到了哪条，否则“+N”会把它们再数一遍。
            if (!_stickToBottom) _store.MarkViewDirty();
            _stickToBottom = true;
        }

        // Once a frame: bring a following list back to the end after a resize. 每帧一次：尺寸变化后让追新中的列表回到末尾。
        private void FollowNewest()
        {
            if (_listScroll != null) _lastViewHeight = _listScroll.contentViewport.layout.height;
            if (!_stickToBottom || !ListCanScroll()) return;
            Scroller s = _listScroll.verticalScroller;
            if (s.value < s.highValue - 1f) s.value = s.highValue;
        }

        // Whether the rows overflow the view, i.e. there is a scroll position to keep. When they all fit (e.g. a filter shrank
        // the list while it was scrolled to the very top), no scroll event fires to resume tailing, so the list would freeze.
        // 行是否超出视图，即是否存在要保住的滚动位置。全部放得下时（如滚到最顶后过滤把列表缩短），不会触发滚动事件来恢复尾随，列表会冻结。
        private bool ListCanScroll() => _listScroll != null && _listScroll.verticalScroller.highValue >= 1f;

        // The counts follow every filter but the level switches. 计数跟着各种过滤走，级别开关除外。
        private void UpdateCounts()
        {
            SeverityCounts matched = _store.Matched;
            SetCount(_logCount, matched.Log);
            SetCount(_warnCount, matched.Warning);
            SetCount(_errorCount, matched.Error);
            UpdateFilterNotice();
        }

        private static void SetCount(Label label, int count)
        {
            label.text = ConsoleListUtil.CountText(count);
            if (label.parent[0] is Image icon) icon.tintColor = count > 0 ? Color.white : new Color(0.5f, 0.5f, 0.5f);
        }

        // ---------- Events ----------

        private void OnSelectionChanged(IEnumerable<object> _)
        {
            _selectedIndex = _listView.selectedIndex;
            _selectedRows.Clear();
            _selectedRows.UnionWith(_listView.selectedIndices);
            _listView.RefreshItems();
            bool detailOpens = !_hasDetail;
            if (_selectedIndex >= 0 && _selectedIndex < _rows.Count)
                UpdateDetail(_rows[_selectedIndex].Entry);
            else
                UpdateDetail(null);

            // The detail pane takes its height from the list, which may push the tapped row out of view.
            // 详情占走列表的一部分高度，点中的行可能被挤出视图。
            if (detailOpens && _selectedIndex >= 0)
                _listView.schedule.Execute(() =>
                {
                    if (_selectedIndex >= 0 && _selectedIndex < _rows.Count) _listView.ScrollToItem(_selectedIndex);
                }).ExecuteLater(30);
        }

        // Clear is a *hold-to-clear* button: a quick tap does nothing (clicking was too easy to mis-trigger); holding for
        // HoldToClearMs sweeps a translucent red fill across the button and only then clears the console.
        // Clear 为*长按清空*按钮：轻点无效（点击太易误触）；按住 HoldToClearMs 会有半透明红色填充扫过按钮，满后才清空 Console。
        private VisualElement BuildClearButton()
        {
            // A wrapper hosts the real Button (kept so it themes/measures like the other toolbar buttons) plus the fill.
            // The fill must be a *sibling*, NOT a child of the Button: Yoga skips a TextElement's text-measure once it has
            // children, collapsing the button to its padding — so the overlay lives on the wrapper instead.
            // wrapper 承载真正的 Button（保持与其它工具栏按钮一致的主题/测量）与填充条。填充条必须是按钮的*兄弟*而非子元素：
            // 一旦 TextElement 有子元素，Yoga 就跳过其文字测量，按钮会塌缩成只剩 padding——故覆盖层挂在 wrapper 上。
            var wrapper = new VisualElement();
            wrapper.style.position = Position.Relative; // anchor for the absolute fill. 绝对定位填充条的锚点。
            wrapper.style.overflow = Overflow.Hidden;   // clip the fill to the button box. 将填充裁剪到按钮框内。
            wrapper.style.flexShrink = 0;
            SetMargin(wrapper, 2); // here rather than on the button, so the fill aligns to it. 外边距放在这里而不是按钮上，使填充条对齐按钮框。

            Button clear = MakeButton(ClearText, null, "debugx-clear"); // no click Action — clearing is driven by the hold below. 无点击动作——清空由下方长按驱动。
            SetMargin(clear, 0);
            wrapper.Add(clear);

            // Progress fill: an absolutely-positioned overlay stretched to the button's height, its width driven 0→100%
            // while held. pickingMode = Ignore so it never intercepts the pointer. Added after the button → drawn on top;
            // translucent, so "Clear" reads through it. 进度填充：绝对定位覆盖层，撑满按钮高度，按住时宽度 0→100%；pickingMode =
            // Ignore 不拦截指针；在按钮之后添加 → 绘制在其上；半透明，"Clear" 文字可透出。
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.position = Position.Absolute;
            fill.style.left = 0;
            fill.style.top = 0;
            fill.style.bottom = 0;
            fill.style.width = Length.Percent(0f);
            fill.style.backgroundColor = DebugxRuntimeConsoleStyle.HoldFillColor;
            wrapper.Add(fill);

            // Registered in the trickle-down (capture) phase so they run BEFORE the Button's built-in Clickable, which
            // handles pointer events in the target/bubble phase and may stop their propagation. The Clickable also captures
            // the pointer on down, so PointerLeave won't fire mid-hold; release (PointerUp) is the reliable cancel, with
            // Leave/Cancel as best-effort safety nets. 在捕获阶段注册，确保先于按钮内置 Clickable（在目标/冒泡阶段处理指针、可能
            // 中止其传播）执行。Clickable 还会在按下时捕获指针，故按住途中不触发 PointerLeave；松手（PointerUp）为可靠取消，Leave/Cancel 兜底。
            clear.RegisterCallback<PointerDownEvent>(OnClearPointerDown, TrickleDown.TrickleDown);
            clear.RegisterCallback<PointerUpEvent>(_ => CancelClearHold(), TrickleDown.TrickleDown);
            clear.RegisterCallback<PointerLeaveEvent>(_ => CancelClearHold(), TrickleDown.TrickleDown);
            clear.RegisterCallback<PointerCancelEvent>(_ => CancelClearHold(), TrickleDown.TrickleDown);

            _clearButton = clear;
            _clearFill = fill;
            return wrapper;
        }

        private void OnClearPointerDown(PointerDownEvent evt)
        {
            if (evt.button > 0) return; // ignore right/middle mouse; left mouse (0) and touch pass. 忽略右/中键；左键(0)与触屏放行。
            if (_clearButton == null || _clearFill == null) return;
            _clearHoldStartMs = -1; // captured from TimerState.now on the first tick, to measure in panel time. 首帧从 TimerState.now 取起点，用面板时间度量。
            _clearHintReset?.Pause();
            _clearButton.text = HoldText;
            _clearHoldTick?.Pause();
            _clearHoldTick = _clearButton.schedule.Execute(OnClearHoldTick).Every(16);
        }

        private void OnClearHoldTick(TimerState state)
        {
            if (_clearHoldStartMs < 0) _clearHoldStartMs = state.now;
            float ratio = Mathf.Clamp01((state.now - _clearHoldStartMs) / (float)HoldToClearMs);
            _clearFill.style.width = Length.Percent(ratio * 100f);
            if (ratio >= 1f)
            {
                CancelClearHold();
                _clearButton.text = ClearText;
                ClearConsole();
            }
        }

        private void CancelClearHold()
        {
            if (_clearHoldTick == null) return; // the pointer only passed by. 指针只是经过。
            _clearHoldTick.Pause();
            _clearHoldTick = null;
            _clearHintReset = _clearButton.schedule.Execute(() => _clearButton.text = ClearText);
            _clearHintReset.ExecuteLater(1000);
            if (_clearFill != null) _clearFill.style.width = Length.Percent(0f);
        }

        private void ClearConsole()
        {
            if (_store == null) return;
            _store.Clear();
            ClearListSelection();
            _stickToBottom = true; // a just-cleared (empty) list should resume tail-following newest logs. 刚清空的（空）列表应恢复尾随最新日志。
            ForceRefresh();
        }

        // Ctrl/Cmd+C on the focused list copies the selected entries WITH their stacks; adding Shift copies the message
        // only. Mirrors the Editor Console. Desktop-only (no keyboard on touch). 焦点在列表上时 Ctrl/Cmd+C 复制选中条目
        //（含堆栈）；加 Shift 仅复制消息。对齐 Editor 版。仅桌面端（触屏无键盘）。
        private void OnListKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.C && (evt.ctrlKey || evt.commandKey))
            {
                CopyEntries(GetSelectedEntries(), withStack: !evt.shiftKey);
                evt.StopPropagation();
            }
        }

        // Copy-all (nothing selected) takes at most this many of the newest rows: formatting thousands of entries (each
        // stack parsed) stalls a device, and Android's clipboard takes about 1 MB at most.
        // “复制全部”（未选中时）最多取最新的这么多行：格式化上千条（逐条解析堆栈）会让真机卡顿，Android 剪贴板单次也只能放约 1 MB。
        private const int CopyAllMaxRows = 200;

        private void CopyLatest(Button button)
        {
            // Not _rows, which stays as it was while the list is scrolled up. Left dirty, so that the list still catches up later.
            // 不用 _rows：列表上翻时它停在旧内容。留着脏标记，之后列表照样会补刷。
            _store.TryRebuildView();
            IReadOnlyList<CollapsedRow> rows = _store.Rows;
            _store.MarkViewDirty();
            int start = Math.Max(0, rows.Count - CopyAllMaxRows);
            var latest = new List<DebugxLogEntry>();
            for (int i = start; i < rows.Count; i++) latest.Add(rows[i].Entry);
            CopyEntries(latest, withStack: true);
            Flash(button, start > 0 ? $"Copied {latest.Count}/{rows.Count}" : $"Copied {latest.Count}");
        }

        // Show on the button for a moment that the click did something. 在按钮上短暂显示这一下起了作用。
        private static void Flash(Button button, string text)
        {
            if (button.userData != null) return; // still showing. 还在显示。
            string normal = button.text;
            button.userData = normal;
            button.text = text;
            SetActive(button, true);
            button.schedule.Execute(() =>
            {
                button.userData = null;
                button.text = normal;
                SetActive(button, false);
            }).ExecuteLater(1500);
        }

        private List<DebugxLogEntry> GetSelectedEntries()
        {
            var list = new List<DebugxLogEntry>();
            if (_listView == null) return list;
            var indices = new List<int>(_listView.selectedIndices);
            indices.Sort(); // copy in visible order regardless of click order. 无论点击顺序，按可见顺序复制。
            foreach (int i in indices)
                if (i >= 0 && i < _rows.Count) list.Add(_rows[i].Entry);
            return list;
        }

        // Same clipboard format as the Editor Console (shared ConsoleTextUtil). GUIUtility.systemCopyBuffer works at runtime.
        // 与 Editor 版 Console 相同的剪贴板格式（共享的 ConsoleTextUtil）。GUIUtility.systemCopyBuffer 运行时可用。
        private static void CopyEntries(List<DebugxLogEntry> entries, bool withStack)
        {
            if (entries == null || entries.Count == 0) return;
            ConsoleTextUtil.Copy(ConsoleTextUtil.FormatEntriesForCopy(entries, withStack));
        }

        private void SetNetTag(NetTagFilterMode mode)
        {
            _criteria.NetTagMode = mode;
            OnCriteriaChanged();
        }

        // ---------- Helpers ----------

        private static Color SeverityColor(LogType type)
        {
            switch (LogStatistics.SeverityOf(type))
            {
                case LogSeverity.Warning: return DebugxRuntimeConsoleStyle.WarnColor;
                case LogSeverity.Error: return DebugxRuntimeConsoleStyle.ErrorColor;
                default: return DebugxRuntimeConsoleStyle.LogColor;
            }
        }

        // Load the icon set once from Resources. _useIconRows gates the row/count-button icon path — off when any severity
        // icon is missing, so the Console degrades to color bars/text instead of blank gaps.
        // 从 Resources 加载图标集一次。_useIconRows 控制行/计数按钮的图标路径——任一严重级别图标缺失时关闭，使 Console 降级为
        // 色条/文字而非留空。
        private void EnsureIconsLoaded()
        {
            if (_iconsLoaded) return;
            _iconsLoaded = true;
            _iconLog = Resources.Load<Texture2D>(DebugxRuntimeConsoleStyle.IconInfoResource);
            _iconWarn = Resources.Load<Texture2D>(DebugxRuntimeConsoleStyle.IconWarningResource);
            _iconError = Resources.Load<Texture2D>(DebugxRuntimeConsoleStyle.IconErrorResource);
            _iconArticle = Resources.Load<Texture2D>(DebugxRuntimeConsoleStyle.IconArticleResource);
            _useIconRows = _iconLog != null && _iconWarn != null && _iconError != null;
        }

        private Texture2D SeverityIcon(LogType type)
        {
            switch (LogStatistics.SeverityOf(type))
            {
                case LogSeverity.Warning: return _iconWarn;
                case LogSeverity.Error: return _iconError;
                default: return _iconLog;
            }
        }

        // Wrap the active search's matches with a <mark> highlight (hits are found by the shared ConsoleListUtil.FindHits, the
        // same rule the Editor Console uses).
        // 给当前搜索命中套上 <mark> 高亮（命中由共享的 ConsoleListUtil.FindHits 查找，与 Editor 版 Console 规则相同）。
        private string ApplySearchHighlight(string richText) =>
            ConsoleListUtil.FindHits(richText, _store.Filter, s_hitStarts, s_hitLengths, s_richIndex) == null
                ? richText
                : MarkHits(richText, ConsoleListUtil.SearchHighlightHex);

        // A native-Console-style count button: severity icon + a count label, toggling that type's filter. Falls back to
        // a color-tinted number when the icon is missing. Mirrors the Editor Console's MakeCountButton.
        // 原生 Console 风格的计数按钮：严重级别图标 + 计数标签，点击切换该类型过滤。图标缺失时回退为彩色数字。对齐 Editor
        // 版的 MakeCountButton。
        private VisualElement BuildCountButton(Texture2D icon, Color fallbackColor, out Label countLabel, Action toggle)
        {
            var btn = new VisualElement();
            StyleButton(btn);
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.paddingLeft = btn.style.paddingRight = 4;
            if (icon != null) btn.Add(MakeIcon(icon, DebugxRuntimeConsoleStyle.CountIconSize, DebugxRuntimeConsoleStyle.CountIconMarginRight));

            countLabel = new Label("0");
            countLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            countLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            // No glyph → color the number by severity so the type stays readable. 无图标 → 用严重级别色标注数字，保留类型可读性。
            if (icon == null) countLabel.style.color = fallbackColor;
            btn.Add(countLabel);

            btn.RegisterCallback<ClickEvent>(_ =>
            {
                toggle();
                OnCriteriaChanged();
            });
            return btn;
        }

        private static void SetActiveOpacity(VisualElement el, bool active)
        {
            if (el != null) el.style.opacity = active ? 1f : DebugxRuntimeConsoleStyle.InactiveOpacity;
        }

        private static void SetBorder(VisualElement el, Color color, float w)
        {
            el.style.borderLeftWidth = w;
            el.style.borderRightWidth = w;
            el.style.borderTopWidth = w;
            el.style.borderBottomWidth = w;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
        }

        private static void SetActive(VisualElement button, bool on) => button.style.backgroundColor =
            on ? DebugxRuntimeConsoleStyle.ActiveButtonBg : DebugxRuntimeConsoleStyle.ButtonBg;

        private static void Stretch(VisualElement el)
        {
            el.style.position = Position.Absolute;
            el.style.left = el.style.right = el.style.top = el.style.bottom = 0;
        }

        private static void SetMargin(VisualElement el, float margin) =>
            el.style.marginLeft = el.style.marginRight = el.style.marginTop = el.style.marginBottom = margin;

        private static void SetRadius(VisualElement el, float radius) =>
            el.style.borderTopLeftRadius = el.style.borderTopRightRadius =
                el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = radius;

        private static Image MakeIcon(Texture2D texture, float size, float marginRight)
        {
            var icon = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.style.width = icon.style.height = size;
            icon.style.marginRight = marginRight;
            icon.style.flexShrink = 0;
            return icon;
        }

        private float _buttonHeight = DebugxRuntimeConsoleStyle.ButtonHeight; // see ApplyToolbarLayout. 见 ApplyToolbarLayout。

        private Button MakeButton(string text, Action onClick, string name = null)
        {
            var button = new Button(onClick) { text = text, name = name };
            StyleButton(button);
            return button;
        }

        private void StyleButton(VisualElement b)
        {
            b.AddToClassList(ButtonClass);
            SetMargin(b, 2);
            b.style.height = _buttonHeight;
            b.style.flexShrink = 0;
            b.style.paddingLeft = b.style.paddingRight = 7;
            b.style.paddingTop = b.style.paddingBottom = 0;
            SetBorder(b, Color.clear, 0);
            SetRadius(b, 3);
            b.style.color = DebugxRuntimeConsoleStyle.TextColor;
            b.style.backgroundColor = DebugxRuntimeConsoleStyle.ButtonBg; // dark fill so light text is legible. 深色底，使浅色文字清晰。
            b.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        // A check box with its text; a press anywhere on the row counts. The built-in label reserves a wide minimum width that
        // pushes the box far from the text, so the text goes next to the box instead.
        // 带文字的勾选框，点整行都算。内置 label 会预留很宽的最小宽度，把勾选框推得离文字很远，所以文字放在勾选框旁边。
        private static Toggle MakeCheck(string text, bool value, Action<bool> onChange, Color? swatch = null)
        {
            var toggle = new Toggle();
            toggle.SetValueWithoutNotify(value);
            SetMargin(toggle, 0);
            toggle.style.minHeight = DebugxRuntimeConsoleStyle.PopupRowHeight;
            toggle.style.paddingLeft = toggle.style.paddingRight = 8;
            toggle.style.flexGrow = 1;
            toggle.style.flexShrink = 1;
            toggle.style.minWidth = 0;
            toggle.RegisterValueChangedCallback(evt => onChange(evt.newValue));

            VisualElement input = toggle.Q(className: Toggle.inputUssClassName);
            input.style.alignItems = Align.Center;
            input.style.flexGrow = 1;
            if (swatch != null)
            {
                var square = new VisualElement { pickingMode = PickingMode.Ignore };
                square.style.width = square.style.height = 10;
                square.style.marginLeft = 7;
                square.style.flexShrink = 0;
                square.style.backgroundColor = ConsoleColorUtil.MemberSwatch(swatch.Value, true);
                input.Add(square);
            }
            Label label = MakeText(text);
            label.pickingMode = PickingMode.Ignore;
            label.style.marginLeft = 7;
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.flexBasis = 0;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            input.Add(label);
            return toggle;
        }

        private static Label MakeText(string text)
        {
            var label = new Label(text) { enableRichText = false, parseEscapeSequences = false };
            label.style.color = DebugxRuntimeConsoleStyle.TextColor;
            return label;
        }

        // Scratch for the highlighting (UI thread only). 高亮用的临时表（仅 UI 线程）。
        private static readonly List<int> s_hitStarts = new List<int>();
        private static readonly List<int> s_hitLengths = new List<int>();
        private static readonly List<int> s_richIndex = new List<int>();

        /// <summary>
        /// Return <paramref name="richText"/> with the active search's matches wrapped in a &lt;mark=#hex&gt; highlight.
        /// The search matches the VISIBLE text (<see cref="ConsoleListUtil.FindHits"/>), so each match is spliced at its mapped
        /// rich-text position. &lt;mark&gt; only paints a background, so member &lt;color&gt; foregrounds survive. No-op when the
        /// search is empty, a regex, or matches nothing — the input is returned unchanged, so the caller can wrap every row
        /// unconditionally.
        /// 返回把当前搜索命中套上 &lt;mark=#hex&gt; 高亮后的 <paramref name="richText"/>。搜索匹配的是可见文本
        /// （<see cref="ConsoleListUtil.FindHits"/>），故每个命中按映射回富文本的位置拼入。&lt;mark&gt; 只画背景，故成员 &lt;color&gt;
        /// 前景色得以保留。搜索为空、为正则或无命中时不处理——原样返回，故调用方可无条件地对每一行套用。
        /// </summary>
        /// <param name="richText">The rich text to highlight. 待高亮的富文本。</param>
        /// <param name="query">The active search query. 当前搜索查询。</param>
        /// <param name="highlightHex">RRGGBBAA hex for the &lt;mark&gt; background (no leading '#'). &lt;mark&gt; 背景的 RRGGBBAA 十六进制（不含 '#'）。</param>
        public static string Apply(string richText, SearchQuery query, string highlightHex)
        {
            if (ConsoleListUtil.FindHits(richText, query, s_hitStarts, s_richIndex) == null) return richText;
            s_hitLengths.Clear();
            for (int i = 0; i < s_hitStarts.Count; i++) s_hitLengths.Add(query.Text.Length);
            return MarkHits(richText, highlightHex);
        }

        // Splice the <mark> tags around the hits in the scratch lists. 在临时表里的各处命中两侧拼入 <mark> 标签。
        private static string MarkHits(string richText, string highlightHex)
        {
            string open = "<mark=#" + highlightHex + ">";
            var outSb = new StringBuilder(richText.Length + 16);
            int cursor = 0; // how far into richText we've copied; hits don't overlap, so it never passes the next one. 已复制到 richText 的位置；命中不重叠，故不会越过下一个命中。
            for (int i = 0; i < s_hitStarts.Count; i++)
            {
                int ro = s_richIndex[s_hitStarts[i]], rc = s_richIndex[s_hitStarts[i] + s_hitLengths[i]];
                outSb.Append(richText, cursor, ro - cursor).Append(open).Append(richText, ro, rc - ro).Append("</mark>");
                cursor = rc;
            }
            return outSb.Append(richText, cursor, richText.Length - cursor).ToString();
        }
    }
}

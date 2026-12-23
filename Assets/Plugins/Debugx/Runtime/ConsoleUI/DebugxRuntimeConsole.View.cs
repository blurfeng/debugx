using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — the UIToolkit view. Builds the panel (toolbar + search + list/detail split) with plain runtime
    /// controls only (the Editor's Toolbar* controls live in UnityEditor.UIElements and are unavailable here), binds the
    /// shared <see cref="DebugxLogStore"/> rows, and refreshes on demand. Kept in a partial file so the MonoBehaviour
    /// lifecycle half stays focused.
    /// 运行时 Console —— UIToolkit 视图。仅用纯运行时控件构建面板（工具栏 + 搜索 + 列表/详情双栏）——Editor 的 Toolbar*
    /// 控件位于 UnityEditor.UIElements，此处不可用；绑定共享 <see cref="DebugxLogStore"/> 的行并按需刷新。拆到 partial
    /// 文件让 MonoBehaviour 生命周期那半保持聚焦。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        // Name tag on each list row's root element, so a pointer-down can tell a row click from an empty-area click by
        // walking up from the event target (see OnListPointerDown). 每个列表行根元素的名字标签，使指针按下时可从事件目标
        // 向上回溯来区分行点击与空白区点击（见 OnListPointerDown）。
        private const string RowName = "debugx-row";

        private VisualElement _openButton;
        private VisualElement _panelRoot;
        private ListView _listView;
        private Label _detailMessage;
        private VisualElement _stackContainer;
        private TextField _searchField;
        private Label _searchHint; // why the search regex is not in use, under the search row. 搜索正则为何没有生效，显示在搜索行下方。
        private SearchError _shownSearchError; // the filter's state the hint was last updated for. 提示上次更新时过滤器的状态。
        private Button _copyButton; // shows how many rows a capped Copy-all took (see CopySelected). 显示有上限的“复制全部”复制了多少行（见 CopySelected）。
        // Centered "No results for …" overlay shown over the list when an active search matches nothing.
        // 搜索有内容但无匹配时，覆盖在列表上居中显示的 “No results for …” 提示。
        private Label _noResultsLabel;

        private VisualElement _logButton, _warnButton, _errorButton;
        private Label _logCount, _warnCount, _errorCount;
        private Button _netButton;

        // Severity icon set + branding icon, loaded once from Resources. Null when a file is missing → graceful fallback
        // to color-bar rows / colored count text. 严重级别图标集 + 品牌图标，从 Resources 加载一次。文件缺失时为 null →
        // 优雅回退到色条行 / 彩色计数文字。
        private Texture2D _iconLog, _iconWarn, _iconError, _iconArticle;
        private bool _iconsLoaded;
        private bool _useIconRows;

        private ScrollView _listScroll;
        private bool _stickToBottom = true; // auto-scroll to newest only while the list is at the bottom. 仅当列表贴底时自动滚到最新。
        private float _lastScrollValue;
        private bool _showTimestamp = true;  // optional timestamp column (default ON), toggled by the "Time" toolbar toggle. 可选时间戳列（默认开启），由 “Time” 工具栏开关切换。
        private int _selectedIndex = -1;

        // Hold-to-clear state: a quick tap on Clear does nothing (guards against accidental clears); holding for
        // HoldToClearMs fills _clearFill 0→100% across the button, then clears. The repeating tick is paused on release.
        // 长按清空状态：轻点 Clear 无效（防误触）；按住 HoldToClearMs 会让 _clearFill 在按钮上 0→100% 填充后清空。松手即暂停重复计时。
        private const long HoldToClearMs = 1000;
        private Button _clearButton;
        private VisualElement _clearFill;
        private IVisualElementScheduledItem _clearHoldTick;
        private long _clearHoldStartMs = -1;

        // ---------- Build ----------

        private void BuildUI(VisualElement root)
        {
            EnsureIconsLoaded();

            // Let clicks pass through the (empty) root to the game; only interactive children capture input, so the game
            // still receives touches/clicks while the console is hidden. Children remain pickable despite the parent.
            // 让点击穿透（空的）根节点到游戏；仅交互子元素捕获输入，故 Console 隐藏时游戏仍接收触摸/点击。父级 Ignore 不影响子元素可拾取。
            root.pickingMode = PickingMode.Ignore;

            _extras.Clear();
            _safeRoot = new VisualElement { pickingMode = PickingMode.Ignore };
            _safeRoot.style.position = Position.Absolute;
            _screenSize = default; // apply the safe area to this new element. 让安全区作用到这个新元素上。
            root.Add(_safeRoot);
            UpdateSafeArea();

            _openButton = BuildOpenButton();
            _safeRoot.Add(_openButton);

            _panelRoot = BuildPanel();
            _safeRoot.Add(_panelRoot);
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
            var panel = new VisualElement();
            panel.style.position = Position.Absolute; // placed and sized by ApplyMaximized. 位置与大小由 ApplyMaximized 设置。
            // No fixed minimum width: at phone DPIs the screen can be under 320 logical px wide (the toolbar folds instead).
            // 不设固定最小宽度：在手机 DPI 下屏幕逻辑宽度可能不足 320（工具栏会收起一部分）。
            panel.style.backgroundColor = DebugxRuntimeConsoleStyle.PanelBg;
            panel.style.flexDirection = FlexDirection.Column;
            panel.style.overflow = Overflow.Hidden; // clip any stray child overflow so nothing spills past the panel/window. 裁剪子元素溢出，杜绝越出面板/窗口。
            SetBorder(panel, DebugxRuntimeConsoleStyle.BorderColor, 1);

            panel.Add(BuildToolbar());
            panel.Add(BuildSearchRow());
            panel.Add(BuildSearchHint());

            // Manual vertical layout instead of TwoPaneSplitView: the split view's drag handle uses a resize cursor,
            // which at runtime spams "Runtime cursors other than the default cursor need to be defined using a texture".
            // List fills the remaining space; the detail/stack pane is a fixed-height bottom strip.
            // 用手写竖向布局代替 TwoPaneSplitView：分栏的拖拽手柄用 resize 光标，运行时会刷屏 “Runtime cursors ... 需要用贴图定义”。
            // 列表填充剩余空间；详情/堆栈为固定高度的底栏。
            VisualElement listPane = BuildListPane();
            listPane.style.flexGrow = 1;

            var divider = new VisualElement();
            divider.style.height = 1;
            divider.style.flexShrink = 0;
            divider.style.backgroundColor = DebugxRuntimeConsoleStyle.BorderColor;

            VisualElement detailPane = BuildDetailPane();
            var detailArea = new VisualElement { name = "debugx-detail" };
            detailArea.style.flexGrow = 0;
            detailArea.style.flexShrink = 0;
            detailArea.style.height = Length.Percent(DebugxRuntimeConsoleStyle.DetailPaneHeightPercent);
            detailArea.Add(detailPane);

            Button closeDetail = BuildCloseButton(ClearListSelection);
            closeDetail.style.position = Position.Absolute;
            closeDetail.style.top = 2;
            closeDetail.style.right = 24; // left of the scrollbar. 在滚动条左侧。
            detailArea.Add(closeDetail);

            _detailPane = detailArea;
            _detailDivider = divider;
            _detailClose = closeDetail;
            _hasDetail = false;

            panel.Add(listPane);
            panel.Add(divider);
            panel.Add(detailArea);

            // Maximize and close (×) pinned to the panel's top-right corner, above everything but the popups.
            // 最大化与关闭（×）钉在面板右上角，置于除弹层外的所有内容之上。
            var corner = new VisualElement();
            corner.style.position = Position.Absolute;
            corner.style.top = 2;
            corner.style.right = 2;
            corner.style.flexDirection = FlexDirection.Row;
            corner.Add(BuildMaximizeButton());
            corner.Add(BuildCloseButton(() => SetPanelVisible(false)));
            panel.Add(corner);
            // Their size follows the theme, so the toolbar leaves whatever room they actually take.
            // 它们的尺寸随主题而定，工具栏按实际占用让出位置。
            corner.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                _cornerWidth = evt.newRect.width;
                ApplyToolbarLayout();
            });

            // Filter / source popups overlay the panel (hidden until their toolbar buttons open them). Added last: on a tiny panel
            // they reach the corner, and pressing a popup's own × must not close the console.
            // 过滤 / 源头弹层覆盖在面板上（隐藏，直到各自工具栏按钮打开）。最后添加：很小的面板上它们会伸到右上角，点弹层自己的 × 不能把 Console 关掉。
            panel.Add(BuildMemberPopup());
            panel.Add(BuildSourcePopup());

            _panelRoot = panel;
            ApplyMaximized();
            panel.RegisterCallback<GeometryChangedEvent>(OnPanelGeometryChanged);
            return panel;
        }

        private VisualElement BuildToolbar()
        {
            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.flexWrap = Wrap.Wrap; // wrap to a new line instead of overflowing the panel at narrow widths. 窄宽时换行而非溢出面板。
            bar.style.alignItems = Align.Center;
            bar.style.backgroundColor = DebugxRuntimeConsoleStyle.ToolbarBg;
            bar.style.paddingLeft = 4;
            bar.style.paddingRight = 4;
            bar.style.paddingTop = 2;
            bar.style.paddingBottom = 2;

            var title = new Label("Debugx Console");
            title.style.color = DebugxRuntimeConsoleStyle.TextColor;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginRight = 8;
            bar.Add(title);
            _toolbarTitle = title;

            bar.Add(BuildClearButton());

            // Copy the selected entries (message + stack) to the system clipboard (see CopySelected). GUIUtility.systemCopyBuffer
            // works at runtime.
            // 复制选中条目（消息 + 堆栈）到系统剪贴板（见 CopySelected）。GUIUtility.systemCopyBuffer 在运行时可用。
            _copyButton = new Button(CopySelected) { text = "Copy" };
            StyleToolbarButton(_copyButton);
            bar.Add(_copyButton);

            // The counts wrap as one group; ApplyToolbarLayout moves it before "More" on a narrow panel.
            // 计数作为一组换行；窄面板上 ApplyToolbarLayout 把它移到 “More” 之前。
            _countGroup = new VisualElement();
            _countGroup.style.flexDirection = FlexDirection.Row;
            bar.Add(_countGroup);

            _moreButton = new Button(ToggleMore) { name = "debugx-more", text = "More" };
            StyleToolbarButton(_moreButton);
            Show(_moreButton, false);
            bar.Add(_moreButton);

            void AddExtra(VisualElement element)
            {
                bar.Add(element);
                _extras.Add(element);
            }

            // Capture the toggle to sync its initial checkbox to the persisted/default state (see LoadViewPrefs); without
            // this, BuildCheckToggle starts unchecked regardless of _store.CollapseMode. 捕获 Toggle 以把初始勾选同步到
            // 持久化/默认状态（见 LoadViewPrefs）；否则 BuildCheckToggle 一律起始未勾，无视 _store.CollapseMode。
            AddExtra(BuildCheckToggle("Collapse", out var collapseToggle, evt =>
            {
                _store.CollapseMode = evt.newValue ? LogCollapser.Mode.ByMemberAndMessage : LogCollapser.Mode.Off;
                ForceRefresh();
            }));
            collapseToggle.SetValueWithoutNotify(_store.CollapseMode != LogCollapser.Mode.Off);

            AddExtra(BuildCheckToggle("Debugx Only", out var debugxOnlyToggle, evt =>
            {
                _criteria.OnlyDebugx = evt.newValue;
                OnCriteriaChanged();
            }));
            debugxOnlyToggle.SetValueWithoutNotify(_criteria.OnlyDebugx);

            // Member (Debugx category) filter — opens a custom popup (BuildMemberPopup, added to the panel). 成员（Debugx 分类）过滤——打开自建弹层（BuildMemberPopup，挂在面板上）。
            AddExtra(BuildMemberButton());

            // Runtime SOURCE switches (B8) — a separate popup; these change actual printing, not just the view. 运行时源头开关（B8）——独立弹层；改的是真实打印，非视图过滤。
            AddExtra(BuildSourceButton());

            // No flex spacer here: with flexWrap the toolbar items simply flow left-to-right and wrap; a growing spacer
            // would shove the right-hand group onto its own line with a large gap. 不放弹性占位：换行布局下让条目自左向右排并换行；撑开占位会把右侧组挤到独立一行、留大空隙。

            // Optional timestamp column (display-only toggle; rebind the visible rows, no filter change).
            // 可选时间戳列（纯显示开关；重绑可见行，不改过滤）。
            // Initialize the checkbox to the field default (ON) without firing the callback, so the toggle state matches
            // the already-shown timestamp column. 用字段默认值（开启）初始化勾选框且不触发回调，使勾选状态与已显示的时间戳列一致。
            AddExtra(BuildCheckToggle("Time", out var timeToggle, evt =>
            {
                _showTimestamp = evt.newValue;
                _listView.RefreshItems();
            }));
            timeToggle.SetValueWithoutNotify(_showTimestamp);

            // Net-tag filter (B7): a compact cycle button All -> Server -> Client. netTag 过滤（B7）：紧凑的循环按钮 全部→Server→Client。
            _netButton = new Button(CycleNetTag) { text = "Net: All" };
            StyleToolbarButton(_netButton);
            UpdateNetButtonText(); // reflect the persisted/default net-tag mode. 反映持久化/默认的网络标签模式。
            AddExtra(_netButton);

            _logButton = BuildCountButton(_iconLog, DebugxRuntimeConsoleStyle.LogColor, out _logCount, () =>
            {
                _criteria.ShowLog = !_criteria.ShowLog;
                UpdateCountButtonStates();
                OnCriteriaChanged();
            });
            _warnButton = BuildCountButton(_iconWarn, DebugxRuntimeConsoleStyle.WarnColor, out _warnCount, () =>
            {
                _criteria.ShowWarning = !_criteria.ShowWarning;
                UpdateCountButtonStates();
                OnCriteriaChanged();
            });
            _errorButton = BuildCountButton(_iconError, DebugxRuntimeConsoleStyle.ErrorColor, out _errorCount, () =>
            {
                _criteria.ShowError = !_criteria.ShowError;
                UpdateCountButtonStates();
                OnCriteriaChanged();
            });
            _countGroup.Add(_logButton);
            _countGroup.Add(_warnButton);
            _countGroup.Add(_errorButton);
            _countGroup.BringToFront();

            return bar;
        }

        private VisualElement BuildSearchRow()
        {
            var container = new VisualElement();
            container.style.flexDirection = FlexDirection.Row;
            container.style.alignItems = Align.Center;
            container.style.paddingLeft = 4;
            container.style.paddingRight = 4;
            container.style.paddingTop = 2;
            container.style.paddingBottom = 2;
            container.style.overflow = Overflow.Hidden; // never let the field push past the panel width. 不让输入框撑破面板宽度。

            var label = new Label("Search");
            label.style.color = DebugxRuntimeConsoleStyle.TextColor;
            label.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            label.style.flexShrink = 0;
            label.style.marginRight = 6;
            container.Add(label);

            _searchField = new TextField();
            // A panel rebuilt after the GameObject was re-enabled (see OnDisable) shows the search still in effect.
            // GameObject 重新启用后重建的面板（见 OnDisable）要显示仍在生效的搜索词。
            _searchField.SetValueWithoutNotify(_criteria.Search.Text ?? string.Empty);
            _searchField.style.flexGrow = 1;
            _searchField.style.flexShrink = 1;
            _searchField.style.minWidth = 40; // shrink instead of overflowing on narrow panels. 窄面板时收缩而非溢出。
            _searchField.RegisterValueChangedCallback(evt =>
            {
                _criteria.Search.Text = evt.newValue;
                OnCriteriaChanged();
            });
            container.Add(_searchField);

            // Regex, match case, search stack traces; dimmed while off, like the count buttons.
            // 正则、区分大小写、搜索堆栈；关闭时变暗，与计数按钮一致。
            void AddOption(Button option)
            {
                container.Add(option);
                _extras.Add(option);
            }

            AddOption(BuildSearchOption(".*", () => _criteria.Search.UseRegex, on => _criteria.Search.UseRegex = on));
            AddOption(BuildSearchOption("Aa", () => _criteria.Search.CaseSensitive, on => _criteria.Search.CaseSensitive = on));
            AddOption(BuildSearchOption("Stack", () => _criteria.Search.SearchStackTrace, on => _criteria.Search.SearchStackTrace = on));
            return container;
        }

        private Button BuildSearchOption(string text, Func<bool> get, Action<bool> set)
        {
            var btn = new Button { text = text };
            StyleToolbarButton(btn);
            btn.style.flexShrink = 0; // the field gives way instead. 由输入框让出宽度。
            SetActiveOpacity(btn, get());
            btn.clicked += () =>
            {
                set(!get());
                SetActiveOpacity(btn, get());
                OnCriteriaChanged();
            };
            return btn;
        }

        private VisualElement BuildSearchHint()
        {
            _searchHint = new Label { enableRichText = false, parseEscapeSequences = false }; // quotes the regex. 会引用正则原文。
            _searchHint.style.color = DebugxRuntimeConsoleStyle.ErrorColor;
            _searchHint.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            _searchHint.style.whiteSpace = WhiteSpace.Normal;
            _searchHint.style.flexShrink = 0;
            _searchHint.style.paddingLeft = 4;
            _searchHint.style.paddingRight = 4;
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
            _searchHint.style.display = ok ? DisplayStyle.None : DisplayStyle.Flex;
            _searchField.Q(TextField.textInputUssName).style.color = ok
                ? new StyleColor(StyleKeyword.Null)
                : DebugxRuntimeConsoleStyle.ErrorColor;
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
            wrapper.Add(_listView);

            _noResultsLabel = new Label { enableRichText = false, parseEscapeSequences = false, pickingMode = PickingMode.Ignore };
            _noResultsLabel.style.position = Position.Absolute;
            _noResultsLabel.style.left = 0;
            _noResultsLabel.style.right = 0;
            _noResultsLabel.style.top = 0;
            _noResultsLabel.style.bottom = 0;
            _noResultsLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _noResultsLabel.style.color = DebugxRuntimeConsoleStyle.HintColor;
            _noResultsLabel.style.fontSize = ConsoleListUtil.NoResultsFontSize;
            _noResultsLabel.style.display = DisplayStyle.None;
            wrapper.Add(_noResultsLabel);
            wrapper.Add(BuildNewBelowButton());

            return wrapper;
        }

        private VisualElement MakeRow()
        {
            var row = new VisualElement { name = RowName }; // tagged so OnListPointerDown can distinguish row vs empty clicks. 打标签，供 OnListPointerDown 区分行/空白点击。
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 4;
            row.style.paddingRight = 4;

            // Severity indicator: an info/warning/error icon when the icon set loaded, else a thin color bar fallback
            // (runtime fonts may lack symbol glyphs, and the icons ship as Resources). Both are built; BindRow shows one.
            // 严重级别指示：图标集已加载时用 info/warning/error 图标，否则回退为细色条（运行时字体可能缺符号字形，图标随
            // Resources 分发）。两者都构建，由 BindRow 择一显示。
            var sev = new VisualElement { name = "sevbar" };
            sev.style.width = DebugxRuntimeConsoleStyle.SeverityBarWidth;
            sev.style.flexShrink = 0;
            sev.style.marginRight = 6;
            sev.style.alignSelf = Align.Stretch;
            sev.style.display = _useIconRows ? DisplayStyle.None : DisplayStyle.Flex;

            var sevIcon = new Image { name = "sevicon", scaleMode = ScaleMode.ScaleToFit };
            sevIcon.style.width = DebugxRuntimeConsoleStyle.RowIconSize;
            sevIcon.style.height = DebugxRuntimeConsoleStyle.RowIconSize;
            sevIcon.style.marginRight = DebugxRuntimeConsoleStyle.RowIconMarginRight;
            sevIcon.style.flexShrink = 0;
            sevIcon.style.display = _useIconRows ? DisplayStyle.Flex : DisplayStyle.None;

            // Optional timestamp column, shown/hidden per BindRow by the "Time" toggle. 可选时间戳列，由 BindRow 按 “Time” 开关显隐。
            var time = new Label { name = "time" };
            time.style.width = DebugxRuntimeConsoleStyle.TimestampWidth;
            time.style.flexShrink = 0;
            time.style.color = DebugxRuntimeConsoleStyle.TimestampColor;
            time.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            time.style.unityTextAlign = TextAnchor.MiddleLeft;
            time.style.display = DisplayStyle.None;

            // Net tag badge (S/C), shown only when the entry carries a Server/Client tag. 网络标签徽标（S/C），仅当条目带 Server/Client 标签时显示。
            var net = new Label { name = "net" };
            net.style.flexShrink = 0;
            net.style.minWidth = 16;
            net.style.marginRight = 4;
            net.style.unityTextAlign = TextAnchor.MiddleCenter;
            net.style.unityFontStyleAndWeight = FontStyle.Bold;
            net.style.display = DisplayStyle.None;

            // Log text is shown as is: by default a Label on 2022.3 turns the "\n" and "\t" in "C:\new\temp" into line breaks and tabs.
            // 日志原样显示：2022.3 的 Label 默认会把 "C:\new\temp" 里的 "\n"、"\t" 变成换行和制表符。
            var msg = new Label { name = "msg", enableRichText = true, parseEscapeSequences = false };
            msg.style.flexGrow = 1;
            msg.style.overflow = Overflow.Hidden;
            msg.style.whiteSpace = WhiteSpace.NoWrap;
            msg.style.color = DebugxRuntimeConsoleStyle.TextColor;
            msg.style.unityTextAlign = TextAnchor.MiddleLeft;

            var badge = new Label { name = "badge" };
            badge.style.flexShrink = 0;
            badge.style.minWidth = 22;
            badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.color = DebugxRuntimeConsoleStyle.TextColor;
            // Rounded pill background behind the collapse count, matching the Editor Console. The row is Center-aligned,
            // so the badge hugs its text vertically and reads as a small pill rather than a full-height bar.
            // 折叠计数后的圆角药丸背景，与 Editor 版一致。行是 Center 对齐，故徽标按文字高度收缩，呈小药丸而非撑满整行的竖条。
            badge.style.backgroundColor = DebugxRuntimeConsoleStyle.BadgeBgColor;
            badge.style.paddingLeft = DebugxRuntimeConsoleStyle.BadgePaddingH;
            badge.style.paddingRight = DebugxRuntimeConsoleStyle.BadgePaddingH;
            badge.style.paddingTop = DebugxRuntimeConsoleStyle.BadgePaddingV;
            badge.style.paddingBottom = DebugxRuntimeConsoleStyle.BadgePaddingV;
            badge.style.borderTopLeftRadius = DebugxRuntimeConsoleStyle.BadgeCornerRadius;
            badge.style.borderTopRightRadius = DebugxRuntimeConsoleStyle.BadgeCornerRadius;
            badge.style.borderBottomLeftRadius = DebugxRuntimeConsoleStyle.BadgeCornerRadius;
            badge.style.borderBottomRightRadius = DebugxRuntimeConsoleStyle.BadgeCornerRadius;

            row.Add(sev);
            row.Add(sevIcon);
            row.Add(time);
            row.Add(net);
            row.Add(msg);
            row.Add(badge);
            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            if (index < 0 || index >= _rows.Count) return;
            CollapsedRow row = _rows[index];
            DebugxLogEntry e = row.Entry;

            if (_useIconRows)
                element.Q<Image>("sevicon").image = SeverityIcon(e.LogType);
            else
                element.Q<VisualElement>("sevbar").style.backgroundColor = SeverityColor(e.LogType);

            var time = element.Q<Label>("time");
            if (_showTimestamp)
            {
                time.text = ConsoleTextUtil.FormatTime(e.Timestamp);
                time.style.display = DisplayStyle.Flex;
            }
            else
            {
                time.style.display = DisplayStyle.None;
            }

            var net = element.Q<Label>("net");
            if (e.NetTag != NetTag.None)
            {
                net.text = e.NetTag == NetTag.Server ? "S" : "C";
                net.style.color = e.NetTag == NetTag.Server
                    ? DebugxRuntimeConsoleStyle.NetServerColor
                    : DebugxRuntimeConsoleStyle.NetClientColor;
                net.style.display = DisplayStyle.Flex;
            }
            else
            {
                net.style.display = DisplayStyle.None;
            }

            element.Q<Label>("msg").text = ApplySearchHighlight(ConsoleListUtil.RowText(e.RichText));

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

        // ---------- Detail pane ----------

        private VisualElement BuildDetailPane()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.backgroundColor = DebugxRuntimeConsoleStyle.DetailBg;
            // Gentler wheel step: UI Toolkit's default scrolls this small pane too far per notch. 更平缓的滚轮步长：UI Toolkit 默认每格把这块小面板滚太多。
            scroll.mouseWheelScrollSize = DebugxRuntimeConsoleStyle.DetailWheelScrollSize;

            _detailMessage = new Label { enableRichText = true, parseEscapeSequences = false };
            _detailMessage.style.whiteSpace = WhiteSpace.Normal;
            _detailMessage.style.color = DebugxRuntimeConsoleStyle.TextColor;
            _detailMessage.style.paddingLeft = 6;
            _detailMessage.style.paddingTop = 6;
            _detailMessage.style.paddingRight = 6;

            _stackContainer = new VisualElement();
            _stackContainer.style.paddingLeft = 6;
            _stackContainer.style.paddingTop = 6;
            _stackContainer.style.paddingBottom = 6;

            scroll.Add(_detailMessage);
            scroll.Add(_stackContainer);
            return scroll;
        }

        // Runtime degradation: stack frames are text only (no source navigation — that needs UnityEditor).
        // 运行时降级：堆栈帧仅文本（无源码跳转——那需要 UnityEditor）。
        private void UpdateDetail(DebugxLogEntry e)
        {
            if (_stackContainer == null) return;
            _stackContainer.Clear();
            _hasDetail = e != null;
            ApplyDetailVisibility();
            if (e == null)
            {
                _detailMessage.text = string.Empty;
                return;
            }

            _detailMessage.text = ApplySearchHighlight(ConsoleTextUtil.Truncate(e.RichText, ConsoleTextUtil.DetailTextMaxLength));

            List<StackFrameInfo> frames = StackTraceParser.Parse(e.StackTrace);
            foreach (StackFrameInfo frame in frames)
            {
                if (frame.HideInCallstack) continue; // [HideInCallstack] forwarder frames are always dropped. [HideInCallstack] 转发帧始终剔除。
                var line = new Label(frame.RawLine) { enableRichText = false, parseEscapeSequences = false };
                line.style.whiteSpace = WhiteSpace.Normal;
                line.style.color = DebugxRuntimeConsoleStyle.TextColor;
                line.style.paddingTop = 1;
                line.style.paddingBottom = 1;
                _stackContainer.Add(line);
            }
        }

        // ---------- Refresh ----------

        private void OnCriteriaChanged()
        {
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
            // The filters folded into "More" would otherwise look like lost logs. The search and the counts are always in view.
            // 否则收进 “More” 的过滤会让人以为日志丢了。搜索与三个计数一直看得见，不用提示。
            bool hiding = _criteria.OnlyDebugx || _criteria.VisibleMemberKeys != null || _criteria.NetTagMode != NetTagFilterMode.All;
            _moreButton.style.backgroundColor = hiding ? DebugxRuntimeConsoleStyle.ActiveButtonBg : DebugxRuntimeConsoleStyle.ButtonBg;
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
            if (regexGivenUp) UpdateSearchState();

            if (!_stickToBottom) RecountNewBelow(); // the filter may have changed. 过滤条件可能变了。
            else if (_store.Buffer.Count > 0) _seenSequence = _store.Buffer[_store.Buffer.Count - 1].SequenceId;

            _rows.Clear();
            IReadOnlyList<CollapsedRow> src = _store.Rows;
            for (int i = 0; i < src.Count; i++)
                _rows.Add(src[i]);

            _listView.RefreshItems();
            UpdateCounts();
            ReconcileSelection();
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
                _listView.ClearSelection();
                UpdateDetail(null);
                return;
            }

            // A surviving primary keeps the detail it already shows. 主行仍在时详情已是此条目。
            _selectedIndex = primaryIndex >= 0 ? primaryIndex : kept[0];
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
            if (!ListCanScroll() || _listScroll.verticalScroller.value >= _listScroll.verticalScroller.highValue - 1f) _stickToBottom = true;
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
            var el = evt.target as VisualElement;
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
            _listView.ClearSelection();
            UpdateDetail(null);
        }

        private void OnListScrolled(float value)
        {
            if (_listScroll == null) return;
            Scroller s = _listScroll.verticalScroller;
            bool wasAtBottom = _stickToBottom;
            // Only scrolling up leaves the bottom. A shorter list (rotation, maximize, "More") moves the end away without the
            // user doing anything; FollowNewest catches up then.
            // 只有向上滚才算离开底部。列表变矮（旋转、最大化、“More”）时用户什么都没做、底部却跑远了，由 FollowNewest 追上。
            if (value >= s.highValue - 1f) _stickToBottom = true;
            else if (value < _lastScrollValue) _stickToBottom = false;
            _lastScrollValue = value;
            if (wasAtBottom && !_stickToBottom) RecountNewBelow(); // some may have arrived since the last refresh. 上次刷新后可能又来了几条。
        }

        // Once a frame: bring a following list back to the end after a resize. 每帧一次：尺寸变化后让追新中的列表回到末尾。
        private void FollowNewest()
        {
            if (!_stickToBottom || !ListCanScroll()) return;
            Scroller s = _listScroll.verticalScroller;
            if (s.value < s.highValue - 1f) s.value = s.highValue;
        }

        // Whether the rows overflow the view, i.e. there is a scroll position to keep. When they all fit (e.g. a filter shrank
        // the list while it was scrolled to the very top), no scroll event fires to resume tailing, so the list would freeze.
        // 行是否超出视图，即是否存在要保住的滚动位置。全部放得下时（如滚到最顶后过滤把列表缩短），不会触发滚动事件来恢复尾随，列表会冻结。
        private bool ListCanScroll() => _listScroll != null && _listScroll.verticalScroller.highValue >= 1f;

        private void UpdateCounts()
        {
            LogStatistics s = _store.Statistics;
            _logCount.text = ConsoleListUtil.CountText(s.LogCount);
            _warnCount.text = ConsoleListUtil.CountText(s.WarningCount);
            _errorCount.text = ConsoleListUtil.CountText(s.ErrorCount);
        }

        private void UpdateCountButtonStates()
        {
            SetActiveOpacity(_logButton, _criteria.ShowLog);
            SetActiveOpacity(_warnButton, _criteria.ShowWarning);
            SetActiveOpacity(_errorButton, _criteria.ShowError);
        }

        // ---------- Events ----------

        private void OnSelectionChanged(IEnumerable<object> _)
        {
            _selectedIndex = _listView.selectedIndex;
            bool detailOpens = _compact && !_hasDetail;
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
            wrapper.style.marginLeft = 2;               // toolbar spacing normally set by StyleToolbarButton; moved here so
            wrapper.style.marginRight = 2;              // the fill aligns to the button box. 工具栏间距移到 wrapper，使填充条对齐按钮框。

            var clear = new Button { text = "Clear" }; // no click Action — clearing is driven by the hold below. 无点击动作——清空由下方长按驱动。
            StyleToolbarButton(clear);
            clear.style.marginLeft = 0;                // margins live on the wrapper. 外边距改由 wrapper 承担。
            clear.style.marginRight = 0;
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
                ClearConsole();
            }
        }

        private void CancelClearHold()
        {
            _clearHoldTick?.Pause();
            _clearHoldTick = null;
            if (_clearFill != null) _clearFill.style.width = Length.Percent(0f);
        }

        private void ClearConsole()
        {
            if (_store == null) return;
            _store.Clear();
            _selectedIndex = -1;
            _listView?.ClearSelection();
            UpdateDetail(null);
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

        // Copy button: the selected entries (with stacks), or — when nothing is selected — the newest visible rows, up to
        // CopyAllMaxRows; when that leaves rows out, the button shows how many it took.
        // Copy 按钮：选中条目（含堆栈）；未选中时复制最新的可见行，最多 CopyAllMaxRows 行，没复制全时按钮上显示复制了多少行。
        private void CopySelected()
        {
            List<DebugxLogEntry> targets = GetSelectedEntries();
            if (targets.Count == 0)
            {
                int start = Math.Max(0, _rows.Count - CopyAllMaxRows);
                for (int i = start; i < _rows.Count; i++) targets.Add(_rows[i].Entry);
                if (start > 0) FlashCopyButton($"Copied {targets.Count}/{_rows.Count}");
            }
            CopyEntries(targets, withStack: true);
        }

        // Show text on the Copy button for a moment. 在 Copy 按钮上短暂显示一段文字。
        private void FlashCopyButton(string text)
        {
            Button button = _copyButton;
            if (button == null) return;
            button.text = text;
            button.schedule.Execute(() => button.text = "Copy").ExecuteLater(1500);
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
            GUIUtility.systemCopyBuffer = ConsoleTextUtil.FormatEntriesForCopy(entries, withStack);
        }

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
            if (_netButton == null) return;
            switch (_criteria.NetTagMode)
            {
                case NetTagFilterMode.Server: _netButton.text = "Net: S"; break;
                case NetTagFilterMode.Client: _netButton.text = "Net: C"; break;
                default: _netButton.text = "Net: All"; break;
            }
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
        private VisualElement BuildCountButton(Texture2D icon, Color fallbackColor, out Label countLabel, Action onClick)
        {
            var btn = new VisualElement();
            StyleToolbarButton(btn);
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.minWidth = 34;

            if (icon != null)
            {
                var img = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = DebugxRuntimeConsoleStyle.CountIconSize;
                img.style.height = DebugxRuntimeConsoleStyle.CountIconSize;
                img.style.marginRight = DebugxRuntimeConsoleStyle.CountIconMarginRight;
                img.style.flexShrink = 0;
                btn.Add(img);
            }

            countLabel = new Label("0");
            countLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            countLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            // No glyph → color the number by severity so the type stays readable. 无图标 → 用严重级别色标注数字，保留类型可读性。
            if (icon == null) countLabel.style.color = fallbackColor;
            btn.Add(countLabel);

            btn.RegisterCallback<ClickEvent>(_ => onClick());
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

        // Place a popup's top-left just under its trigger button, clamped to the panel's right edge. Shared by the
        // member-filter and runtime-source popups. worldBound and style.left share the panel coordinate space (UIToolkit
        // points, already scaled), so the delta needs no DPI conversion.
        // 把弹层左上角放到其触发按钮正下方，并对面板右边缘钳制。成员过滤与运行时源头两个弹层共用。worldBound 与 style.left
        // 同属面板坐标系（UIToolkit 点，已缩放），差值无需 DPI 换算。
        private void PositionPopupUnderButton(VisualElement popup, VisualElement button, float width)
        {
            if (popup == null || button == null || _panelRoot == null) return;

            Rect btn = button.worldBound;
            Rect panel = _panelRoot.worldBound;
            if (float.IsNaN(btn.x) || float.IsNaN(panel.x) || panel.width <= 0f) return; // layout not resolved yet. 布局尚未解析。

            float left = btn.x - panel.x;
            // On a small panel the popup narrows to fit, and moves up over its button when little is left below it.
            // 小面板上弹层收窄到放得下；按钮下方所剩无几时上移、盖住按钮。
            float fitted = Mathf.Min(width, panel.width - 8f);
            float top = Mathf.Min(btn.yMax - panel.y, Mathf.Max(4f, panel.height - MinPopupHeight - 4f));
            float share = popup == _sourcePopup ? 0.75f : 0.7f;

            float maxLeft = panel.width - fitted - 4f;
            if (left > maxLeft) left = maxLeft;
            if (left < 4f) left = 4f;

            popup.style.left = left;
            popup.style.top = top;
            popup.style.width = fitted;
            popup.style.maxHeight = Mathf.Min(Mathf.Max(panel.height * share, MinPopupHeight), panel.height - top - 4f);
        }

        private const float MinPopupHeight = 200f;

        private static void StyleToolbarButton(VisualElement b)
        {
            b.style.marginLeft = 2;
            b.style.marginRight = 2;
            b.style.paddingLeft = 6;
            b.style.paddingRight = 6;
            b.style.color = DebugxRuntimeConsoleStyle.TextColor;
            b.style.backgroundColor = DebugxRuntimeConsoleStyle.ButtonBg; // dark fill so light text is legible. 深色底，使浅色文字清晰。
            b.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
        }

        // A tight [checkbox][label] pair. The built-in Toggle label reserves a wide field min-width that pushes the box
        // far from the text, so we use an empty Toggle (checkbox only) + our own Label right beside it.
        // 一个紧贴的 [勾选框][文字] 组。内置 Toggle 的 label 会预留很宽的字段最小宽度，把勾选框推得离文字很远，故改用
        // 空 Toggle（仅勾选框）+ 紧挨着的自绘 Label。
        private static VisualElement BuildCheckToggle(string text, out Toggle toggle, EventCallback<ChangeEvent<bool>> onChange)
        {
            var group = new VisualElement();
            group.style.flexDirection = FlexDirection.Row;
            group.style.alignItems = Align.Center;
            group.style.marginLeft = 4;
            group.style.marginRight = 4;

            toggle = new Toggle();
            // Defensive: if the theme still reserves width for an (empty) label element, collapse it. 防御：若主题仍为空 label 预留宽度，收起它。
            Label inner = toggle.Q<Label>();
            if (inner != null) { inner.style.minWidth = 0; inner.style.width = StyleKeyword.Auto; }
            toggle.RegisterValueChangedCallback(onChange);

            var label = new Label(text);
            label.style.color = DebugxRuntimeConsoleStyle.TextColor;
            label.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            label.style.marginLeft = 3;

            group.Add(toggle);
            group.Add(label);
            return group;
        }

        // A red "×" close icon (used by the panel and the popups). Shares StyleToolbarButton for matching margins/bg/font,
        // then forces a SQUARE: horizontal padding is dropped and, once laid out, the width is set to the resolved height
        // (so it matches the other buttons' natural height while being perfectly square).
        // 一个红色 “×” 关闭图标（面板与弹层共用）。复用 StyleToolbarButton 以匹配外边距/底色/字体，再强制成正方形：去掉左右内边距，
        // 并在布局完成后把宽度设为解析出的高度（既匹配其他按钮的自然高度，又是正方形）。
        private static Button BuildCloseButton(Action onClick)
        {
            var b = new Button(onClick) { text = "X" }; // plain ASCII 'X' as the close glyph — kept simple so runtime default fonts always render it. 用普通 ASCII 'X' 作关闭符，确保运行时默认字体一定能渲染。
            StyleToolbarButton(b);
            b.style.color = new Color(1f, 0.42f, 0.38f); // red, overriding the toolbar text color. 红色，覆盖工具栏文字色。
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.paddingLeft = 0;
            b.style.paddingRight = 0;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            MakeSquare(b);
            return b;
        }

        private static void MakeSquare(Button b)
        {
            b.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float h = b.resolvedStyle.height;
                if (h > 0f && Mathf.Abs(b.resolvedStyle.width - h) > 0.5f)
                {
                    b.style.width = h;
                    b.style.minWidth = h;
                    b.style.maxWidth = h;
                }
            });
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

using System;
using System.Linq;
using DebugxLog.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Item = DebugxLog.Console.Editor.ConsoleToolbarLayout.Item;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Which row each toolbar item goes on, from the widths the items actually need.
    /// 按各控件实际需要的宽度，决定每个控件放在第几行。
    /// </summary>
    internal static class ConsoleToolbarLayout
    {
        // In the order they stand on a row. 按在一行里从左到右的顺序。
        internal enum Item { Clear, Collapse, ErrorPause, Search, Members, Net, Counts, View, Gear }

        internal const int ItemCount = 9;

        // Not on a row: in the gear menu, or not there at all (a width of 0). 不在行上：收进了齿轮，或根本没有（宽度为 0）。
        internal const int Off = -1;

        /// <summary>
        /// The row (0, 1 or <see cref="Off"/>) of each item. <paramref name="widths"/> is indexed by <see cref="Item"/>; the
        /// search box's is the least it may have while everything is on one row, <paramref name="searchNarrowest"/> the least
        /// it may have at all.
        /// 每个控件所在的行（0、1 或 <see cref="Off"/>）。<paramref name="widths"/> 按 <see cref="Item"/> 排列；其中搜索框的
        /// 是全部放在一行时它至少要有的宽度，<paramref name="searchNarrowest"/> 是它无论如何都要有的宽度。
        /// </summary>
        internal static int[] Arrange(float width, float[] widths, float searchNarrowest)
        {
            var rows = new int[widths.Length];
            for (int i = 0; i < rows.Length; i++)
                if (widths[i] <= 0f) rows[i] = Off;

            float Used(int row) => widths.Where((w, i) => rows[i] == row).Sum();
            void Move(Item item, int row) { if (rows[(int)item] != Off) rows[(int)item] = row; }

            if (Used(0) <= width) return rows;
            Move(Item.Search, 1);
            Move(Item.Members, 1);
            Move(Item.Net, 1);
            if (Used(0) > width) { Move(Item.View, Off); Move(Item.Net, Off); }
            if (Used(0) > width) { Move(Item.Collapse, Off); Move(Item.ErrorPause, Off); }
            if (Used(1) - widths[(int)Item.Search] + searchNarrowest > width) Move(Item.Net, Off);
            return rows;
        }
    }

    /// <summary>
    /// Debugx Console — the toolbar: one row, or two when the window is narrow.
    /// Debugx Console —— 工具栏：一行，窗口窄时两行。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private const float ButtonPadding = 7f; // each side of a toolbar item's text. 工具栏条目文字左右两侧。
        private const float OptionPadding = 4f;
        private const float OptionMargin = 2f;
        private const float SearchComfortWidth = 100f; // narrower than this, the search box gets a row of its own. 再窄就另起一行。
        private const float SearchNarrowestWidth = 40f;

        private VisualElement _toolbarArea; // both rows. 两行。
        private Toolbar _firstRow, _secondRow;
        private readonly VisualElement[] _items = new VisualElement[ConsoleToolbarLayout.ItemCount];
        private int[] _itemRows; // the layout in effect. 当前的排法。

        private ToolbarButton _clearButton, _clearDropdownButton, _memberButton, _netButton, _viewButton, _gearButton;
        private ToolbarToggle _collapseToggle, _errorPauseToggle, _regexToggle, _caseToggle, _stackToggle;
        private ToolbarSearchField _searchField;
        private Image _gearIcon;
        private bool _seenNetTag; // a log with a network tag has been in the buffer. 缓冲里出现过带网络标签的日志。
        private bool _netInLayout; // NetShown the layout was made with. 排版时用的 NetShown。

        private bool NetShown => _seenNetTag || _criteria.NetTagMode != NetTagFilterMode.All;

        private VisualElement BuildToolbar()
        {
            _itemRows = null; // kept across a domain reload, but the toolbar is new. 域重载会保留它，但工具栏是新的。
            _toolbarArea = new VisualElement { name = "toolbar" };
            _toolbarArea.style.flexShrink = 0;
            _firstRow = new Toolbar();
            _secondRow = new Toolbar();
            _secondRow.style.display = DisplayStyle.None;
            _toolbarArea.Add(_firstRow);
            _toolbarArea.Add(_secondRow);

            var clear = Group();
            _clearButton = new ToolbarButton(OnClearClicked);
            StyleButton(_clearButton);
            _clearDropdownButton = new ToolbarButton(ShowClearMenu) { text = "▼" };
            StyleButton(_clearDropdownButton);
            _clearDropdownButton.style.borderLeftWidth = 0;
            _clearDropdownButton.style.fontSize = DebugxConsoleStyle.CaretFontSize;
            _clearDropdownButton.style.width = DebugxConsoleStyle.ClearDropdownWidth;
            clear.Add(_clearButton);
            clear.Add(_clearDropdownButton);

            _collapseToggle = MakeToggle(string.Empty, CollapseFromPrefs(), evt =>
            {
                _store.CollapseMode = evt.newValue ? LogCollapser.Mode.ByMemberAndMessage : LogCollapser.Mode.Off;
                SavePrefs();
                ForceRefresh();
                UpdateGear();
            });
            StyleButton(_collapseToggle);

            // The native Console's own flag: the two Consoles can't disagree, and errors pause play even while this window
            // is closed, like the native Console. 直接用原生 Console 的标志：两个 Console 不会各管各的，且本窗口关着时遇错也会暂停，与原生一致。
            _errorPauseToggle = MakeToggle(string.Empty, NativeConsoleRedirect.ErrorPause, evt =>
            {
                NativeConsoleRedirect.ErrorPause = evt.newValue;
                UpdateGear();
            });
            _errorPauseToggle.SetEnabled(NativeConsoleRedirect.ErrorPauseAvailable);
            StyleButton(_errorPauseToggle);

            _memberButton = new ToolbarButton { name = "members" };
            _memberButton.clicked += () => ShowDropdown(_memberButton, 320f, BuildMembersContent);
            StyleButton(_memberButton);

            _netButton = new ToolbarButton(CycleNetTag) { name = "net" };
            StyleButton(_netButton);

            var counts = Group();
            _logButton = MakeCountButton(_iconLog, out _logCount, () => _criteria.ShowLog = !_criteria.ShowLog);
            _warnButton = MakeCountButton(_iconWarn, out _warnCount, () => _criteria.ShowWarning = !_criteria.ShowWarning);
            _errorButton = MakeCountButton(_iconError, out _errorCount, () => _criteria.ShowError = !_criteria.ShowError);
            counts.style.marginLeft = StyleKeyword.Auto; // at the right end when the search box is on the other row. 搜索框在另一行时靠右。
            counts.Add(_logButton);
            counts.Add(_warnButton);
            counts.Add(_errorButton);

            _viewButton = new ToolbarButton { name = "view" };
            _viewButton.clicked += () => ShowDropdown(_viewButton, 280f, BuildViewContent);
            StyleButton(_viewButton);

            _gearButton = new ToolbarButton { name = "settings" };
            _gearButton.clicked += () => ShowDropdown(_gearButton, 340f, BuildSettingsContent);
            StyleButton(_gearButton);
            _gearButton.style.width = DebugxConsoleStyle.CountIconSize + 2 * ButtonPadding + 1;
            _gearIcon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _gearIcon.style.width = DebugxConsoleStyle.CountIconSize;
            _gearIcon.style.height = DebugxConsoleStyle.CountIconSize;
            _gearButton.Add(_gearIcon);

            _items[(int)Item.Clear] = clear;
            _items[(int)Item.Collapse] = _collapseToggle;
            _items[(int)Item.ErrorPause] = _errorPauseToggle;
            _items[(int)Item.Search] = BuildSearch();
            _items[(int)Item.Members] = _memberButton;
            _items[(int)Item.Net] = _netButton;
            _items[(int)Item.Counts] = counts;
            _items[(int)Item.View] = _viewButton;
            _items[(int)Item.Gear] = _gearButton;
            foreach (VisualElement item in _items) _firstRow.Add(item);

            _toolbarArea.RegisterCallback<GeometryChangedEvent>(_ => RelayoutToolbar());
            UpdateCountButtonStates();
            return _toolbarArea;
        }

        private VisualElement BuildSearch()
        {
            var search = Group();
            search.style.flexGrow = 1;
            search.style.flexShrink = 1;
            search.style.minWidth = 0;
            search.style.alignItems = Align.Center;

            _searchField = new ToolbarSearchField();
            _searchField.style.width = StyleKeyword.Auto;
            _searchField.style.flexGrow = 1;
            _searchField.style.flexShrink = 1;
            _searchField.style.flexBasis = 0;
            _searchField.style.minWidth = 0;
            _searchField.RegisterValueChangedCallback(evt =>
            {
                _criteria.Search.Text = evt.newValue;
                OnCriteriaChanged();
            });
            search.Add(_searchField);

            _regexToggle = MakeSearchOption(_criteria.Search.UseRegex, on => _criteria.Search.UseRegex = on);
            _regexToggle.text = ".*";
            _caseToggle = MakeSearchOption(_criteria.Search.CaseSensitive, on => _criteria.Search.CaseSensitive = on);
            _caseToggle.text = "Aa";
            _stackToggle = MakeSearchOption(_criteria.Search.SearchStackTrace, on => _criteria.Search.SearchStackTrace = on);
            search.Add(_regexToggle);
            search.Add(_caseToggle);
            search.Add(_stackToggle);
            return search;
        }

        private ToolbarToggle MakeSearchOption(bool value, Action<bool> set)
        {
            var toggle = new ToolbarToggle { value = value };
            toggle.RegisterValueChangedCallback(evt =>
            {
                set(evt.newValue);
                StyleSearchOption(toggle);
                OnCriteriaChanged();
            });
            toggle.style.flexShrink = 0;
            toggle.style.marginLeft = 0;
            toggle.style.marginRight = OptionMargin;
            toggle.style.marginTop = 2;
            toggle.style.marginBottom = 2;
            toggle.style.paddingLeft = 0;
            toggle.style.paddingRight = 0;
            toggle.style.borderTopWidth = toggle.style.borderBottomWidth = 1;
            toggle.style.borderLeftWidth = toggle.style.borderRightWidth = 1;
            toggle.style.borderTopColor = toggle.style.borderBottomColor = DebugxConsoleStyle.Separator;
            toggle.style.borderLeftColor = toggle.style.borderRightColor = DebugxConsoleStyle.Separator;
            toggle.style.borderTopLeftRadius = toggle.style.borderTopRightRadius = 2;
            toggle.style.borderBottomLeftRadius = toggle.style.borderBottomRightRadius = 2;
            return toggle;
        }

        private static void StyleSearchOption(ToolbarToggle toggle)
        {
            toggle.style.backgroundColor = toggle.value
                ? DebugxConsoleStyle.SelectedBackground
                : new StyleColor(StyleKeyword.Null);
            Color text = toggle.value ? Color.white : DebugxConsoleStyle.SecondaryText;
            toggle.style.color = text;
            toggle.Query<TextElement>().ForEach(t =>
            {
                t.style.color = text;
                t.style.unityTextAlign = TextAnchor.MiddleCenter;
                t.style.flexGrow = 1;
            });
        }

        private static VisualElement Group()
        {
            var group = new VisualElement();
            group.style.flexDirection = FlexDirection.Row;
            group.style.flexShrink = 0;
            return group;
        }

        // Toolbar items are sized from their text, so the layout knows how wide they are before it places them. A divider on
        // the left only: the next item would cover one on the right.
        // 工具栏条目按文字量定宽，排版前就知道各自多宽。分隔线只画在左侧：画在右侧会被后一个条目盖住。
        private static void StyleButton(VisualElement el)
        {
            el.style.flexShrink = 0;
            el.style.flexGrow = 0;
            el.style.marginLeft = 0;
            el.style.marginRight = 0;
            el.style.paddingLeft = 0;
            el.style.paddingRight = 0;
            el.style.justifyContent = Justify.Center;
            el.style.alignItems = Align.Center;
            el.style.unityTextAlign = TextAnchor.MiddleCenter;
            el.style.borderTopWidth = 0;
            el.style.borderBottomWidth = 0;
            el.style.borderRightWidth = 0;
            el.style.borderLeftWidth = DebugxConsoleStyle.ToolbarDividerWidth;
            el.style.borderLeftColor = DebugxConsoleStyle.Separator;
        }

        private static float TextWidth(TextElement text) => Mathf.Ceil(text.MeasureTextSize(text.text,
            0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x);

        // Gives a button or toggle the width its text needs and returns it. 按文字给按钮或开关定宽，返回该宽度。
        private static float FitText(VisualElement el, float padding = ButtonPadding)
        {
            TextElement text = el as TextElement ?? el.Q<TextElement>();
            text.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (text != el) text.style.flexGrow = 1; // a toggle's label. 开关里的文字。
            float width = TextWidth(text) + 2 * padding + DebugxConsoleStyle.ToolbarDividerWidth;
            el.style.width = width;
            return width;
        }

        private static float FitCount(VisualElement button, Label count)
        {
            float width = Mathf.Max(DebugxConsoleStyle.CountWidth.En, 2 * ButtonPadding + DebugxConsoleStyle.CountIconSize
                + DebugxConsoleStyle.CountIconMarginRight + TextWidth(count));
            button.style.width = width;
            return width;
        }

        private void RelayoutToolbar()
        {
            if (_toolbarArea != null) ArrangeToolbar(_toolbarArea.layout.width);
        }

        private void ArrangeToolbar(float width)
        {
            if (!(width > 0f)) return; // not laid out yet (NaN). 还没布局（NaN）。

            var widths = new float[ConsoleToolbarLayout.ItemCount];
            widths[(int)Item.Clear] = FitText(_clearButton) + DebugxConsoleStyle.ClearDropdownWidth;
            widths[(int)Item.Collapse] = FitText(_collapseToggle);
            widths[(int)Item.ErrorPause] = FitText(_errorPauseToggle);
            float options = FitText(_regexToggle, OptionPadding) + FitText(_caseToggle, OptionPadding)
                + FitText(_stackToggle, OptionPadding) + 3 * OptionMargin;
            widths[(int)Item.Search] = SearchComfortWidth + options;
            widths[(int)Item.Members] = FitText(_memberButton);
            _netInLayout = NetShown;
            widths[(int)Item.Net] = _netInLayout ? FitText(_netButton) : 0f;
            widths[(int)Item.Counts] = FitCount(_logButton, _logCount) + FitCount(_warnButton, _warnCount)
                + FitCount(_errorButton, _errorCount);
            widths[(int)Item.View] = FitText(_viewButton);
            widths[(int)Item.Gear] = DebugxConsoleStyle.CountIconSize + 2 * ButtonPadding + 1;

            int[] rows = ConsoleToolbarLayout.Arrange(width, widths, SearchNarrowestWidth + options);
            bool changed = _itemRows == null || !rows.SequenceEqual(_itemRows);
            _itemRows = rows;
            UpdateGear();
            if (!changed) return;

            for (int i = 0; i < rows.Length; i++)
            {
                SetVisible(_items[i], rows[i] != ConsoleToolbarLayout.Off);
                if (rows[i] != ConsoleToolbarLayout.Off) (rows[i] == 0 ? _firstRow : _secondRow).Add(_items[i]);
            }
            SetVisible(_secondRow, rows.Contains(1));
            _popup?.Rebuild(); // the gear menu holds what the rows don't. 齿轮里放的是行上没有的。
        }

        private bool InGear(Item item) => _itemRows != null && _itemRows[(int)item] == ConsoleToolbarLayout.Off;

        // Blue while something moved into the gear menu is hiding logs or switched on. 收进齿轮的过滤或开关开着时变蓝。
        private void UpdateGear()
        {
            if (_gearIcon == null || _collapseToggle == null) return;
            bool on = InGear(Item.Net) && _criteria.NetTagMode != NetTagFilterMode.All
                || InGear(Item.Collapse) && _collapseToggle.value
                || InGear(Item.ErrorPause) && _errorPauseToggle.value;
            // The dark skin's icon is light, so a tint shows on both skins. 深色皮肤的图标是浅色的，两种皮肤下染色都看得出。
            _gearIcon.image = EditorGUIUtility.IconContent(on ? "d__Popup" : "_Popup").image;
            _gearIcon.tintColor = on ? DebugxConsoleStyle.FilteringText : Color.white;
        }

        private static void SetFiltering(VisualElement button, bool filtering) =>
            button.style.color = filtering ? DebugxConsoleStyle.FilteringText : new StyleColor(StyleKeyword.Null);

        private void ApplyLanguage()
        {
            if (_clearButton == null) return; // not built yet. 界面还没建。
            string caret = $" <size={DebugxConsoleStyle.CaretFontSize}>▼</size>";
            _clearButton.text = EditorText.Clear;
            _clearDropdownButton.tooltip = EditorText.ClearOptions;
            _collapseToggle.text = EditorText.Collapse;
            _collapseToggle.tooltip = EditorText.CollapseTooltip;
            _errorPauseToggle.text = EditorText.ErrorPause;
            _errorPauseToggle.tooltip = EditorText.ErrorPauseTooltip;
            _searchField.tooltip = EditorText.Search;
            _regexToggle.tooltip = EditorText.SearchRegex;
            _caseToggle.tooltip = EditorText.SearchMatchCase;
            _stackToggle.text = EditorText.SearchStackShort;
            _stackToggle.tooltip = EditorText.SearchStack;
            StyleSearchOption(_regexToggle);
            StyleSearchOption(_caseToggle);
            StyleSearchOption(_stackToggle);
            _memberButton.text = EditorText.Members + caret;
            _memberButton.tooltip = EditorText.MembersTooltip;
            UpdateNetButtonText();
            _logButton.tooltip = EditorText.LogCountTooltip;
            _warnButton.tooltip = EditorText.WarningCountTooltip;
            _errorButton.tooltip = EditorText.ErrorCountTooltip;
            _viewButton.text = EditorText.View + caret;
            _viewButton.tooltip = EditorText.ViewTooltip;
            _gearButton.tooltip = EditorText.SettingsTooltip;

            UpdateSearchState();
            _shownDropped = -1; // re-localize. 重新本地化。
            UpdateDroppedLabel();
            UpdateNoResultsLabel();
            UpdateDetailHeader();
            _detailImgui.MarkDirtyRepaint();
            _shownNewLogs = -1;
            UpdateNewLogs();
            _listView.RefreshItems(); // "In stack". “命中堆栈”。
            LocalizeFirstUse();
            UpdatePrintNotice();
            UpdateFilterNotice();
            RelayoutToolbar();
            _popup?.Rebuild();
        }
    }
}

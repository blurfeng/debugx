using System.Collections.Generic;
using System.Linq;
using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — the lines under the toolbar that say why logs are missing. The one about DEBUG_X is in FirstUse.
    /// Debugx Console —— 工具栏下面说明日志为什么少了的提示条。缺 DEBUG_X 的那一条在 FirstUse 里。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private ConsoleNotice _printNotice, _filterNotice, _regexNotice;
        private Button _membersChip, _debugxChip, _netChip; // one per filter; a click drops that filter. 每种过滤一个，点了去掉它。

        private void BuildNotices(VisualElement root)
        {
            _printNotice = new ConsoleNotice(DebugxConsoleStyle.WarningNotice, DebugxConsoleStyle.WarningNoticeText,
                TurnPrintingBackOn) { name = "print-notice" };
            // Game code can change the switches at any time. 游戏代码随时可能改这些开关。
            _printNotice.schedule.Execute(UpdatePrintNotice).Every(500);
            root.Add(_printNotice);

            _filterNotice = new ConsoleNotice(DebugxConsoleStyle.FilterNotice, DebugxConsoleStyle.FilterNoticeText, ClearFilters)
                { name = "filter-notice" };
            // The chips are children of the line itself, so each wraps on its own when the window is narrow.
            // 标签直接作为这一行的子元素，窗口窄时各自换行。
            _filterNotice.style.flexWrap = Wrap.Wrap;
            _filterNotice.Q<Button>().style.marginLeft = StyleKeyword.Auto; // "Clear all" stays at the right. “全部清除”靠右。
            Label text = _filterNotice.Q<Label>();
            text.style.flexGrow = 0;
            text.style.flexBasis = StyleKeyword.Auto;
            text.style.marginRight = 6;
            _membersChip = new Button(() => { ShowAllMembers(); _popup?.Rebuild(); }) { name = "members-chip" };
            _debugxChip = new Button(() => { _criteria.OnlyDebugx = false; OnCriteriaChanged(); }) { name = "debugx-chip" };
            _netChip = new Button(() =>
            {
                _criteria.NetTagMode = NetTagFilterMode.All;
                UpdateNetButtonText();
                OnCriteriaChanged();
            }) { name = "net-chip" };
            _filterNotice.Insert(1, _membersChip);
            _filterNotice.Insert(2, _debugxChip);
            _filterNotice.Insert(3, _netChip);
            root.Add(_filterNotice);

            _regexNotice = new ConsoleNotice(DebugxConsoleStyle.WarningNotice, DebugxConsoleStyle.WarningNoticeText, null)
                { name = "regex-notice" };
            root.Add(_regexNotice);

            _droppedLabel = new Label();
            _droppedLabel.style.display = DisplayStyle.None;
            _droppedLabel.style.flexShrink = 0;
            _droppedLabel.style.minHeight = 22;
            _droppedLabel.style.paddingLeft = 6;
            _droppedLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            _droppedLabel.style.whiteSpace = WhiteSpace.Normal;
            _droppedLabel.style.color = DebugxConsoleStyle.SecondaryText;
            _shownDropped = 0;
            root.Add(_droppedLabel);
        }

        // ---------- Printing switched off 打印被关 ----------

        // Null when nothing is kept from being printed. 没有日志被挡住时为 null。
        private static string PrintOffText(bool playing, bool printLogs, bool printMemberLogs, string onlyMember)
        {
            if (!playing) return null;
            var off = new List<string>();
            if (!printLogs) off.Add(EditorText.PrintLogsIsOff);
            if (!printMemberLogs) off.Add(EditorText.PrintMemberLogsIsOff);
            if (onlyMember != null) off.Add(EditorText.OnlyOnePrints.Format(onlyMember));
            return off.Count > 0 ? EditorText.NotPrinted.Format(string.Join(EditorText.ListSeparator, off)) : null;
        }

        // The one member that prints, or null. A key no member has doesn't narrow anything.
        // 唯一在打印的成员，没有则为 null。没有成员用的 Key 起不到限制作用。
        private static string OnlyMemberName()
        {
            int key = Debugx.logThisKeyMemberOnly;
            DebugxMemberInfo member = key == 0 ? null
                : DebugxProjectSettings.Instance.members?.FirstOrDefault(m => m != null && m.key == key);
            return member == null ? null : MemberName(member);
        }

        private void UpdatePrintNotice() => _printNotice?.Show(
            PrintOffText(Application.isPlaying, Debugx.enableLog, Debugx.enableLogMember, OnlyMemberName()),
            EditorText.TurnBackOn);

        private void TurnPrintingBackOn()
        {
            Debugx.enableLog = true;
            Debugx.enableLogMember = true;
            Debugx.logThisKeyMemberOnly = 0;
            UpdatePrintNotice();
            _popup?.Rebuild();
        }

        // ---------- Hidden by filters 被过滤藏起 ----------

        private void UpdateFilterNotice()
        {
            if (_filterNotice == null) return;
            SeverityCounts hidden = _store.Hidden;
            _filterNotice.Show(hidden.Total > 0 ? EditorText.HiddenByFilters.Format(hidden.Total, hidden.Error) : null,
                EditorText.ClearFilters);

            bool members = MemberFilterActive();
            SetFiltering(_memberButton, members || _criteria.OnlyDebugx);
            if (hidden.Total == 0) return;
            // Changed in place, never rebuilt: a click needs the button to live from press to release.
            // 只改文字与显隐，不重建：按下到松开之间按钮要一直在。
            SetVisible(_membersChip, members);
            if (members) _membersChip.text = MembersChipText() + " ✕";
            SetVisible(_debugxChip, _criteria.OnlyDebugx);
            _debugxChip.text = EditorText.ChipDebugxOnly + " ✕";
            SetVisible(_netChip, _criteria.NetTagMode != NetTagFilterMode.All);
            _netChip.text = (_criteria.NetTagMode == NetTagFilterMode.Server ? EditorText.NetServer : EditorText.NetClient) + " ✕";
        }

        private string MembersChipText()
        {
            List<MemberRow> listed = ListedMembers();
            List<string> shown = listed.Where(m => IsMemberVisible(m.Key)).Select(m => m.Name).ToList();
            List<string> hidden = listed.Where(m => !IsMemberVisible(m.Key)).Select(m => m.Name).ToList();
            if (shown.Count == 0) return EditorText.ChipNoMember;
            if (shown.Count <= 2) return EditorText.ChipOnly.Format(string.Join(EditorText.ListSeparator, shown));
            return hidden.Count <= 2
                ? EditorText.ChipHiding.Format(string.Join(EditorText.ListSeparator, hidden))
                : EditorText.ChipMembersHidden.Format(hidden.Count);
        }

        // Drops the three filters the notice is about; levels and search stay. 去掉提示条说的三种过滤；级别与搜索不动。
        private void ClearFilters()
        {
            _criteria.VisibleMemberKeys = null;
            _criteria.HiddenMemberKeys = null;
            _criteria.OnlyDebugx = false;
            _criteria.NetTagMode = NetTagFilterMode.All;
            UpdateNetButtonText();
            OnCriteriaChanged();
            _popup?.Rebuild();
        }

        // ---------- Regex 正则 ----------

        // The search box's text color and the reason the regex is not in use. 搜索框的文字颜色，以及正则为何没有生效。
        private void UpdateSearchState()
        {
            LogFilter filter = _store.Filter;
            _shownSearchError = filter.SearchError;
            _searchField.Q(TextField.textInputUssName).style.color = _shownSearchError == SearchError.None
                ? new StyleColor(StyleKeyword.Null)
                : DebugxConsoleStyle.ErrorText;
            _regexNotice?.Show(_shownSearchError == SearchError.InvalidRegex
                    ? EditorText.SearchInvalidRegex + filter.InvalidRegexMessage
                    : _shownSearchError == SearchError.RegexTooSlow ? (string)EditorText.SearchSlowRegex : null);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text;

namespace DebugxLog.Console
{
    /// <summary>
    /// List logic shared by the Editor and runtime Consoles: row text, count text, the "No results" hint, search hits, and the
    /// look constants both must agree on. UI-agnostic: the UIToolkit / IMGUI side stays in each window.
    /// Editor 版与运行时 Console 共用的列表逻辑：行文本、计数文本、“No results” 提示、搜索命中，以及两边必须一致的外观常量。
    /// 与 UI 无关：UIToolkit / IMGUI 部分留在各自窗口里。
    /// </summary>
    public static class ConsoleListUtil
    {
        /// <summary>Counts above this show as "N+". 超过此值的计数显示为 “N+”。</summary>
        public const int CountOverflowThreshold = 999;

        /// <summary>
        /// Search-match highlight, an RRGGBBAA hex without '#': the Editor paints it behind hits (IMGUI), the runtime Console
        /// feeds it to a &lt;mark=#...&gt; tag.
        /// 搜索命中高亮色，RRGGBBAA 十六进制、不含 '#'：Editor 版在命中处后面绘制底块（IMGUI），运行时版填入 &lt;mark=#...&gt; 标签。
        /// </summary>
        public const string SearchHighlightHex = "73BFFF80";

        /// <summary>Font size of the centered "No results" overlay (larger than the row text for emphasis). 居中 “No results” 提示的字号（比行文字更大以突出）。</summary>
        public const float NoResultsFontSize = 20f;

        /// <summary>
        /// A list row's text: <paramref name="richText"/> cut to <see cref="ConsoleTextUtil.RowTextMaxLength"/>, line breaks
        /// turned into spaces (a row shows one line). Cutting first gives the same text as cutting last (the replacement keeps
        /// every index, and no tag name holds a line break) without copying a huge message whole.
        /// 列表行文本：把 <paramref name="richText"/> 截到 <see cref="ConsoleTextUtil.RowTextMaxLength"/>，换行改成空格（行只显示一行）。
        /// 先截断与后截断结果相同（替换不改变任何下标，标签名里也没有换行），但不必把超长消息整段复制。
        /// </summary>
        public static string RowText(string richText)
        {
            string s = ConsoleTextUtil.Truncate(richText, ConsoleTextUtil.RowTextMaxLength);
            return string.IsNullOrEmpty(s) ? string.Empty : s.Replace('\r', ' ').Replace('\n', ' ');
        }

        /// <summary>Count-button / collapse-badge text, capped as "999+". 计数按钮/折叠徽标的文本，超出上限显示为 “999+”。</summary>
        public static string CountText(int n) => n > CountOverflowThreshold ? CountOverflowThreshold + "+" : n.ToString();

        /// <summary>
        /// Text of the centered "No results" overlay, given only when an active search matches nothing. An empty list without
        /// search text (a fresh/cleared Console, or a member/type filter) shows nothing, like the native Console.
        /// 居中 “No results” 提示的文本，仅当搜索有内容却无匹配时给出。无搜索文本的空列表（刚打开/清空的 Console，或成员/类型过滤）
        /// 不显示提示，对齐原生 Console。
        /// </summary>
        /// <returns>The text, or null when the overlay is hidden. 提示文本；不显示时为 null。</returns>
        public static string NoResultsText(int rowCount, SearchQuery search) =>
            rowCount == 0 && !search.IsEmpty ? $"No results for \"{search.Text}\"" : null;

        /// <summary>
        /// Find the search's matches in the VISIBLE text of <paramref name="richText"/>: recognized rich-text tags (the ones the
        /// search ignores) are skipped, any other '&lt;' (List&lt;int&gt;, hp &lt;= 0) is text. Matches don't overlap. A regex search
        /// finds nothing here: use the overload that takes the <see cref="LogFilter"/>.
        /// 在 <paramref name="richText"/> 的可见文本中查找搜索命中：跳过已识别的富文本标签（即搜索忽略的那些），其他 '&lt;'
        /// （List&lt;int&gt;、hp &lt;= 0）都是文本。命中互不重叠。正则搜索在这里没有命中：用接收 <see cref="LogFilter"/> 的重载。
        /// </summary>
        /// <param name="richText">The rich text to search. 待搜索的富文本。</param>
        /// <param name="query">The active search. 当前搜索。</param>
        /// <param name="hitStarts">Cleared, then filled with each match's start in the visible text; every match is
        /// <c>query.Text.Length</c> long. 先清空，再填入每个命中在可见文本中的起点；命中长度均为 <c>query.Text.Length</c>。</param>
        /// <param name="richIndex">Optional: cleared, then filled with each visible char's index in <paramref name="richText"/>,
        /// plus <c>richText.Length</c> at the end. 可选：先清空，再填入每个可见字符在 <paramref name="richText"/> 中的下标，末尾再加
        /// <c>richText.Length</c>。</param>
        /// <returns>The visible text, or null when nothing matched (or the search is empty / a regex). 可见文本；无命中（或搜索为空/为正则）时为 null。</returns>
        public static string FindHits(string richText, SearchQuery query, List<int> hitStarts, List<int> richIndex = null)
        {
            hitStarts.Clear();
            richIndex?.Clear();
            if (string.IsNullOrEmpty(richText) || query.IsEmpty || query.UseRegex) return null;

            string hay = VisibleText(richText, richIndex), needle = query.Text;
            StringComparison cmp = query.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            for (int idx = hay.IndexOf(needle, cmp); idx >= 0; idx = hay.IndexOf(needle, idx + needle.Length, cmp))
                hitStarts.Add(idx);
            return hitStarts.Count > 0 ? hay : null;
        }

        /// <summary>
        /// The same for the search <paramref name="filter"/> applies, with a regex too: it reuses the filter's compiled regex and
        /// time limits. A regex found too slow here is given up for the whole filter (see <see cref="LogFilter.SearchError"/>)
        /// and the plain-text matches are returned.
        /// 同上，但按 <paramref name="filter"/> 生效中的搜索查找，也支持正则：沿用过滤器已编译的正则与时限。在这里发现正则太慢时，整个过滤器
        /// 都放弃它（见 <see cref="LogFilter.SearchError"/>），并返回按普通文本的命中。
        /// </summary>
        /// <param name="richText">The rich text to search. 待搜索的富文本。</param>
        /// <param name="filter">The filter whose search is highlighted. 要高亮其搜索的过滤器。</param>
        /// <param name="hitStarts">Cleared, then filled with each match's start in the visible text. 先清空，再填入每个命中在可见文本中的起点。</param>
        /// <param name="hitLengths">Cleared, then filled with each match's length, never 0. Touching regex matches are one hit.
        /// 先清空，再填入每个命中的长度，不会为 0。相连的正则命中合为一处。</param>
        /// <param name="richIndex">As in the other overload. 同另一重载。</param>
        /// <returns>The visible text, or null when nothing matched (or the search is empty). 可见文本；无命中（或搜索为空）时为 null。</returns>
        internal static string FindHits(string richText, LogFilter filter, List<int> hitStarts, List<int> hitLengths, List<int> richIndex = null)
        {
            hitStarts.Clear();
            hitLengths.Clear();
            richIndex?.Clear();
            SearchQuery query = filter.Query;
            if (string.IsNullOrEmpty(richText) || query.IsEmpty) return null;

            if (query.UseRegex && filter.SearchError == SearchError.None)
            {
                string hay = VisibleText(richText, richIndex);
                if (filter.FindRegexHits(hay, hitStarts, hitLengths)) return hitStarts.Count > 0 ? hay : null;
                hitLengths.Clear(); // given up midway. 途中放弃了正则。
            }

            query.UseRegex = false;
            string visible = FindHits(richText, query, hitStarts, richIndex);
            for (int i = 0; i < hitStarts.Count; i++) hitLengths.Add(query.Text.Length);
            return visible;
        }

        private static string VisibleText(string richText, List<int> richIndex)
        {
            var visible = new StringBuilder(richText.Length);
            for (int i = 0; i < richText.Length;)
            {
                int tag = ConsoleTextUtil.RichTagLengthAt(richText, i);
                if (tag > 0) { i += tag; continue; }
                richIndex?.Add(i);
                visible.Append(richText[i++]);
            }
            richIndex?.Add(richText.Length); // a match ending at the last visible char closes here. 命中止于最后一个可见字符时在此闭合。
            return visible.ToString();
        }
    }

    /// <summary>
    /// Keeps a list's (multi-)selection on the same rows across rebuilds. Eviction and filtering shift the rows, so plain
    /// indices would then point at other entries, and a multi-selection would collapse to one row (wrong detail, Copy silently
    /// losing rows). Rows are matched by <see cref="LogCollapser.RowIdentity"/> (the entry, or its group when collapsing)
    /// without boxing, and the sets are reused, so a refresh allocates nothing.
    /// 跨重建让列表的（多）选中留在同一批行上。淘汰和过滤会让行偏移，只记下标的话之后会指向别的条目，多选也会被压成单选
    /// （详情错位、Copy 静默丢行）。按 <see cref="LogCollapser.RowIdentity"/>（条目本身，折叠时为其所属组）匹配行，不装箱；
    /// 集合复用，刷新时不分配。
    /// </summary>
    public sealed class ListSelectionKeeper
    {
        private readonly HashSet<LogCollapser.RowKey> _selected = new HashSet<LogCollapser.RowKey>();
        private readonly List<int> _indices = new List<int>();
        private LogCollapser.RowKey _primary;
        private bool _hasPrimary;
        private LogCollapser.Mode _mode;

        /// <summary>
        /// Remember the selected rows, and the primary one (the detail pane's), before <paramref name="rows"/> is rebuilt.
        /// 在 <paramref name="rows"/> 重建前记下选中的行，以及主选中行（详情面板所指的那行）。
        /// </summary>
        public void Capture(IReadOnlyList<CollapsedRow> rows, IEnumerable<int> selectedIndices, int primaryIndex,
            LogCollapser.Mode mode)
        {
            _mode = mode;
            _selected.Clear();
            foreach (int i in selectedIndices)
                if (i >= 0 && i < rows.Count && rows[i].Entry != null)
                    _selected.Add(LogCollapser.RowIdentity(rows[i].Entry, mode));
            _hasPrimary = primaryIndex >= 0 && primaryIndex < rows.Count && rows[primaryIndex].Entry != null;
            if (_hasPrimary) _primary = LogCollapser.RowIdentity(rows[primaryIndex].Entry, mode);
        }

        /// <summary>
        /// After the rebuild: the indices in <paramref name="rows"/> of the rows still selected, the primary one first (a ListView
        /// takes the first index for its primary row), the others in list order. The list is reused: read it before the next call.
        /// 重建后：仍被选中的行在 <paramref name="rows"/> 中的下标，主选中行在最前（ListView 把第一个下标当作主选中行），其余按列表顺序。
        /// 该列表会被复用：须在下次调用前读完。
        /// </summary>
        /// <param name="rows">The rebuilt rows. 重建后的行。</param>
        /// <param name="primaryIndex">The primary row's new index, or -1 when it is gone. 主选中行的新下标；已不在时为 -1。</param>
        /// <returns>null when nothing was selected (leave the selection alone); empty when every selected row is gone.
        /// 原本无选中时为 null（选中保持不动）；选中的行全都不在时为空列表。</returns>
        public List<int> Reconcile(IReadOnlyList<CollapsedRow> rows, out int primaryIndex)
        {
            primaryIndex = -1;
            if (_selected.Count == 0) return null;

            _indices.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                DebugxLogEntry e = rows[i].Entry;
                if (e == null) continue;
                LogCollapser.RowKey id = LogCollapser.RowIdentity(e, _mode);
                if (!_selected.Contains(id)) continue;
                if (_hasPrimary && id.Equals(_primary))
                {
                    primaryIndex = i;
                    _indices.Insert(0, i);
                }
                else _indices.Add(i);
            }
            return _indices;
        }
    }
}

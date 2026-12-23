using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DebugxLog.Console
{
    /// <summary>
    /// Why a regex search is matching as plain text instead. 正则搜索为何改按普通文本匹配。
    /// </summary>
    internal enum SearchError
    {
        /// <summary>No problem. 没有问题。</summary>
        None,
        /// <summary>The text is not a valid regex, see <see cref="LogFilter.InvalidRegexMessage"/>. 正则写错，见 <see cref="LogFilter.InvalidRegexMessage"/>。</summary>
        InvalidRegex,
        /// <summary>Matching took too long. 匹配太慢。</summary>
        RegexTooSlow,
    }

    /// <summary>
    /// Applies a <see cref="LogFilterCriteria"/> to entries. Holds the criteria plus a compiled search regex (recompiled
    /// only when the query changes), and exposes <see cref="IsVisible"/> for the display to test each buffer entry.
    /// Pure logic, no UnityEditor dependency — shared by the Editor and runtime Consoles.
    /// 将 <see cref="LogFilterCriteria"/> 应用于条目。持有条件与一份编译后的搜索正则（仅在查询变化时重编译），
    /// 并暴露 <see cref="IsVisible"/> 供显示层逐条测试缓冲条目。纯逻辑、无 UnityEditor 依赖——Editor 版与运行时版共用。
    /// </summary>
    public sealed class LogFilter
    {
        private LogFilterCriteria _criteria = new LogFilterCriteria();

        // Longest one regex match may take. 单次正则匹配的时限。
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(200);
        // Regex time that may build up before the regex is given up: many matches just under the timeout would add up to
        // minutes. Time spent outside the regex pays it back at a quarter, so a long session doesn't use it up.
        // 正则用时累计到此值就放弃该正则：很多条都“差一点超时”，加起来会卡几分钟。不在匹配的时间按四分之一抵扣，长时间使用不会耗尽。
        private static readonly long RegexTimeBudget = Stopwatch.Frequency; // 1 s

        private SearchQuery _query;
        private Regex _regex; // null: match as plain text. null 表示按普通文本匹配。
#if UNITY_EDITOR || ENABLE_MONO
        // Plain text ignoring case, as a regex: Mono's OrdinalIgnoreCase search takes 2-5 times as long on stack traces, with the
        // same matches. Null when stack traces aren't searched: on messages alone it gains nothing. Not under IL2CPP, where the
        // regex is the slower one for short texts.
        // 用正则做不区分大小写的普通文本匹配：在堆栈上 Mono 的 OrdinalIgnoreCase 查找要慢 2 ~ 5 倍，命中相同。
        // 不搜索堆栈时为 null：只搜消息没有收益。IL2CPP 下不用：短词反而是正则更慢。
        private Regex _plainRegex;
#endif
        private long _regexTime, _lastMatchEnd;

        // Identifies the current way of matching across all filters. Entries remember their result under it, so a refresh only
        // matches new entries. 标识当前的匹配方式，所有过滤器间不重复。条目据此记住结果，刷新时只需匹配新条目。
        private int _searchId;
        private static int s_lastSearchId;

        /// <summary>The active criteria. 当前生效的条件。</summary>
        public LogFilterCriteria Criteria => _criteria;

        /// <summary>
        /// Why the regex search is matching as plain text instead, until the search changes. It can turn to
        /// <see cref="SearchError.RegexTooSlow"/> while matching.
        /// 正则搜索为何改按普通文本匹配，直到搜索改变。匹配途中可能变为 <see cref="SearchError.RegexTooSlow"/>。
        /// </summary>
        internal SearchError SearchError { get; private set; }

        /// <summary>What is wrong with the regex (.NET's text, English); null unless it is invalid. 正则哪里写错（.NET 给出的英文）；没写错时为 null。</summary>
        internal string InvalidRegexMessage { get; private set; }

        /// <summary>Changes whenever entries may match differently. 条目的匹配结果可能改变时就会变。</summary>
        internal int SearchId => _searchId;

        /// <summary>The search in effect. 生效中的搜索。</summary>
        internal SearchQuery Query => _query;

        /// <summary>
        /// Set the active criteria and refresh the cached search state.
        /// 设置生效条件并刷新缓存的搜索状态。
        /// </summary>
        public void SetCriteria(LogFilterCriteria criteria)
        {
            _criteria = criteria ?? new LogFilterCriteria();
            RebuildSearch(_criteria.Search);
        }

        private void RebuildSearch(SearchQuery q)
        {
            // Other filters changed: keep the results, and don't retry a regex that was too slow.
            // 改的是其他过滤条件：保留已有结果，也不重试太慢的正则。
            if (q.Equals(_query)) return;

            _query = q;
            _regex = null;
            _regexTime = 0;
            _searchId = ++s_lastSearchId;
            SearchError = SearchError.None;
            InvalidRegexMessage = null;
#if UNITY_EDITOR || ENABLE_MONO
            _plainRegex = q.SearchStackTrace && !q.CaseSensitive && !q.IsEmpty
                ? new Regex(Regex.Escape(q.Text), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                : null;
#endif
            if (q.IsEmpty || !q.UseRegex) return;

            try
            {
                // CultureInvariant: like OrdinalIgnoreCase, 'i' matches 'I' under a Turkish culture too.
                // CultureInvariant：与 OrdinalIgnoreCase 一致，土耳其语区域下 'i' 也匹配 'I'。
                _regex = new Regex(q.Text,
                    RegexOptions.CultureInvariant | (q.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase), MatchTimeout);
            }
            catch (ArgumentException e)
            {
                SearchError = SearchError.InvalidRegex;
                // Without the regex itself, which the search box shows. 去掉正则本身，搜索框里就有。
                InvalidRegexMessage = e.Message.Replace($"parsing \"{q.Text}\" - ", string.Empty);
            }
        }

        // Add the time since start to the budget; past it, give the regex up. 把 start 以来的用时计入累计；超出就放弃该正则。
        private void ChargeRegexTime(long start)
        {
            long end = Stopwatch.GetTimestamp();
            _regexTime = Math.Max(0, _regexTime - (start - _lastMatchEnd) / 4) + (end - start);
            _lastMatchEnd = end;
            if (_regexTime > RegexTimeBudget) GiveUpRegex();
        }

        private void GiveUpRegex()
        {
            _regex = null;
            _searchId = ++s_lastSearchId; // results so far followed the regex. 此前的结果是按正则得出的。
            SearchError = SearchError.RegexTooSlow;
        }

        /// <summary>
        /// Every regex match in <paramref name="text"/>, touching ones joined, empty ones left out. False when there is no
        /// regex, or it turned out too slow: match as plain text.
        /// <paramref name="text"/> 中的全部正则命中，相连的合并，空的略去。没有正则或它太慢时返回 false：改按普通文本匹配。
        /// </summary>
        internal bool FindRegexHits(string text, List<int> starts, List<int> lengths)
        {
            if (_regex == null) return false;
            try
            {
                long start = Stopwatch.GetTimestamp();
                for (Match m = _regex.Match(text); m.Success; m = m.NextMatch())
                {
                    int last = starts.Count - 1;
                    if (last >= 0 && starts[last] + lengths[last] == m.Index) lengths[last] += m.Length;
                    else if (m.Length > 0)
                    {
                        starts.Add(m.Index);
                        lengths.Add(m.Length);
                    }

                    ChargeRegexTime(start);
                    if (_regex == null) return false;
                    start = _lastMatchEnd;
                }
                ChargeRegexTime(start);
            }
            catch (RegexMatchTimeoutException)
            {
                GiveUpRegex();
            }
            return _regex != null;
        }

        /// <summary>
        /// Whether an entry passes all filter conditions.
        /// 一条条目是否通过全部过滤条件。
        /// </summary>
        public bool IsVisible(DebugxLogEntry e) =>
            e != null && PassesLevel(e) && PassesSourceFilters(e) && PassesSearch(e);

        // The level switches. 级别开关。
        internal bool PassesLevel(DebugxLogEntry e)
        {
            switch (LogStatistics.SeverityOf(e.LogType))
            {
                case LogSeverity.Warning: return _criteria.ShowWarning;
                case LogSeverity.Error: return _criteria.ShowError;
                default: return _criteria.ShowLog;
            }
        }

        internal bool PassesSearch(DebugxLogEntry e) => _query.IsEmpty || MatchesSearch(e);

        // The filters on where a log comes from: Debugx only, member and net tag. 按日志来源的过滤：只看 Debugx、成员、网络标签。
        internal bool PassesSourceFilters(DebugxLogEntry e)
        {
            if (_criteria.OnlyDebugx && !e.IsDebugx && e.Category != LogEntryCategory.Member) return false;

            // Member-key and net-tag filters. Compile messages are editor tooling output, not a Debugx member, so they are exempt
            // (governed by the severity toggles / search instead) — otherwise unchecking "Uncategorized", whose sentinel
            // key they share, or picking Server / Client would also hide compiler errors. Admin (key 0) and Unregistered ARE
            // first-class filter keys.
            // 成员 key 与网络标签过滤。编译消息是编辑器工具输出、并非 Debugx 成员，故豁免（改由 严重级别/搜索 控制）——否则取消勾选
            // “未分类”（与其共用哨兵 key）或选了 Server / Client 会连带隐藏编译错误。Admin（key 0）与 未注册 则是一等过滤 key。
            if (e.Category != LogEntryCategory.Compile)
            {
                HashSet<int> keys = _criteria.VisibleMemberKeys;
                if (keys != null && !keys.Contains(e.MemberKey)) return false;
                HashSet<int> hidden = _criteria.HiddenMemberKeys;
                if (hidden != null && hidden.Contains(e.MemberKey)) return false;

                switch (_criteria.NetTagMode)
                {
                    case NetTagFilterMode.Server: if (e.NetTag != NetTag.Server) return false; break;
                    case NetTagFilterMode.Client: if (e.NetTag != NetTag.Client) return false; break;
                }
            }

            return true;
        }

        private bool MatchesSearch(DebugxLogEntry e)
        {
            if (e.SearchId != _searchId)
            {
                int id = _searchId;
                bool hit = MatchesAnyText(e);
                if (_searchId != id) hit = MatchesAnyText(e); // the regex was given up midway. 途中放弃了正则。
                e.SearchHit = hit;
                e.SearchId = _searchId;
            }
            return e.SearchHit;
        }

        /// <summary>
        /// For an entry the search found: whether only its stack trace matches, so that the row has nothing to highlight.
        /// 用于搜索命中的条目：是否只有堆栈命中，即行里没有可高亮的地方。
        /// </summary>
        internal bool FoundOnlyInStack(DebugxLogEntry e) =>
            _query.SearchStackTrace && !_query.IsEmpty && !MatchesShownText(e);

        private bool MatchesAnyText(DebugxLogEntry e) =>
            MatchesShownText(e) || _query.SearchStackTrace && MatchesText(e.StackTrace);

        private bool MatchesShownText(DebugxLogEntry e)
        {
            if (MatchesText(e.PlainText)) return true;
            if (!string.IsNullOrEmpty(e.MemberSignature) && MatchesText(e.MemberSignature)) return true;
            return MatchesText(e.Header); // the row shows the member's header too. 行里也显示成员的 header。
        }

        private bool MatchesText(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            if (_regex != null)
            {
                try
                {
                    long start = Stopwatch.GetTimestamp();
                    bool hit = _regex.IsMatch(text);
                    ChargeRegexTime(start);
                    return hit;
                }
                catch (RegexMatchTimeoutException)
                {
                    GiveUpRegex();
                    return false; // MatchesSearch starts over. 由 MatchesSearch 重新匹配。
                }
            }

#if UNITY_EDITOR || ENABLE_MONO
            if (_plainRegex != null) return _plainRegex.IsMatch(text);
#endif

            StringComparison cmp = _query.CaseSensitive
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;
            return text.IndexOf(_query.Text, cmp) >= 0;
        }
    }
}

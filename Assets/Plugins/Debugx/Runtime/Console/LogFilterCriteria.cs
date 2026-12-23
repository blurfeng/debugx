using System.Collections.Generic;

namespace DebugxLog.Console
{
    /// <summary>
    /// A search query: the text plus its matching options. Plain data; the compiled regex lives in <see cref="LogFilter"/>.
    /// 一次搜索查询：文本加匹配选项。纯数据；编译后的正则位于 <see cref="LogFilter"/>。
    /// </summary>
    public struct SearchQuery
    {
        /// <summary>Search text. 搜索文本。</summary>
        public string Text;
        /// <summary>Treat <see cref="Text"/> as a regular expression. 将 <see cref="Text"/> 视为正则表达式。</summary>
        public bool UseRegex;
        /// <summary>Case-sensitive matching. 区分大小写。</summary>
        public bool CaseSensitive;
        /// <summary>Also match against the stack trace, not just the message. 除消息外也匹配堆栈。</summary>
        public bool SearchStackTrace;

        /// <summary>Whether the query has no text (matches everything). 查询是否无文本（匹配全部）。</summary>
        public bool IsEmpty => string.IsNullOrEmpty(Text);
    }

    /// <summary>
    /// Net-tag filter mode for the Console. 控制台的网络标签过滤模式。
    /// </summary>
    public enum NetTagFilterMode
    {
        /// <summary>Show all entries regardless of net tag. 显示全部，忽略网络标签。</summary>
        All,
        /// <summary>Only entries tagged Server. 仅显示带 Server 标签的条目。</summary>
        Server,
        /// <summary>Only entries tagged Client. 仅显示带 Client 标签的条目。</summary>
        Client,
    }

    /// <summary>
    /// The full set of Console filter conditions. A plain, UI-agnostic POCO: the Editor Console and the runtime Console
    /// both just fill it from their controls, then hand it to a <see cref="LogFilter"/>. All conditions combine with AND.
    /// Console 全部过滤条件的集合。一个与 UI 无关的纯 POCO：Editor 版与运行时版 Console 都只是用各自控件填充它，
    /// 再交给 <see cref="LogFilter"/>。所有条件按 AND 组合。
    /// </summary>
    public sealed class LogFilterCriteria
    {
        /// <summary>Show Log-severity entries. 显示 Log 级别条目。</summary>
        public bool ShowLog = true;
        /// <summary>Show Warning-severity entries. 显示 Warning 级别条目。</summary>
        public bool ShowWarning = true;
        /// <summary>Show Error-severity entries (Error/Assert/Exception). 显示 Error 级别条目（Error/Assert/Exception）。</summary>
        public bool ShowError = true;

        /// <summary>
        /// Only show Debugx logs and logs a rule put under a member (hide "Uncategorized" and compile messages).
        /// 仅显示 Debugx 日志与由规则归入成员的日志（隐藏“未分类”与编译消息）。
        /// </summary>
        public bool OnlyDebugx = false;

        /// <summary>
        /// Visible member keys. Null means "no member filter, all visible". A non-null set (including an empty one)
        /// shows only entries whose <see cref="DebugxLogEntry.MemberKey"/> is in the set (include
        /// <see cref="DebugxLogEntry.UncategorizedKey"/> to keep non-Debugx logs visible; an empty set shows none).
        /// 可见成员 key。Null 表示“无成员过滤，全部可见”。非 null 集合（含空集）仅显示 <see cref="DebugxLogEntry.MemberKey"/>
        /// 在集合中的条目（加入 <see cref="DebugxLogEntry.UncategorizedKey"/> 可保留非 Debugx 日志；空集表示不显示任何条目）。
        /// </summary>
        public HashSet<int> VisibleMemberKeys;

        /// <summary>
        /// Member keys to hide; null or empty hides none. Unlike <see cref="VisibleMemberKeys"/>, a member added later stays
        /// visible, so this is what a Console keeps between sessions. Both apply.
        /// 要隐藏的成员 key；null 或空集表示不隐藏。与 <see cref="VisibleMemberKeys"/> 不同，之后新增的成员默认看得见，
        /// 所以跨会话保存的是它。两者同时生效。
        /// </summary>
        internal HashSet<int> HiddenMemberKeys;

        /// <summary>The search query. 搜索查询。</summary>
        public SearchQuery Search;

        /// <summary>
        /// Net-tag filter. <see cref="NetTagFilterMode.All"/> disables it (the default, so consoles that never set it
        /// are unaffected). 网络标签过滤。<see cref="NetTagFilterMode.All"/> 表示不过滤（默认值，故从不设置它的 Console 不受影响）。
        /// </summary>
        public NetTagFilterMode NetTagMode = NetTagFilterMode.All;

        /// <summary>
        /// Every member key an entry can carry: the configured members plus the pseudo-members Admin (LogAdm, key 0),
        /// Unregistered and Uncategorized. Used to turn "all members" into an explicit set before narrowing it, so a
        /// member that hasn't logged yet is covered too.
        /// 条目可能携带的全部成员 key：配置的成员，加上伪成员 Admin（LogAdm，key 0）、未注册与未分类。用于在收窄之前把
        /// “全部成员”具体化为显式集合，从而也覆盖尚未打印过的成员。
        /// </summary>
        public static HashSet<int> CreateAllMemberKeySet()
        {
            var set = new HashSet<int>();
            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            if (settings != null && settings.members != null)
            {
                foreach (DebugxMemberInfo m in settings.members)
                    if (m != null) set.Add(m.key);
            }
            if (settings != null && settings.AdminInfo != null) set.Add(settings.AdminInfo.key);
            set.Add(DebugxRawLog.UnregisteredKey);
            set.Add(DebugxLogEntry.UncategorizedKey);
            return set;
        }
    }
}

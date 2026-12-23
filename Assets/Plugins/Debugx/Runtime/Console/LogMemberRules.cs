using System;
using System.Collections.Generic;

namespace DebugxLog.Console
{
    /// <summary>What a <see cref="LogMemberRule"/> compares its text with. <see cref="LogMemberRule"/> 拿什么来比较。</summary>
    public enum LogMemberRuleType
    {
        /// <summary>
        /// The start of the log's text, without rich-text tags and without the device prefix of a player's log.
        /// 日志文本的开头，不含富文本标签，也不含玩家程序日志的设备前缀。
        /// </summary>
        TextStart,
        /// <summary>The namespace of the code that logged, child namespaces included. 打印日志的代码的命名空间，含子命名空间。</summary>
        Namespace,
        /// <summary>The assembly of the code that logged, without ".dll". 打印日志的代码所在的程序集，不带 ".dll"。</summary>
        Assembly,
    }

    /// <summary>
    /// Puts logs not printed by Debugx under a member; see <see cref="DebugxLogCollector.SetMemberRules"/>. Case-sensitive.
    /// 把非 Debugx 日志归入某个成员；见 <see cref="DebugxLogCollector.SetMemberRules"/>。区分大小写。
    /// </summary>
    public readonly struct LogMemberRule
    {
        /// <summary>What to compare with. 拿什么来比较。</summary>
        public readonly LogMemberRuleType Type;
        /// <summary>The text to match. 匹配内容。</summary>
        public readonly string Match;
        /// <summary>Key of the member. 成员的 key。</summary>
        public readonly int MemberKey;

        public LogMemberRule(LogMemberRuleType type, string match, int memberKey)
        {
            Type = type;
            Match = match;
            MemberKey = memberKey;
        }
    }

    /// <summary>
    /// The rules in effect, each with its member. Main thread only.
    /// 生效的规则，各自带着成员。仅限主线程。
    /// </summary>
    internal sealed class LogMemberRules
    {
        private readonly List<(LogMemberRuleType Type, string Match, DebugxMemberInfo Member)> _rules =
            new List<(LogMemberRuleType, string, DebugxMemberInfo)>();

        /// <summary>
        /// Null when no rule can match: an empty text or a member the project doesn't have (deleted) leaves a rule out.
        /// 没有任何规则能匹配时返回 null：内容为空、或成员已不存在（被删除）的规则不算。
        /// </summary>
        public static LogMemberRules Create(IEnumerable<LogMemberRule> rules)
        {
            var result = new LogMemberRules();
            if (rules != null)
            {
                foreach (LogMemberRule rule in rules)
                {
                    string match = rule.Type == LogMemberRuleType.TextStart ? rule.Match : rule.Match?.Trim();
                    if (string.IsNullOrEmpty(match)) continue;
                    DebugxMemberInfo[] members = DebugxProjectSettings.Instance.members;
                    DebugxMemberInfo member = members == null ? null : Array.Find(members, m => m != null && m.key == rule.MemberKey);
                    if (member != null) result._rules.Add((rule.Type, match, member));
                }
            }
            return result._rules.Count == 0 ? null : result;
        }

        /// <summary>
        /// The same log as an entry of the first matching rule's member, or <paramref name="entry"/> itself when none matches.
        /// It still counts as not printed by Debugx (<see cref="DebugxLogEntry.IsDebugx"/>).
        /// 同一条日志，归入第一条匹配规则的成员；都不匹配时原样返回 <paramref name="entry"/>。它仍算不是 Debugx 打的
        /// （<see cref="DebugxLogEntry.IsDebugx"/>）。
        /// </summary>
        public DebugxLogEntry Apply(DebugxLogEntry entry)
        {
            string text = null, caller = null;
            foreach ((LogMemberRuleType type, string match, DebugxMemberInfo member) in _rules)
            {
                bool hit;
                if (type == LogMemberRuleType.TextStart)
                {
                    if (text == null) text = VisibleText(entry);
                    hit = text.StartsWith(match, StringComparison.Ordinal);
                }
                else
                {
                    // Reading the stack is the expensive part, so only once a rule asks for it. 解析堆栈最费时，有规则要用才做。
                    if (caller == null) caller = StackTraceParser.FindCallerType(entry.StackTrace, entry.LogType) ?? string.Empty;
                    hit = caller.Length > 0 && (type == LogMemberRuleType.Namespace
                        ? caller.Length > match.Length && caller[match.Length] == '.' && caller.StartsWith(match, StringComparison.Ordinal)
                        : StackTraceParser.AssemblyNameOf(caller) == match);
                }
                if (!hit) continue;

                return new DebugxLogEntry(
                    entry.LogType, entry.RichText, entry.PlainText, entry.StackTrace,
                    member.key, member.signature, string.IsNullOrEmpty(member.color) ? null : member.color,
                    member.haveHeader ? member.header : null,
                    entry.NetTag, entry.IsDebugx, LogEntryCategory.Member,
                    entry.Timestamp, entry.SequenceId, entry.ContextId);
            }
            return entry;
        }

        private static string VisibleText(DebugxLogEntry entry)
        {
            int prefix = ConsoleTextUtil.DevicePrefixLength(entry.RichText);
            return (prefix == 0 ? entry.PlainText : ConsoleTextUtil.StripRichText(entry.RichText.Substring(prefix))) ?? string.Empty;
        }
    }
}

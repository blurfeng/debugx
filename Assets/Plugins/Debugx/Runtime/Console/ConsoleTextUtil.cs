using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DebugxLog.Console
{
    /// <summary>
    /// Small text helpers for the Console shared layer. Thread-safe (compiled static Regex, no shared mutable state).
    /// Console 共享层的小文本工具。线程安全（编译期静态 Regex，无共享可变状态）。
    /// </summary>
    public static class ConsoleTextUtil
    {
        // Strips the common Unity rich-text tags so a message can be matched/collapsed as plain text.
        // Targets the tag set Unity's Console understands; leaves other '<...>' (e.g. generics) untouched.
        // 剥去常见的 Unity 富文本标签，使消息可作为纯文本用于匹配/折叠。
        // 仅针对 Unity Console 识别的标签集合；不动其它 '<...>'（如泛型）。
        // CultureInvariant 使 IgnoreCase 折叠不随运行区域变化：否则土耳其/阿塞拜疆区域下含字母 i 的大写标签
        // （如 <I>、<SIZE>、<ALIGN>）会剥不掉，导致同一消息在不同区域的 PlainText 不一致（影响折叠与搜索）。
        // CultureInvariant keeps IgnoreCase folding stable across locales: without it, uppercase tags containing the
        // letter i (e.g. <I>, <SIZE>, <ALIGN>) fail to strip under Turkish/Azerbaijani cultures, so the same message
        // yields different PlainText per locale (breaking collapsing and search).
        private const string RichTagPattern =
            @"</?(?:color|b|i|size|material|quad|u|s|sub|sup|mark|align|alpha|font)(?:=[^>]*)?>";
        private const RegexOptions TagOptions =
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex _richTextRegex = new Regex(RichTagPattern, TagOptions);

        // The same tag set anchored at a given index (\G), so callers walking rich text skip exactly the tags
        // StripRichText removes and treat any other '<' (List<int>, hp <= 0, <null>) as visible text.
        // 同一标签集合，锚定在指定下标（\G），使遍历富文本的调用方恰好跳过 StripRichText 会移除的标签，其他 '<'
        // （List<int>、hp <= 0、<null>）都当作可见文本。
        private static readonly Regex _richTagAtRegex = new Regex(@"\G" + RichTagPattern, TagOptions);

        /// <summary>Puts text on the clipboard; the tests swap it, to leave the user's alone. 把文字放进剪贴板；测试会换掉它，不动用户的剪贴板。</summary>
        internal static Action<string> Copy = text => GUIUtility.systemCopyBuffer = text;

        /// <summary>
        /// Returns the message with recognized Unity rich-text tags removed. Null/empty inputs pass through.
        /// 返回移除了已识别 Unity 富文本标签的消息。null/空输入原样返回。
        /// </summary>
        public static string StripRichText(string message)
        {
            // No '<' means no tag: skip the regex, which runs on every log's producing thread and is interpreted under
            // IL2CPP (RegexOptions.Compiled has no effect there).
            // 没有 '<' 就不可能有标签：跳过正则。它在每条日志的产生线程上执行，IL2CPP 下 RegexOptions.Compiled 不生效、只能解释执行。
            if (string.IsNullOrEmpty(message) || message.IndexOf('<') < 0) return message;
            return _richTextRegex.Replace(message, string.Empty);
        }

        /// <summary>
        /// Length of the recognized rich-text tag starting at <paramref name="index"/>, or 0 when the character there is
        /// visible text (including a literal '&lt;').
        /// 从 <paramref name="index"/> 开始的已识别富文本标签的长度；该处是可见文本（包括字面量 '&lt;'）时返回 0。
        /// </summary>
        public static int RichTagLengthAt(string text, int index)
        {
            if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length || text[index] != '<') return 0;
            Match m = _richTagAtRegex.Match(text, index);
            return m.Success ? m.Length : 0;
        }

        /// <summary>
        /// Length of the prefix Unity's editor puts before a connected player's log (<c>&lt;i&gt;AndroidPlayer "name"&lt;/i&gt; </c>),
        /// or 0 when the text has none.
        /// Unity 编辑器加在已连接玩家程序日志前面的前缀（<c>&lt;i&gt;AndroidPlayer "名字"&lt;/i&gt; </c>）的长度；没有该前缀时返回 0。
        /// </summary>
        internal static int DevicePrefixLength(string text)
        {
            const string start = "<i>", end = "\"</i> ";
            if (text == null || !text.StartsWith(start, StringComparison.Ordinal)) return 0;
            int i = text.IndexOf(end, StringComparison.Ordinal);
            return i < 0 || text.IndexOf('\n', 0, i) >= 0 ? 0 : i + end.Length;
        }

        /// <summary>
        /// The rich text both Consoles show for an entry. The colour Debugx put around a member's log is adjusted to be readable
        /// (<see cref="ConsoleColorUtil.MemberText"/>), and the parts Debugx put in front can be left out for a Console that shows
        /// them as labels: the Debugx tag, the net tag and the member's signature. What the project put there itself, the device
        /// prefix, the header and "UnregisteredMember" stay. A text that doesn't start the way Debugx writes it keeps
        /// all of it. For display only: search, collapsing and Copy use the entry's own texts.
        /// 两个 Console 为一条日志显示的富文本。Debugx 给成员日志加的颜色会换算成看得清的（<see cref="ConsoleColorUtil.MemberText"/>）；
        /// 用标签显示成员的 Console 还可以去掉 Debugx 加在前面的几段：Debugx 标签、网络标签、成员签名。项目自己加的文字、设备前缀、
        /// header 与 “UnregisteredMember” 保留。开头不是 Debugx 的写法时，文字一段都不去掉。只用于显示：搜索、折叠、复制都用条目自己的文本。
        /// </summary>
        /// <param name="entry">The log. 日志。</param>
        /// <param name="hidePrefix">Leave the parts out; false keeps the whole text. 去掉那几段；为 false 时保留全文。</param>
        /// <param name="hideTime">With <paramref name="hidePrefix"/>, also leave out the time in the text when it is the entry's own
        /// (the Console shows it in a column). 与 <paramref name="hidePrefix"/> 一起用：文本里的时间与条目的时间相同时也去掉（Console 用一列显示它）。</param>
        /// <param name="darkSkin">Shown on a dark background. 显示在深色底上。</param>
        /// <param name="enough">How many characters the caller needs: a longer text may come back cut somewhere after them, so that
        /// a list row doesn't copy a huge message. 调用方需要的字符数：更长的文本可能在这之后被截断，免得列表行复制整段超长消息。</param>
        internal static string ShownText(DebugxLogEntry entry, bool hidePrefix, bool hideTime, bool darkSkin, int enough = int.MaxValue) =>
            DebugxTextParser.ShownText(entry, hidePrefix, hideTime, darkSkin, enough);

        /// <summary>Max characters shown in a list row (it only ever shows one line). 列表行最多显示的字符数（行只显示一行）。</summary>
        public const int RowTextMaxLength = 512;

        /// <summary>Max characters shown in the detail pane; Copy still copies the full text. 详情面板最多显示的字符数；Copy 仍复制全文。</summary>
        public const int DetailTextMaxLength = 10000;

        /// <summary>
        /// At most <paramref name="maxLength"/> characters of <paramref name="richText"/> (when cut, plus "…" and the closing
        /// tags of the tags left open), never cutting through a rich-text tag. A log carrying a huge payload (JSON, a dump)
        /// would otherwise become one giant label that is rebuilt on every bind / repaint (and past ~16k glyphs exceeds UI
        /// Toolkit's per-element vertex limit).
        /// 最多保留 <paramref name="richText"/> 的 <paramref name="maxLength"/> 个字符（截断时再加 "…"，以及仍未闭合标签的闭合标签），
        /// 不会从富文本标签中间截断。
        /// 否则携带超大内容（JSON、转储）的日志会变成一个巨型标签，每次绑定/重绘都要重建（超过约 1.6 万字形还会超出 UI Toolkit 单元素顶点上限）。
        /// </summary>
        public static string Truncate(string richText, int maxLength)
        {
            if (string.IsNullOrEmpty(richText) || richText.Length <= maxLength) return richText;

            // Walk to the cut skipping whole recognized tags only (a literal '<', as in "hp < 0", is text), so the cut never
            // splits a tag; note the tags still open there and close them after "…": IMGUI (the Editor's list rows) shows an
            // unclosed tag as raw text.
            // 走到截断点，只整段跳过已识别的标签（字面量 '<'，如 "hp < 0"，是普通文本），使截断不会切开标签；记下截断处仍未闭合的标签，
            // 在 "…" 之后补上闭合：IMGUI（Editor 的列表行）会把未闭合的标签原样显示出来。
            int cut = maxLength;
            List<string> open = null;
            for (int i = 0; i < cut;)
            {
                int len = RichTagLengthAt(richText, i);
                if (len == 0) { i++; continue; }
                if (i + len > cut) { cut = i; break; } // don't cut a tag in half. 不把标签截成两半。

                if (richText[i + 1] == '/')
                {
                    if (open != null && open.Count > 0) open.RemoveAt(open.Count - 1);
                }
                else
                {
                    int nameEnd = i + 1;
                    while (richText[nameEnd] != '=' && richText[nameEnd] != '>') nameEnd++;
                    string tag = richText.Substring(i + 1, nameEnd - i - 1);
                    if (tag != "quad") (open ?? (open = new List<string>())).Add(tag); // <quad> has no closing tag. <quad> 没有闭合标签。
                }
                i += len;
            }

            var sb = new StringBuilder(cut + 16);
            sb.Append(richText, 0, cut).Append('…');
            if (open != null)
                for (int k = open.Count - 1; k >= 0; k--) sb.Append("</").Append(open[k]).Append('>');
            return sb.ToString();
        }

        /// <summary>
        /// Row timestamp text, culture-invariant ("HH:mm:ss"), shared by the Editor and runtime Consoles.
        /// 行时间戳文本（与区域无关的 "HH:mm:ss"），Editor 与运行时 Console 共用。
        /// </summary>
        public static string FormatTime(DateTime time) => time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

        /// <summary>
        /// Clipboard text for copied entries: each plain message, optionally followed by its stack with Debugx's own
        /// [HideInCallstack] forwarder frames removed (matching the visible stack); a blank line separates stacked entries.
        /// 复制条目的剪贴板文本：每条为纯文本消息，可选附上堆栈（剔除 Debugx 自身的 [HideInCallstack] 转发帧，与可见堆栈一致）；
        /// 带堆栈的多条之间以空行分隔。
        /// </summary>
        public static string FormatEntriesForCopy(IReadOnlyList<DebugxLogEntry> entries, bool withStack)
        {
            if (entries == null || entries.Count == 0) return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                DebugxLogEntry e = entries[i];
                sb.Append(e.PlainText);
                if (!withStack) continue;

                string stack = StackTraceParser.StripHiddenFrames(e.StackTrace);
                if (!string.IsNullOrEmpty(stack))
                    sb.Append('\n').Append(stack).Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }
    }
}

using System;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DebugxLog.Console
{
    /// <summary>
    /// Restores the member of a Debugx log that arrived as text only, which is how a connected player's logs reach the
    /// editor: the text Debugx.LogCreator composed, behind the device prefix Unity adds. Prefers missing a log to
    /// misreading one: the tag must open the text (or follow the device prefix), so a log quoting "[Debugx]" is left alone.
    /// A member that doesn't print its signature can't be told and stays Uncategorized.
    /// 还原只以文本形式到达的 Debugx 日志的成员。已连接的玩家程序的日志就是这样到编辑器的：Debugx.LogCreator 拼好的文本，前面有 Unity 加的
    /// 设备前缀。宁可认不出，也不认错：标签必须在文本开头（或紧跟设备前缀），所以只是引用了 "[Debugx]" 的日志不受影响。
    /// 不打印签名的成员认不出来，仍是未分类。
    /// </summary>
    internal static class DebugxTextParser
    {
        private const string SignatureStart = "[Sig: ";
        private const string UnregisteredStart = " UnregisteredMember : ";

        // The net tag and the time (its digits are groups 2 to 4). The time's separator depends on the player's culture.
        // 网络标签与时间（数字是第 2 ~ 4 组）。时间的分隔符随玩家程序的区域设置而变。
        private static readonly Regex _tagsRegex = new Regex(
            @"\G(?:(Server|Client): )?(?<time> \[([0-9]{2})[^0-9]{1,3}([0-9]{2})[^0-9]{1,3}([0-9]{2})\] )?", RegexOptions.CultureInvariant);

        /// <summary>
        /// The same log as an entry of its member, or <paramref name="entry"/> itself when its text isn't recognized.
        /// Main thread only (reads the project settings).
        /// 同一条日志，归入其成员；认不出文本时原样返回 <paramref name="entry"/>。仅限主线程（要读项目设置）。
        /// </summary>
        public static DebugxLogEntry Restore(DebugxLogEntry entry)
        {
            string text = entry.RichText;
            int pos = ConsoleTextUtil.DevicePrefixLength(text);
            if (!At(text, pos, DebugxProjectSettings.DebugxTag)) return entry;

            Match tags = _tagsRegex.Match(text, pos + DebugxProjectSettings.DebugxTag.Length);
            pos = tags.Index + tags.Length;

            DebugxMemberInfo member = null;
            if (At(text, pos, UnregisteredStart))
            {
                pos += UnregisteredStart.Length;
            }
            else if (At(text, pos, SignatureStart) && text.IndexOf("] ", pos, StringComparison.Ordinal) >= 0)
            {
                // A signature this project doesn't have (e.g. a deleted member) counts as unregistered; it stays in the text.
                // 本工程没有的签名（如已删除的成员）算未注册，签名留在文本里。
                member = FindMember(text, pos + SignatureStart.Length);
                if (member != null) pos += SignatureStart.Length + member.signature.Length + "] ".Length;
            }
            else
            {
                return entry;
            }

            // Unity ends a player's log with blank lines. Unity 会在玩家程序的日志末尾加空行。
            string plain = ConsoleTextUtil.StripRichText(text.Substring(pos)).TrimEnd('\r', '\n');
            bool hasHeader = member != null && member.haveHeader;
            if (hasHeader)
            {
                string header = ConsoleTextUtil.StripRichText(member.header) + " : ";
                if (At(plain, 0, header)) plain = plain.Substring(header.Length);
            }

            NetTag netTag = !tags.Groups[1].Success ? NetTag.None : tags.Groups[1].Value == "Server" ? NetTag.Server : NetTag.Client;
            LogEntryCategory category = member == null ? LogEntryCategory.Unregistered
                : member.key == 0 ? LogEntryCategory.Admin : LogEntryCategory.Member;
            return entry.WithMember(
                plain, member?.key ?? DebugxRawLog.UnregisteredKey, member?.signature,
                string.IsNullOrEmpty(member?.color) ? null : member.color, hasHeader ? member.header : null,
                netTag, true, category);
        }

        /// <summary>See <see cref="ConsoleTextUtil.ShownText"/>. 见 <see cref="ConsoleTextUtil.ShownText"/>。</summary>
        public static string ShownText(DebugxLogEntry entry, bool hidePrefix, bool hideTime, bool darkSkin, int enough)
        {
            string text = entry.RichText;
            if (!entry.IsDebugx || string.IsNullOrEmpty(text)) return text;

            const string colorStart = "<color=#";
            string head;
            if (!TrySkipPrefix(entry, out int start, out int pos, out Match tags))
            {
                // Such as the project's own text in front: only the colour can still be found. 例如前面有项目自己加的文字：只剩颜色还能找到。
                pos = string.IsNullOrEmpty(entry.ColorHex) ? -1
                    : text.IndexOf(colorStart + entry.ColorHex + ">", 0, Math.Min(text.Length, 1024), StringComparison.Ordinal);
                if (pos < 0) return text;
                head = text.Substring(0, pos);
            }
            else if (!hidePrefix)
            {
                head = text.Substring(0, pos);
            }
            else
            {
                head = text.Substring(0, start);
                Group time = tags.Groups["time"];
                // A player's clock may differ from the time column, which has the time the editor got the log.
                // 真机的钟可能与时间列不同：时间列是编辑器收到日志的时间。
                if (time.Success && !(hideTime && tags.Groups[2].Value + tags.Groups[3].Value + tags.Groups[4].Value
                    == entry.Timestamp.ToString("HHmmss", CultureInfo.InvariantCulture)))
                    head += time.Value.Substring(1);
            }

            if (At(text, pos, colorStart) && ColorUtility.TryParseHtmlString("#" + entry.ColorHex, out Color color))
            {
                int end = text.IndexOf('>', pos);
                if (end > 0)
                {
                    head += colorStart + ColorUtility.ToHtmlStringRGB(ConsoleColorUtil.MemberText(color, darkSkin)) + ">";
                    pos = end + 1;
                }
            }

            const int margin = 256; // so that a tag at the cut stays whole. 使截断处的标签保持完整。
            int rest = text.Length - pos;
            return head + text.Substring(pos, rest - margin > enough ? enough + margin : rest);
        }

        // Where the prefix Debugx.LogCreator wrote begins and ends; false when any part of it isn't as expected.
        // Debugx.LogCreator 写的前缀从哪里开始、到哪里结束；有任何一段对不上就返回 false。
        private static bool TrySkipPrefix(DebugxLogEntry entry, out int start, out int end, out Match tags)
        {
            string text = entry.RichText;
            start = ConsoleTextUtil.DevicePrefixLength(text);
            end = 0;
            tags = null;
            if (!At(text, start, DebugxProjectSettings.DebugxTag)) return false;

            tags = _tagsRegex.Match(text, start + DebugxProjectSettings.DebugxTag.Length);
            end = tags.Index + tags.Length;
            string signature = SignatureStart + entry.MemberSignature + "] ";
            if (entry.MemberSignature != null && At(text, end, signature)) end += signature.Length;
            else if (At(text, end, " ")) end++;
            // The signature of a member this project doesn't have stays, as in Restore. 本工程没有的成员，签名留着，与 Restore 一致。
            else return entry.Category == LogEntryCategory.Unregistered && At(text, end, SignatureStart);
            return true;
        }

        // The longest signature wins, since a signature may contain "] " itself. 取最长的签名，因为签名本身可能含有 "] "。
        private static DebugxMemberInfo FindMember(string text, int pos)
        {
            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            DebugxMemberInfo found = Matches(settings.AdminInfo) ? settings.AdminInfo : null;
            if (settings.members == null) return found;
            foreach (DebugxMemberInfo m in settings.members)
                if (Matches(m) && (found == null || m.signature.Length > found.signature.Length)) found = m;
            return found;

            bool Matches(DebugxMemberInfo m) => !string.IsNullOrEmpty(m?.signature) &&
                At(text, pos, m.signature) && At(text, pos + m.signature.Length, "] ");
        }

        private static bool At(string text, int pos, string part) =>
            text != null && string.CompareOrdinal(text, pos, part, 0, part.Length) == 0;
    }
}

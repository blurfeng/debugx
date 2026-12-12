using System;
using DebugxLog.Console;
using NUnit.Framework;
using UnityEngine;

namespace DebugxLog.Tests
{
    // Appendix A4: the search also matches the member's header, which the row shows.
    // 附录 A4：搜索也匹配成员的 header（行里会显示它）。
    public class LogFilterTests
    {
        private static DebugxLogEntry Entry(string plain, string header) =>
            new DebugxLogEntry(LogType.Log, plain, plain, "", 1, "Blur", "ffffff", header,
                NetTag.None, true, LogEntryCategory.Member, DateTime.Now, 1);

        private static bool Visible(DebugxLogEntry e, string search)
        {
            var filter = new LogFilter();
            filter.SetCriteria(new LogFilterCriteria { Search = new SearchQuery { Text = search } });
            return filter.IsVisible(e);
        }

        [Test]
        public void Search_MatchesHeader()
        {
            DebugxLogEntry e = Entry("connected", "NetHeader");
            Assert.IsTrue(Visible(e, "netheader"), "header, case-insensitive");
            Assert.IsTrue(Visible(e, "connected"), "message");
            Assert.IsTrue(Visible(e, "blur"), "signature");
            Assert.IsFalse(Visible(e, "nothing-like-this"));
            Assert.IsFalse(Visible(Entry("connected", null), "netheader"), "no header, no match");
        }
    }
}

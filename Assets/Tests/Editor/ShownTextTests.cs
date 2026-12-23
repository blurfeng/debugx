using System;
using System.Linq;
using DebugxLog.Console;
using NUnit.Framework;
using UnityEngine;

namespace DebugxLog.Tests
{
    // P4-5: the text both Consoles show for a log, with the parts Debugx put in front left out. PlayerLogTests runs the same on
    // the texts the DLL really composes.
    // P4-5：两个 Console 为一条日志显示的文本，去掉 Debugx 加在前面的几段。PlayerLogTests 用 DLL 实际拼出来的文本再验一遍。
    public class ShownTextTests
    {
        private static readonly DateTime Time = new DateTime(2026, 1, 1, 12, 34, 56);

        private static DebugxLogEntry Entry(string rich, string signature = "Blur", string color = null,
            LogEntryCategory category = LogEntryCategory.Member, bool isDebugx = true) =>
            new DebugxLogEntry(LogType.Log, rich, "plain", "", 1, signature, color, null, NetTag.None, isDebugx, category, Time, 1);

        private static string Shown(DebugxLogEntry e, bool hideTime = true) => ConsoleTextUtil.ShownText(e, true, hideTime, true);

        [TestCase("[Debugx][Sig: Blur] m", "m")]
        [TestCase("[Debugx] m", "m", TestName = "Member that doesn't write its name")]
        [TestCase("[Debugx]Server: [Sig: Blur] m", "m")]
        [TestCase("[Debugx]Client:  m", "m")]
        [TestCase("[Debugx][Sig: Blur] H : m", "H : m")]
        [TestCase("[Debugx][Sig: Blur] ", "")]
        [TestCase("[Debugx][Sig: Blur] [Debugx][Sig: Net] z", "[Debugx][Sig: Net] z")]
        [TestCase("[Debugx] [12:34:56] [Sig: Blur] m", "m")]
        [TestCase("[Debugx]Server:  [12.34.56] [Sig: Blur] m", "m")]
        [TestCase("[Debugx] [12:34:55] [Sig: Blur] m", "[12:34:55] m", TestName = "Another clock than the time column's")]
        [TestCase("<i>AndroidPlayer \"P\"</i> [Debugx][Sig: Blur] m", "<i>AndroidPlayer \"P\"</i> m")]
        [TestCase("[Debugx][Sig: Blur] m (frame 3)", "m (frame 3)")]
        [TestCase("[7] [Debugx][Sig: Blur] m", "[7] [Debugx][Sig: Blur] m", TestName = "The project's own text in front")]
        [TestCase("[Debugx][Sig: Other] m", "[Debugx][Sig: Other] m")]
        [TestCase("[Debugx][Sig: Blur]m", "[Debugx][Sig: Blur]m")]
        [TestCase("[Debugx]x[Sig: Blur] m", "[Debugx]x[Sig: Blur] m")]
        [TestCase("[Debugx]", "[Debugx]")]
        [TestCase("", "")]
        [TestCase(null, null)]
        public void Prefix_IsLeftOut_OrTheTextStaysAsItIs(string rich, string expected) => Assert.AreEqual(expected, Shown(Entry(rich)));

        [TestCase("a] b.*(x)$")]
        [TestCase("<b>Bold</b>")]
        [TestCase("")]
        public void AnySignature_IsLeftOut(string signature) =>
            Assert.AreEqual("m", Shown(Entry($"[Debugx][Sig: {signature}] m", signature)));

        [Test]
        public void TimeStays_WhileTheColumnIsOff() =>
            Assert.AreEqual("[12:34:56] m", Shown(Entry("[Debugx] [12:34:56] [Sig: Blur] m"), hideTime: false));

        [Test]
        public void UnregisteredLogs_KeepWhatSaysSo()
        {
            DebugxLogEntry Unregistered(string rich) => Entry(rich, null, null, LogEntryCategory.Unregistered);
            Assert.AreEqual("UnregisteredMember : m", Shown(Unregistered("[Debugx]Server:  UnregisteredMember : m")));
            Assert.AreEqual("[Sig: Gone] <color=#FFFFFF>m</color>", Shown(Unregistered("[Debugx][Sig: Gone] <color=#FFFFFF>m</color>")));
        }

        [Test]
        public void LogsOfARule_AndOtherLogs_StayAsTheyAre()
        {
            const string rich = "[Debugx][Sig: Blur] <color=#000000>m</color>";
            Assert.AreEqual(rich, Shown(Entry(rich, color: "000000", isDebugx: false)));
        }

        [Test]
        public void MemberColour_ReadsOnTheSkin_AndTheMessagesOwnStays([Values] bool hidePrefix)
        {
            const string prefix = "[Debugx][Sig: Blur] ", message = "<color=#FFFFFF>own</color> m</color>";
            string head = hidePrefix ? "" : prefix;
            string On(bool dark, string color) =>
                ConsoleTextUtil.ShownText(Entry($"{prefix}<color=#{color}>{message}", color: color), hidePrefix, true, dark);

            Assert.AreEqual(head + "<color=#FFFFFF>" + message, On(true, "FFFFFF"), "readable as it is");
            string light = On(false, "FFFFFF");
            StringAssert.StartsWith(head + "<color=#", light);
            StringAssert.EndsWith(">" + message, light);
            StringAssert.DoesNotStartWith(head + "<color=#FFFFFF>", light, "white doesn't read on the light skin");
            StringAssert.DoesNotContain("<color=#FFFFFF>m", ConsoleTextUtil.ShownText(
                Entry("[7] " + prefix + "<color=#FFFFFF>m</color>", color: "FFFFFF"), hidePrefix, true, false), "behind the project's own text too");
            // Without a colour of the member's, the one at the start is the message's. 成员没有颜色时，开头的颜色是消息自己的。
            Assert.AreEqual(head + "<color=#000000>x</color>", ConsoleTextUtil.ShownText(
                Entry(prefix + "<color=#000000>x</color>"), hidePrefix, true, true));
        }

        // A row cuts the text itself; both ways give the same. 行会自己截断；两种做法结果相同。
        [Test]
        public void ALongText_ComesBackWithAsMuchAsARowNeeds()
        {
            DebugxLogEntry e = Entry("[Debugx][Sig: Blur] <color=#FFFFFF><b>" + new string('x', 100000) + "</b></color>", color: "FFFFFF");
            string some = ConsoleTextUtil.ShownText(e, true, true, true, ConsoleTextUtil.RowTextMaxLength);
            Assert.Less(some.Length, 1000);
            Assert.AreEqual(ConsoleListUtil.RowText(Shown(e)), ConsoleListUtil.RowText(some));
            StringAssert.EndsWith("…</b></color>", ConsoleListUtil.RowText(some));
        }

        [TestCase("m", true, false)]
        [TestCase("Blur", true, false)]
        [TestCase("Loader", true, true)]
        [TestCase("Loader", false, false)]
        [TestCase("", true, false)]
        public void FoundOnlyInStack(string search, bool searchStack, bool expected)
        {
            var filter = new LogFilter();
            filter.SetCriteria(new LogFilterCriteria { Search = new SearchQuery { Text = search, SearchStackTrace = searchStack } });
            var e = new DebugxLogEntry(LogType.Log, "m", "m", "Loader:Finish ()", 1, "Blur", null, null,
                NetTag.None, true, LogEntryCategory.Member, Time, 1);
            Assert.AreEqual(expected, filter.FoundOnlyInStack(e));
        }
    }
}

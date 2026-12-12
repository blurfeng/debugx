using DebugxLog.Console;
using NUnit.Framework;

namespace DebugxLog.Tests
{
    public class ConsoleTextUtilTests
    {
        [Test]
        public void ShortOrNull_ReturnsInputUnchanged()
        {
            Assert.IsNull(ConsoleTextUtil.Truncate(null, 5));
            string s = "abc";
            Assert.AreSame(s, ConsoleTextUtil.Truncate(s, 3));
        }

        // Audit item 12: a literal '<' is text, so it must not pull the cut point forward.
        // 审查第 12 条：字面量 '<' 是普通文本，不能把截断点提前。
        [Test]
        public void LiteralLessThan_DoesNotCutEarly()
        {
            // The audit's example: a '>' later in the payload used to make "hp < 0, dump=..." shrink to "hp …".
            // 报告里的例子：负载后面出现 '>' 时，"hp < 0, dump=..." 以前会缩成 "hp …"。
            Assert.AreEqual("hp < 0, du…", ConsoleTextUtil.Truncate("hp < 0, dump={\"a\":1} -> done", 10));
            Assert.AreEqual("hp < 0 and…", ConsoleTextUtil.Truncate("hp < 0 and mana < 5", 10));
            Assert.AreEqual("List<int> …", ConsoleTextUtil.Truncate("List<int> items", 10));
        }

        [Test]
        public void TagOpenAtCut_IsClosedAfterEllipsis()
        {
            Assert.AreEqual("<color=#ff0000>abcde…</color>",
                ConsoleTextUtil.Truncate("<color=#ff0000>abcdefghij</color>", 20));
            Assert.AreEqual("<b><i>xxxx…</i></b>",
                ConsoleTextUtil.Truncate("<b><i>xxxxxxxxxx</i></b>", 10));
        }

        // <quad> stands alone: no "</quad>" is added after the cut. <quad> 单独成立：截断后不补 "</quad>"。
        [Test]
        public void QuadBeforeCut_IsNotClosed()
        {
            Assert.AreEqual("<b><quad>xxx…</b>", ConsoleTextUtil.Truncate("<b><quad>xxxxxxxxxx</b>", 12));
        }

        [Test]
        public void TagClosedBeforeCut_IsNotClosedAgain()
        {
            Assert.AreEqual("<b>ab</b>cde…", ConsoleTextUtil.Truncate("<b>ab</b>cdefghijk", 12));
        }

        [Test]
        public void CutInsideTag_MovesBeforeTheTag()
        {
            Assert.AreEqual("abc…", ConsoleTextUtil.Truncate("abc<b>def</b>", 5));
            Assert.AreEqual("<b>x</b>…", ConsoleTextUtil.Truncate("<b>x</b><color=red>yyyy</color>", 12));
        }

        [Test]
        public void StripRichText_RemovesOnlyKnownTags()
        {
            Assert.AreEqual("Boss spawned", ConsoleTextUtil.StripRichText("<b>Boss</b> <COLOR=#fff>spawned</color>"));
            Assert.AreEqual("List<int> hp < 0", ConsoleTextUtil.StripRichText("List<int> hp < 0"));
            Assert.AreEqual("", ConsoleTextUtil.StripRichText(""));
        }
    }
}

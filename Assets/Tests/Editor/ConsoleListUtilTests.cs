using System;
using System.Collections.Generic;
using System.Linq;
using DebugxLog.Console;
using NUnit.Framework;
using UnityEngine;

namespace DebugxLog.Tests
{
    public class ConsoleListUtilTests
    {
        private static SearchQuery Query(string text, bool regex = false, bool caseSensitive = false) =>
            new SearchQuery { Text = text, UseRegex = regex, CaseSensitive = caseSensitive };

        // Cutting first must give the same row as cutting the single-lined text (audit 20d).
        // 先截断与对单行化后的文本截断，行文本须相同（审查第 20 条 d）。
        [Test]
        public void RowText_EqualsTruncateOfSingleLinedText()
        {
            string tagAcrossCut = new string('a', 300) + "\r\n" + new string('b', 208) + "<color=#ff0000>" + new string('c', 50) + "</color>";
            string openTagManyLines = "<b>" + string.Concat(Enumerable.Repeat(new string('x', 49) + "\n", 20)) + "</b>";
            string[] inputs = { "", "a\r\nb", "<color=\nred>x</color>", tagAcrossCut, openTagManyLines };

            foreach (string s in inputs)
            {
                string expected = ConsoleTextUtil.Truncate(s.Replace('\r', ' ').Replace('\n', ' '), ConsoleTextUtil.RowTextMaxLength);
                Assert.AreEqual(expected, ConsoleListUtil.RowText(s), s.Length > 40 ? s.Substring(0, 40) : s);
            }
            Assert.AreEqual("", ConsoleListUtil.RowText(null));
            StringAssert.EndsWith("…", ConsoleListUtil.RowText(tagAcrossCut));
        }

        [Test]
        public void CountAndNoResultsText()
        {
            Assert.AreEqual("0", ConsoleListUtil.CountText(0));
            Assert.AreEqual("999", ConsoleListUtil.CountText(999));
            Assert.AreEqual("999+", ConsoleListUtil.CountText(1000));

            Assert.IsNull(ConsoleListUtil.NoResultsText(0, Query("")));
            Assert.IsNull(ConsoleListUtil.NoResultsText(3, Query("x")));
            Assert.AreEqual("No results for \"x\"", ConsoleListUtil.NoResultsText(0, Query("x")));
        }

        [Test]
        public void FindHits_SearchesVisibleTextAndMapsBackToRichIndices()
        {
            const string rich = "<b>Boss</b> hp < 0 <color=red>boss</color>";
            var hits = new List<int>();
            var richIndex = new List<int>();

            string visible = ConsoleListUtil.FindHits(rich, Query("boss"), hits, richIndex);

            Assert.AreEqual(ConsoleTextUtil.StripRichText(rich), visible);
            CollectionAssert.AreEqual(new[] { 0, 12 }, hits);
            Assert.AreEqual(visible.Length + 1, richIndex.Count);
            Assert.AreEqual(3, richIndex[0], "first visible char 'B' sits after <b>");
            Assert.AreEqual(rich.IndexOf("boss", StringComparison.Ordinal), richIndex[12]);
            Assert.AreEqual(rich.Length, richIndex[richIndex.Count - 1]);
        }

        [Test]
        public void FindHits_NonOverlappingCaseAndNoMatchRules()
        {
            var hits = new List<int>();

            Assert.AreEqual("aaa", ConsoleListUtil.FindHits("aaa", Query("aa"), hits));
            CollectionAssert.AreEqual(new[] { 0 }, hits);

            Assert.IsNotNull(ConsoleListUtil.FindHits("ABC", Query("b"), hits));
            Assert.IsNull(ConsoleListUtil.FindHits("ABC", Query("b", caseSensitive: true), hits));
            Assert.AreEqual(0, hits.Count, "hits are cleared even when nothing matches");

            Assert.IsNull(ConsoleListUtil.FindHits("abc", Query("b", regex: true), hits));
            Assert.IsNull(ConsoleListUtil.FindHits("abc", Query(""), hits));
            Assert.IsNull(ConsoleListUtil.FindHits(null, Query("b"), hits));
        }

        private static string Hits(string rich, SearchQuery query, List<int> starts, List<int> lengths, List<int> richIndex = null)
        {
            var filter = new LogFilter();
            filter.SetCriteria(new LogFilterCriteria { Search = query });
            return ConsoleListUtil.FindHits(rich, filter, starts, lengths, richIndex);
        }

        [Test]
        public void FindHits_Regex_GivesEachMatchItsLength()
        {
            const string rich = "<b>hp 7</b> < <color=red>120</color>";
            var starts = new List<int>();
            var lengths = new List<int>();
            var richIndex = new List<int>();

            Assert.AreEqual("hp 7 < 120", Hits(rich, Query(@"\d+", regex: true), starts, lengths, richIndex));
            CollectionAssert.AreEqual(new[] { 3, 7 }, starts);
            CollectionAssert.AreEqual(new[] { 1, 3 }, lengths);
            Assert.AreEqual(rich.IndexOf("120", StringComparison.Ordinal), richIndex[7]);
            Assert.AreEqual(rich.Length, richIndex[7 + 3]);

            Assert.IsNotNull(Hits("a HP", Query("hp$", regex: true), starts, lengths));
            Assert.IsNull(Hits("a HP", Query("hp$", regex: true, caseSensitive: true), starts, lengths));
            Assert.AreEqual(0, starts.Count);
            Assert.AreEqual(0, lengths.Count);
        }

        [Test]
        public void FindHits_Regex_SkipsEmptyMatches_JoinsTouchingOnes()
        {
            var starts = new List<int>();
            var lengths = new List<int>();

            Assert.IsNotNull(Hits("baac", Query("a*", regex: true), starts, lengths));
            CollectionAssert.AreEqual(new[] { 1 }, starts);
            CollectionAssert.AreEqual(new[] { 2 }, lengths);

            Assert.IsNull(Hits("bbb", Query("a*", regex: true), starts, lengths), "only empty matches");

            Assert.IsNotNull(Hits(new string('b', 5000), Query(".", regex: true), starts, lengths));
            CollectionAssert.AreEqual(new[] { 0 }, starts);
            CollectionAssert.AreEqual(new[] { 5000 }, lengths);
        }

        [Test]
        public void FindHits_WithFilter_PlainAndInvalidRegex()
        {
            var starts = new List<int>();
            var lengths = new List<int>();

            Assert.IsNotNull(Hits("<b>aa</b>aa", Query("aa"), starts, lengths));
            CollectionAssert.AreEqual(new[] { 0, 2 }, starts);
            CollectionAssert.AreEqual(new[] { 2, 2 }, lengths);

            Assert.IsNotNull(Hits("f(x)", Query("(x", regex: true), starts, lengths));
            CollectionAssert.AreEqual(new[] { 1 }, starts);
            CollectionAssert.AreEqual(new[] { 2 }, lengths);

            Assert.IsNull(Hits("abc", Query(""), starts, lengths));
            Assert.IsNull(Hits(null, Query("b"), starts, lengths));
        }
    }

    public class ListSelectionKeeperTests
    {
        private static DebugxLogEntry Entry(long id, string text = null, int member = 1) => new DebugxLogEntry(
            LogType.Log, text ?? "m" + id, text ?? "m" + id, "", member, null, null, null,
            NetTag.None, true, LogEntryCategory.Member, DateTime.Now, id);

        private static List<DebugxLogEntry> Range(int from, int to) =>
            Enumerable.Range(from, to - from + 1).Select(i => Entry(i)).ToList();

        private static List<CollapsedRow> Rows(List<DebugxLogEntry> visible, LogCollapser.Mode mode)
        {
            var rows = new List<CollapsedRow>();
            new LogCollapser().Build(visible, mode, rows);
            return rows;
        }

        private const LogCollapser.Mode Off = LogCollapser.Mode.Off;

        // Eviction shifts every row; the selection must follow its entries, not its indices.
        // 淘汰会让每一行偏移；选中须跟着条目走，而不是下标。
        [Test]
        public void NotCollapsed_SelectionFollowsEntriesAfterEviction()
        {
            var keeper = new ListSelectionKeeper();
            keeper.Capture(Rows(Range(1, 10), Off), new[] { 4, 6 }, 6, Off); // ids 5 and 7

            List<int> kept = keeper.Reconcile(Rows(Range(4, 13), Off), out int primary);

            CollectionAssert.AreEquivalent(new[] { 1, 3 }, kept);
            Assert.AreEqual(3, primary);
        }

        // ListView takes the first selected index for the primary row, so the list must start with it.
        // ListView 把选中列表的第一个当作主选中行，故返回的列表要以它开头。
        [Test]
        public void PrimaryRow_ComesFirst_OthersInListOrder()
        {
            var keeper = new ListSelectionKeeper();
            keeper.Capture(Rows(Range(1, 10), Off), new[] { 6, 1, 8, 4 }, 6, Off);

            List<int> kept = keeper.Reconcile(Rows(Range(1, 12), Off), out int primary);

            CollectionAssert.AreEqual(new[] { 6, 1, 4, 8 }, kept);
            Assert.AreEqual(6, primary);
        }

        [Test]
        public void PrimaryEvicted_OthersKept()
        {
            var keeper = new ListSelectionKeeper();
            keeper.Capture(Rows(Range(1, 10), Off), new[] { 0, 5 }, 0, Off); // ids 1 and 6

            List<int> kept = keeper.Reconcile(Rows(Range(4, 10), Off), out int primary);

            CollectionAssert.AreEqual(new[] { 2 }, kept);
            Assert.AreEqual(-1, primary);
        }

        [Test]
        public void AllEvicted_ReturnsEmpty_NoSelection_ReturnsNull()
        {
            var keeper = new ListSelectionKeeper();
            keeper.Capture(Rows(Range(1, 10), Off), new[] { 0, 1 }, 1, Off);
            List<int> kept = keeper.Reconcile(Rows(Range(5, 10), Off), out int primary);
            Assert.IsNotNull(kept);
            Assert.AreEqual(0, kept.Count);
            Assert.AreEqual(-1, primary);

            keeper.Capture(Rows(Range(1, 10), Off), new int[0], -1, Off);
            Assert.IsNull(keeper.Reconcile(Rows(Range(1, 10), Off), out _));
        }

        // Evicting a group's oldest entry changes its representative row; the selection stays on the group.
        // 淘汰组内最旧的条目会换掉该组的代表行；选中仍留在该组。
        [Test]
        public void Collapsed_SelectionStaysOnGroupWhenItsOldestIsEvicted()
        {
            const LogCollapser.Mode mode = LogCollapser.Mode.ByMessage;
            var all = new List<DebugxLogEntry> { Entry(1, "A"), Entry(2, "B"), Entry(3, "A"), Entry(4, "B") };
            var keeper = new ListSelectionKeeper();
            keeper.Capture(Rows(all, mode), new[] { 0 }, 0, mode); // group "A"

            var after = Rows(all.Skip(1).ToList(), mode); // rows: B (id 2), A (id 3)
            List<int> kept = keeper.Reconcile(after, out int primary);

            CollectionAssert.AreEqual(new[] { 1 }, kept);
            Assert.AreEqual(1, primary);
            Assert.AreEqual(3, after[1].Entry.SequenceId);
        }

        [Test]
        public void CollapsedByMember_SameTextDifferentMembers_StayApart()
        {
            const LogCollapser.Mode mode = LogCollapser.Mode.ByMemberAndMessage;
            var before = new List<DebugxLogEntry> { Entry(1, "A", member: 1), Entry(2, "A", member: 2) };
            var keeper = new ListSelectionKeeper();
            keeper.Capture(Rows(before, mode), new[] { 1 }, 1, mode); // member 2's row

            var after = Rows(new List<DebugxLogEntry> { Entry(2, "A", member: 2), Entry(3, "A", member: 1) }, mode);
            List<int> kept = keeper.Reconcile(after, out int primary);

            CollectionAssert.AreEqual(new[] { 0 }, kept);
            Assert.AreEqual(0, primary);
            Assert.AreEqual(2, after[0].Entry.MemberKey);
        }
    }
}

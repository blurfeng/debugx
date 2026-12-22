using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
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

        // ---------- P2-6: regex, match case, stack trace ----------

        private const string SlowRegex = "^(a+)+$";
        private static readonly string SlowText = new string('a', 60) + "!"; // would take years. 不设时限要跑很多年。

        private static LogFilterCriteria Criteria(string text, bool regex = false, bool matchCase = false, bool stack = false) =>
            new LogFilterCriteria { Search = new SearchQuery { Text = text, UseRegex = regex, CaseSensitive = matchCase, SearchStackTrace = stack } };

        private static DebugxLogEntry StackEntry(string plain, string stack = "") =>
            new DebugxLogEntry(LogType.Log, plain, plain, stack, 1, null, null, null,
                NetTag.None, true, LogEntryCategory.Member, DateTime.Now, 1);

        private static DebugxLogStore Store(params string[] messages)
        {
            var store = new DebugxLogStore(10000);
            foreach (string m in messages) store.Buffer.Add(StackEntry(m));
            return store;
        }

        private static string[] Shown(DebugxLogStore store) => store.Rows.Select(r => r.Entry.PlainText).ToArray();

        private static string[] Search(DebugxLogStore store, LogFilterCriteria criteria)
        {
            store.SetFilterCriteria(criteria);
            store.TryRebuildView();
            return Shown(store);
        }

        [Test]
        public void Options_RegexCaseAndStack()
        {
            var filter = new LogFilter();
            bool Hit(DebugxLogEntry e, LogFilterCriteria c)
            {
                filter.SetCriteria(c);
                Assert.AreEqual(SearchError.None, filter.SearchError);
                return filter.IsVisible(e);
            }

            DebugxLogEntry e = StackEntry("Boss 12 died", "Game.Spawner:Run ()");
            Assert.IsFalse(Hit(e, Criteria(@"boss \d+")));
            Assert.IsTrue(Hit(e, Criteria(@"boss \d+", regex: true)));
            Assert.IsFalse(Hit(e, Criteria(@"boss \d+", regex: true, matchCase: true)));
            Assert.IsTrue(Hit(e, Criteria("^Boss", regex: true, matchCase: true)));
            Assert.IsFalse(Hit(e, Criteria("boss", matchCase: true)));
            Assert.IsFalse(Hit(e, Criteria("spawner")));
            Assert.IsTrue(Hit(e, Criteria("spawner", stack: true)));
            Assert.IsTrue(Hit(e, Criteria("Spawner:R.n", regex: true, stack: true)));
            Assert.IsTrue(Hit(e, Criteria("z*", regex: true)), "a regex that matches nothing at all still matches");
        }

        // A search with stack traces matches case-insensitive text another way: same hits, and never "too slow".
        // 搜索堆栈时，不区分大小写的文本换了一种匹配方式：命中相同，也不会报“太慢”。
        [Test]
        public void SearchingStacks_MatchesTextLikeOrdinalIgnoreCase()
        {
            string[] texts = { @"C:\new\Temp", @"c:\NEW", "a+b (x) [1]", "A+B", "K", "k", "\u212A", "ſ", "S", "µ", "μ", "ς", "Σ", "İ", "ı", "I", "Straße", "é", "É", "日志 #1" };
            var filter = new LogFilter();
            foreach (string query in texts)
            {
                filter.SetCriteria(Criteria(query, stack: true));
                foreach (string text in texts)
                {
                    bool expected = text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    Assert.AreEqual(expected, filter.IsVisible(StackEntry("", text)), $"\"{query}\" in the stack \"{text}\"");
                    Assert.AreEqual(expected, filter.IsVisible(StackEntry(text)), $"\"{query}\" in the message \"{text}\"");
                }
                Assert.AreEqual(SearchError.None, filter.SearchError);
            }
        }

        // Compile errors carry no net tag, and must not disappear behind a kept Server / Client filter.
        // 编译错误没有网络标签，不能被留存的 Server / Client 过滤藏掉。
        [TestCase(NetTagFilterMode.Server)]
        [TestCase(NetTagFilterMode.Client)]
        public void NetTagFilter_KeepsCompileMessages(NetTagFilterMode mode)
        {
            var filter = new LogFilter();
            filter.SetCriteria(new LogFilterCriteria { NetTagMode = mode });
            DebugxLogEntry Untagged(LogEntryCategory category) => new DebugxLogEntry(LogType.Error, "e", "e", "",
                DebugxLogEntry.UncategorizedKey, null, null, null, NetTag.None, false, category, DateTime.Now, 1);
            Assert.IsTrue(filter.IsVisible(Untagged(LogEntryCategory.Compile)));
            Assert.IsFalse(filter.IsVisible(Untagged(LogEntryCategory.Uncategorized)));
        }

        // Turkish pairs 'I' with 'ı', not 'i'. 土耳其语里 'I' 的小写是 'ı'，不是 'i'。
        [Test]
        public void IgnoreCase_DoesNotDependOnTheCulture()
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                foreach (bool regex in new[] { false, true })
                {
                    CollectionAssert.AreEqual(new[] { "hit" }, Search(Store("hit"), Criteria("HIT", regex)));
                    CollectionAssert.AreEqual(new[] { "HIT" }, Search(Store("HIT"), Criteria("hit", regex)));
                }
                CollectionAssert.AreEqual(new[] { "HIT" }, Search(Store("HIT"), Criteria("(?i)hit", regex: true, matchCase: true)));
            }
            finally { CultureInfo.CurrentCulture = culture; }
        }

        [Test]
        public void InvalidRegex_IsReported_AndSearchedAsText()
        {
            DebugxLogStore store = Store("f(x)", "other");

            CollectionAssert.AreEqual(new[] { "f(x)" }, Search(store, Criteria("(", regex: true)));
            Assert.AreEqual(SearchError.InvalidRegex, store.Filter.SearchError);
            Assert.IsNotEmpty(store.Filter.InvalidRegexMessage);
            StringAssert.DoesNotStartWith("parsing", store.Filter.InvalidRegexMessage, "the regex itself is left out");

            CollectionAssert.AreEqual(new[] { "f(x)" }, Search(store, Criteria("(x|y)", regex: true)));
            Assert.AreEqual(SearchError.None, store.Filter.SearchError);
            Assert.IsNull(store.Filter.InvalidRegexMessage);
        }

        // The rows before the slow one matched the regex; they must not stay in a list that is then searched as text.
        // 慢的那条之前的行是按正则留下的；改按普通文本后不能还留在列表里。
        [Test]
        public void SlowRegex_WholeListIsSearchedAsText_AndNotTriedAgain()
        {
            DebugxLogStore store = Store("aaa", "first " + SlowRegex, SlowText, "last " + SlowRegex);
            var expected = new List<string> { "first " + SlowRegex, "last " + SlowRegex };

            Stopwatch watch = Stopwatch.StartNew();
            CollectionAssert.AreEqual(expected, Search(store, Criteria(SlowRegex, regex: true)));
            Assert.AreEqual(SearchError.RegexTooSlow, store.Filter.SearchError);
            Assert.Less(watch.ElapsedMilliseconds, 2000);

            // New logs and other filters: one more try each would add up to 200 x 0.2 s. 新日志与其他过滤：每次再试一遍的话要 200 x 0.2 秒。
            watch.Restart();
            for (int i = 0; i < 200; i++)
            {
                store.Buffer.Add(StackEntry(SlowText));
                LogFilterCriteria same = Criteria(SlowRegex, regex: true);
                same.ShowWarning = i % 2 == 0;
                CollectionAssert.AreEqual(expected, Search(store, same));
            }
            Assert.Less(watch.ElapsedMilliseconds, 2000);
            Assert.AreEqual(SearchError.RegexTooSlow, store.Filter.SearchError);

            // Another search starts afresh. 换一个搜索则重新开始。
            CollectionAssert.AreEqual(new[] { "aaa" }, Search(store, Criteria("^a+$", regex: true)));
            Assert.AreEqual(SearchError.None, store.Filter.SearchError);
        }

        // Without the store: an entry whose message was tried as a regex and whose header timed out is searched as text whole.
        // 不经 store：消息按正则试过、到 header 才超时的条目，要整条改按普通文本匹配。
        [Test]
        public void SlowRegex_GivenUpWithinOneEntry_MatchesItWholeAsText()
        {
            var filter = new LogFilter();
            filter.SetCriteria(Criteria(SlowRegex, regex: true));
            var e = new DebugxLogEntry(LogType.Log, "", "say " + SlowRegex, "", 1, null, null, SlowText,
                NetTag.None, true, LogEntryCategory.Member, DateTime.Now, 1);
            Assert.IsTrue(filter.IsVisible(e));
            Assert.AreEqual(SearchError.RegexTooSlow, filter.SearchError);
        }

        // A text the slow regex takes 10 - 40 ms on, on this machine. 让慢正则在本机上耗时 10 ~ 40 毫秒的文本。
        private static string AlmostSlowText()
        {
            var regex = new Regex(SlowRegex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            for (int n = 10; ; n++)
            {
                string text = new string('a', n) + "!";
                Stopwatch watch = Stopwatch.StartNew();
                regex.IsMatch(text);
                if (watch.ElapsedMilliseconds >= 10) return text;
            }
        }

        [Test]
        public void ManyMatchesBelowTheTimeout_StopAtTheTotal()
        {
            string text = AlmostSlowText();
            DebugxLogStore store = Store(Enumerable.Repeat(text, 1000).ToArray()); // 10 - 40 s in all. 合计 10 ~ 40 秒。

            Stopwatch watch = Stopwatch.StartNew();
            Assert.IsEmpty(Search(store, Criteria(SlowRegex, regex: true)));

            Assert.AreEqual(SearchError.RegexTooSlow, store.Filter.SearchError);
            Assert.Less(watch.ElapsedMilliseconds, 5000);
        }

        // Entries keep their result, so refreshes while logs stream in only match the new ones. 条目记住结果，日志不断进来时的刷新只匹配新条目。
        [Test]
        public void Refreshing_DoesNotMatchOldEntriesAgain()
        {
            string text = AlmostSlowText();
            DebugxLogStore store = Store(Enumerable.Repeat(text, 10).ToArray()); // up to 0.4 s. 至多 0.4 秒。
            Search(store, Criteria(SlowRegex, regex: true));
            Assert.AreEqual(SearchError.None, store.Filter.SearchError);

            for (int i = 0; i < 100; i++) // 10 - 40 s if every refresh matched all of them. 每次都全部重新匹配的话要 10 ~ 40 秒。
            {
                store.Buffer.Add(StackEntry("aaa"));
                Assert.IsTrue(store.TryRebuildView());
            }
            Assert.AreEqual(100, store.Rows.Count);
            Assert.AreEqual(SearchError.None, store.Filter.SearchError);
        }

        // The filter stops at the first match; highlighting looks for all of them and can be slow on its own.
        // 过滤找到第一处就停；高亮要找出全部，可能只有它慢。
        [Test]
        public void HighlightingTooSlow_RefiltersTheListAsText()
        {
            const string regex = "x|(a+)+$";
            DebugxLogStore store = Store("x " + SlowText, "literal " + regex);
            Assert.AreEqual(2, Search(store, Criteria(regex, regex: true)).Length);
            Assert.AreEqual(SearchError.None, store.Filter.SearchError);
            Assert.IsFalse(store.TryRebuildView(), "nothing changed");

            var starts = new List<int>();
            var lengths = new List<int>();
            Assert.IsNull(ConsoleListUtil.FindHits("x " + SlowText, store.Filter, starts, lengths));
            Assert.AreEqual(0, starts.Count);
            Assert.AreEqual(0, lengths.Count);
            Assert.AreEqual(SearchError.RegexTooSlow, store.Filter.SearchError);
            Assert.IsNotNull(ConsoleListUtil.FindHits("literal " + regex, store.Filter, starts, lengths));
            CollectionAssert.AreEqual(new[] { 8 }, starts);
            CollectionAssert.AreEqual(new[] { regex.Length }, lengths);

            Assert.IsTrue(store.TryRebuildView());
            CollectionAssert.AreEqual(new[] { "literal " + regex }, Shown(store));
            Assert.IsFalse(store.TryRebuildView(), "once");
        }
    }
}

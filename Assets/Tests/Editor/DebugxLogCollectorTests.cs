#if DEBUG_X // Debugx.Log calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.Log 调用会被编译移除。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using DebugxLog.Console;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DebugxLog.Tests
{
    // Two-channel pairing: mostly driven through the real Debugx.Log -> OnRawLog -> unityLogger path; channel orders that
    // path cannot produce on demand (nesting, the pending cap) call the private callbacks directly.
    // 双通道配对：大多经真实的 Debugx.Log -> OnRawLog -> unityLogger 路径驱动；该路径无法按需造出的通道顺序
    // （嵌套、待配对上限）直接调用私有回调。
    public class DebugxLogCollectorTests
    {
        // An unregistered key, so the result doesn't depend on which members the project defines or enables.
        // 用未注册的 key，使结果不依赖工程定义或开启了哪些成员。
        private const int Key = 987654;

        private DebugxLogCollector _collector;
        private readonly List<DebugxLogEntry> _entries = new List<DebugxLogEntry>();
        private bool _enableLog, _enableLogMember, _allowUnregistered;
        private int _onlyKey;
        private LogType _filter;

        [SetUp]
        public void SetUp()
        {
            _enableLog = Debugx.enableLog;
            _enableLogMember = Debugx.enableLogMember;
            _allowUnregistered = Debugx.allowUnregisteredMember;
            _onlyKey = Debugx.logThisKeyMemberOnly;
            _filter = Debug.unityLogger.filterLogType;
            Debugx.enableLog = Debugx.enableLogMember = Debugx.allowUnregisteredMember = true;
            Debugx.logThisKeyMemberOnly = 0;

            _entries.Clear();
            _collector = new DebugxLogCollector();
            _collector.EntryProduced += _entries.Add;
            _collector.Start();
        }

        [TearDown]
        public void TearDown()
        {
            _collector.Stop();
            Debug.unityLogger.filterLogType = _filter;
            Debugx.enableLog = _enableLog;
            Debugx.enableLogMember = _enableLogMember;
            Debugx.allowUnregisteredMember = _allowUnregistered;
            Debugx.logThisKeyMemberOnly = _onlyKey;
        }

        private static string Token(string name) => name + "-" + Guid.NewGuid().ToString("N");

        // Assemblies compiled against 3.0.0 call the constructor without contextId. 对着 3.0.0 编译的程序集调用的是没有 contextId 的构造函数。
        [Test]
        public void EntryConstructor_Of300_IsKept()
        {
            Assert.IsNotNull(typeof(DebugxLogEntry).GetConstructor(new[]
            {
                typeof(LogType), typeof(string), typeof(string), typeof(string), typeof(int), typeof(string), typeof(string), typeof(string),
                typeof(NetTag), typeof(bool), typeof(LogEntryCategory), typeof(DateTime), typeof(long),
            }));
        }

        private List<DebugxLogEntry> With(string token) => _entries.Where(e => e.RichText.Contains(token)).ToList();

        // Channel A fires, channel B is filtered out by unityLogger: leaves orphan metadata behind.
        // 通道 A 触发、通道 B 被 unityLogger 过滤：留下孤儿元数据。
        private static void LogOrphan(string token)
        {
            LogType filter = Debug.unityLogger.filterLogType;
            Debug.unityLogger.filterLogType = LogType.Error;
            Debugx.Log(Key, token);
            Debug.unityLogger.filterLogType = filter;
        }

        [Test]
        public void DebugxLog_BecomesOneMemberEntry()
        {
            string token = Token("paired");
            Debugx.Log(Key, token);
            _collector.Pump();

            var hits = With(token);
            Assert.AreEqual(1, hits.Count, "one Debugx log must yield exactly one entry (no duplicate from channel B)");
            Assert.IsTrue(hits[0].IsDebugx);
            Assert.AreEqual(DebugxRawLog.UnregisteredKey, hits[0].MemberKey); // unregistered keys share one sentinel. 未注册的 key 共用一个哨兵值。
            Assert.AreEqual(LogEntryCategory.Unregistered, hits[0].Category);
            Assert.AreEqual(token, hits[0].PlainText);
            StringAssert.StartsWith(DebugxProjectSettings.DebugxTag, hits[0].RichText);
        }

        [Test]
        public void PlainUnityLog_IsUncategorized()
        {
            string token = Token("plain");
            Debug.Log(token);
            _collector.Pump();

            var hits = With(token);
            Assert.AreEqual(1, hits.Count);
            Assert.IsFalse(hits[0].IsDebugx);
            Assert.AreEqual(LogEntryCategory.Uncategorized, hits[0].Category);
            Assert.AreEqual(DebugxLogEntry.UncategorizedKey, hits[0].MemberKey);
        }

        [Test]
        public void OrphanMetadata_NeverShows_AndNextLogStillPairs()
        {
            string orphan = Token("orphan");
            string paired = Token("paired");
            LogOrphan(orphan);
            Debugx.Log(Key, paired);
            _collector.Pump();

            Assert.AreEqual(0, With(orphan).Count, "a log Unity never delivered must not appear");
            var hits = With(paired);
            Assert.AreEqual(1, hits.Count);
            Assert.IsTrue(hits[0].IsDebugx);
            Assert.AreEqual(paired, hits[0].PlainText, "must pair with its own metadata, not the orphan's");
        }

        // A foreign log that merely contains "[Debugx]" must not take the pending metadata.
        // 只是含有 "[Debugx]" 的外部日志不能拿走待配对的元数据。
        [Test]
        public void ForeignTaggedLog_DoesNotStealPendingMetadata()
        {
            string orphan = Token("orphan");
            string foreign = Token("foreign");
            string paired = Token("paired");
            LogOrphan(orphan);
            Debug.Log(DebugxProjectSettings.DebugxTag + " " + foreign);
            Debugx.Log(Key, paired);
            _collector.Pump();

            var foreignHits = With(foreign);
            Assert.AreEqual(1, foreignHits.Count);
            Assert.IsFalse(foreignHits[0].IsDebugx);
            Assert.AreEqual(LogEntryCategory.Uncategorized, foreignHits[0].Category);

            var pairedHits = With(paired);
            Assert.AreEqual(1, pairedHits.Count);
            Assert.IsTrue(pairedHits[0].IsDebugx);
            Assert.AreEqual(0, With(orphan).Count);
        }

        // Audit item 17: a project logHandler that adds a prefix/suffix must not turn Debugx logs into Uncategorized.
        // 审查第 17 条：项目的 logHandler 加了前后缀，Debugx 日志也不能变成未分类。
        private sealed class AffixHandler : ILogHandler
        {
            public const string Prefix = "[12:00:00 f42] ", Suffix = " (frame end)";
            public ILogHandler Inner;
            public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args) =>
                Inner.LogFormat(logType, context, Prefix + format + Suffix, args);
            public void LogException(Exception exception, UnityEngine.Object context) => Inner.LogException(exception, context);
        }

        [Test]
        public void CustomLogHandlerWithPrefixAndSuffix_StillPairs()
        {
            string token = Token("affix");
            ILogHandler original = Debug.unityLogger.logHandler;
            Debug.unityLogger.logHandler = new AffixHandler { Inner = original };
            try { Debugx.Log(Key, token); }
            finally { Debug.unityLogger.logHandler = original; }
            _collector.Pump();

            var hits = With(token);
            Assert.AreEqual(1, hits.Count);
            Assert.IsTrue(hits[0].IsDebugx);
            Assert.AreEqual(LogEntryCategory.Unregistered, hits[0].Category);
            Assert.AreEqual(token, hits[0].PlainText);
            StringAssert.StartsWith(AffixHandler.Prefix + DebugxProjectSettings.DebugxTag, hits[0].RichText, "entry shows the text Unity received");
            StringAssert.EndsWith(AffixHandler.Suffix, hits[0].RichText);
        }

        // P2-4: the id can only be read on the main thread, so a log from any thread gets it in Pump.
        // P2-4：ID 只能在主线程读取，故无论日志来自哪个线程，都在 Pump 里取得。
        [Test]
        public void Context_BecomesItsIdInPump([Values(false, true)] bool background)
        {
            string token = Token("context");
            var go = new GameObject(token);
            try
            {
                void Log() => Debugx.Log(Key, token, go);
                if (background)
                {
                    var thread = new Thread(Log);
                    thread.Start();
                    thread.Join();
                }
                else Log();
                _collector.Pump();

                var hits = With(token);
                Assert.AreEqual(1, hits.Count);
                Assert.IsTrue(hits[0].IsDebugx);
                Assert.AreEqual(go.GetInstanceID(), hits[0].ContextId);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // Unity's log callback doesn't pass the object of a plain Debug.Log on. Unity 的日志回调不会带上普通 Debug.Log 的物体。
        [Test]
        public void WithoutAContext_IdIsZero()
        {
            string plain = Token("plain"), member = Token("member");
            var go = new GameObject(plain);
            try
            {
                Debug.Log(plain, go);
                Debugx.Log(Key, member);
                _collector.Pump();
                Assert.AreEqual(0, With(plain).Single().ContextId);
                Assert.AreEqual(0, With(member).Single().ContextId);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private sealed class ContextProbe : ScriptableObject { }

        // Logs with a context each, then destroys the objects, before or after Pump. Not inlined, so no reference stays on the
        // test's stack. 每条日志各带一个 context，之后在 Pump 之前或之后销毁这些物体。不内联，使测试的栈上不留引用。
        [MethodImpl(MethodImplOptions.NoInlining)]
        private List<WeakReference> LogThenDestroy(string token, int count, bool destroyBeforePump)
        {
            var objects = Enumerable.Range(0, count).Select(_ => ScriptableObject.CreateInstance<ContextProbe>()).ToList();
            foreach (ContextProbe o in objects) Debugx.Log(Key, token, o);
            if (!destroyBeforePump) _collector.Pump();
            var weak = objects.Select(o => new WeakReference(o)).ToList();
            foreach (ContextProbe o in objects) UnityEngine.Object.DestroyImmediate(o);
            if (destroyBeforePump) _collector.Pump();
            return weak;
        }

        // The entries stay in the Console for a long time; the objects must not stay with them. Unity's garbage collector scans the
        // stack conservatively and may keep a few by accident, so only "most of them are gone" can be asserted.
        // 条目会在 Console 里留很久，物体不能跟着留下。Unity 的垃圾回收对栈做保守扫描，可能误留几个，故只能断言“绝大多数已回收”。
        [UnityTest]
        public IEnumerator ContextObjects_AreLetGoAfterPump([Values(false, true)] bool destroyBeforePump)
        {
            const int count = 50;
            string token = Token("let-go");
            List<WeakReference> weak = LogThenDestroy(token, count, destroyBeforePump);
            Assert.AreEqual(count, With(token).Count, "every log must arrive, its object destroyed or not");

            yield return null; // an open Debugx Console holds them too, until its own Pump on the next editor update. 开着的 Debugx Console 也持有它们，直到下一次编辑器更新时它自己的 Pump。
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.Less(weak.Count(w => w.IsAlive), count / 2);
        }

        // ---- Channel order cases the real Debugx.Log path cannot produce on demand: drive the private callbacks. ----
        // ---- 真实 Debugx.Log 路径无法按需造出的通道顺序：直接驱动私有回调。 ----

        private void A(string message) => Call("OnRawLog", new DebugxRawLog(
            1, "Sig", null, null, false, DebugxLogCategory.Member, LogType.Log, message,
            DebugxProjectSettings.DebugxTag + " " + message, false, false, false, DateTime.Now, message));

        private void B(string message) => Call("OnUnityLog", DebugxProjectSettings.DebugxTag + " " + message, "", LogType.Log);

        private void Call(string method, params object[] args)
        {
            var m = typeof(DebugxLogCollector).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(m, $"DebugxLogCollector.{method} not found; update this test after renaming it.");
            m.Invoke(_collector, args);
        }

        // (PlainText, IsDebugx) of each produced entry, in order. 每条产出条目的 (PlainText, IsDebugx)，按顺序。
        private List<string> Produced()
        {
            _collector.Pump();
            return _entries.Select(e => (e.IsDebugx ? "D:" : "U:") + e.PlainText).ToList();
        }

        // A log printed from inside another log's handling: A1, A2, B2, B1. Both pair.
        // 在另一条日志的处理过程中再打的日志：A1、A2、B2、B1。两条都能配上。
        [Test]
        public void NestedLogs_BothPair()
        {
            A("outer"); A("inner"); B("inner"); B("outer");
            CollectionAssert.AreEqual(new[] { "D:inner", "D:outer" }, Produced());
        }

        // An orphan "Loading" must not grab the later "Loading failed" (newest pending wins).
        // 孤儿 "Loading" 不能抢走之后的 "Loading failed"（最新的待配对项优先）。
        [Test]
        public void OlderOrphanWithSamePrefix_DoesNotStealLaterLog()
        {
            A("Loading"); A("Loading failed"); B("Loading failed");
            _collector.Pump();
            Assert.AreEqual(1, _entries.Count);
            Assert.IsTrue(_entries[0].IsDebugx);
            Assert.AreEqual("Loading failed", _entries[0].PlainText);
        }

        // The same with a log handler that adds a prefix, so only the containing match can pair: the text holds both
        // "[Debugx] Loading" and "[Debugx] Loading failed", and the newest pending one must win.
        // 同上，但 logHandler 加了前缀，只能靠包含匹配配对：文本同时包含 "[Debugx] Loading" 与 "[Debugx] Loading failed"，必须是最新的待配对项胜出。
        [Test]
        public void ContainedMatch_NewestPendingWins()
        {
            A("Loading"); A("Loading failed");
            Call("OnUnityLog", "[t] " + DebugxProjectSettings.DebugxTag + " Loading failed", "", LogType.Log);
            CollectionAssert.AreEqual(new[] { "D:Loading failed" }, Produced());
        }

        // A nested log filtered out by filterLogType leaves a newer orphan whose text lies inside the outer log's text: the
        // outer log still pairs with its own metadata (an exact match wins over a containing one), and the orphan stays
        // pending for a later log with exactly its text.
        // 被 filterLogType 滤掉的嵌套日志留下一条更新的孤儿，其文本恰好落在外层日志文本之内：外层日志仍配回自己的元数据
        //（完全相等优先于包含），孤儿继续等待，之后与文本完全相同的日志配对。
        [Test]
        public void ExactMatch_WinsOverNewerContainedOrphan()
        {
            A("inner (retry)"); A("inner"); B("inner (retry)");
            CollectionAssert.AreEqual(new[] { "D:inner (retry)" }, Produced());
            B("inner");
            CollectionAssert.AreEqual(new[] { "D:inner (retry)", "D:inner" }, Produced());
        }

        [Test]
        public void ForeignTaggedLog_LeavesPendingMetadataInPlace()
        {
            A("waiting"); B("something else"); B("waiting");
            CollectionAssert.AreEqual(new[] { "U:" + DebugxProjectSettings.DebugxTag + " something else", "D:waiting" }, Produced());
        }

        [Test]
        public void PendingMetadata_IsCappedAt16_OldestDropped()
        {
            for (int i = 0; i <= 16; i++) A($"cap-{i:00}");
            B("cap-00"); B("cap-01");
            CollectionAssert.AreEqual(new[] { "U:" + DebugxProjectSettings.DebugxTag + " cap-00", "D:cap-01" }, Produced());
        }

        // The legacy 13-argument constructor fills MessageText from rawMessage, never null.
        // 旧的 13 参数构造函数由 rawMessage 算出 MessageText，且绝不为 null。
        private sealed class NullToString { public override string ToString() => null; }

        [Test]
        public void RawLogLegacyConstructor_MessageTextIsNeverNull()
        {
            DebugxRawLog Legacy(object msg) => new DebugxRawLog(
                1, "Sig", null, null, false, DebugxLogCategory.Member, LogType.Log, msg, "[Debugx] x", false, false, false, DateTime.Now);

            Assert.AreEqual("", Legacy(null).MessageText);
            Assert.AreEqual("", Legacy(new NullToString()).MessageText);
            Assert.AreEqual("42", Legacy(42).MessageText);
        }
    }
}
#endif

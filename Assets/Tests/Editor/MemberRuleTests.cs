#if DEBUG_X // Debugx.Log calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.Log 调用会被编译移除。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // Rules that put logs not printed by Debugx under a member. The stacks written out here are the ones Unity really gives
    // (2022.3 and 6000.3, Mono and IL2CPP). 把非 Debugx 日志归入成员的规则。这里写出来的堆栈都取自 Unity 实际给出的（2022.3 与 6000.3、Mono 与 IL2CPP）。
    public class MemberRuleTests
    {
        private const string Device = "<i>AndroidPlayer \"Pixel\"</i> ";

        private readonly List<DebugxLogEntry> _entries = new List<DebugxLogEntry>();
        private DebugxLogCollector _collector;
        private DebugxMemberInfo[] _members;

        [SetUp]
        public void SetUp()
        {
            _members = DebugxProjectSettings.Instance.members;
            DebugxProjectSettings.Instance.members = new[]
            {
                new DebugxMemberInfo(1, "One") { color = "FF8000", header = "Head", haveHeader = true },
                new DebugxMemberInfo(2, "Two"),
            };
            _entries.Clear();
            _collector = new DebugxLogCollector();
            _collector.EntryProduced += _entries.Add;
            _collector.Start();
        }

        [TearDown]
        public void TearDown()
        {
            _collector.Stop();
            DebugxProjectSettings.Instance.members = _members;
        }

        private static LogMemberRule Text(string match, int key = 1) => new LogMemberRule(LogMemberRuleType.TextStart, match, key);
        private static LogMemberRule Namespace(string match, int key = 1) => new LogMemberRule(LogMemberRuleType.Namespace, match, key);
        private static LogMemberRule Assembly(string match, int key = 1) => new LogMemberRule(LogMemberRuleType.Assembly, match, key);
        private void Rules(params LogMemberRule[] rules) => _collector.SetMemberRules(rules);

        // Member key of a log that arrives with this text and stack. 带着这段文本与堆栈到达的日志的成员 key。
        private int KeyOf(string text, string stack = null, LogType type = LogType.Log)
        {
            _entries.Clear();
            _collector.InjectExternal(type, text, stack);
            _collector.Pump();
            return _entries.Single().MemberKey;
        }

        private int KeyOf(Action log)
        {
            _collector.Pump(); // setting LogAssert.ignoreFailingMessages logs too. 设置 LogAssert.ignoreFailingMessages 时也会打一条日志。
            _entries.Clear();
            log();
            _collector.Pump();
            return _entries.Single().MemberKey;
        }

        private const int None = DebugxLogEntry.UncategorizedKey;

        [Test]
        public void ChangingAMembersKey_KeepsItsRules()
        {
            var move = typeof(DebugxLog.Editor.DebugxTools).Assembly.GetType("DebugxLog.Editor.DebugxProjectSettingsProvider")
                .GetMethod("MoveMemberRules", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var rules = new[] { new DebugxMemberRuleAsset { memberKey = 1 }, new DebugxMemberRuleAsset { memberKey = 2 }, new DebugxMemberRuleAsset { memberKey = 1 } };
            move.Invoke(null, new object[] { rules, 1, 5 });
            CollectionAssert.AreEqual(new[] { 5, 2, 5 }, rules.Select(r => r.memberKey));
            move.Invoke(null, new object[] { null, 1, 5 }); // a settings asset from before the rules. 还没有规则的旧设置资源。
        }

        [Test]
        public void Match_ChangesTheMemberDataOnly()
        {
            Rules(Text("[Net]"));
            long id = _collector.InjectExternal(LogType.Warning, "[Net] <b>x</b>", "stack");
            _collector.Pump();
            DebugxLogEntry e = _entries.Single();
            Assert.AreEqual((LogEntryCategory.Member, 1, "One", "FF8000", "Head"), (e.Category, e.MemberKey, e.MemberSignature, e.ColorHex, e.Header));
            Assert.AreEqual((LogType.Warning, "[Net] <b>x</b>", "[Net] x", "stack", id, NetTag.None),
                (e.LogType, e.RichText, e.PlainText, e.StackTrace, e.SequenceId, e.NetTag));
            Assert.IsFalse(e.IsDebugx, "it is still not printed by Debugx");
        }

        [TestCase("[Net] x", 1)]
        [TestCase("<color=#fff>[Net]</color> x", 1)]
        [TestCase(Device + "[Net] x\n\n", 1)]
        [TestCase(Device + "<b>[Net]</b> x", 1)]
        [TestCase("[net] x", None)]
        [TestCase(" [Net] x", None)]
        [TestCase("a [Net] x", None)]
        [TestCase("", None)]
        [TestCase("AndroidPlayer [Net]", None)]
        public void TextStart(string text, int key)
        {
            Rules(Text("[Net]"));
            Assert.AreEqual(key, KeyOf(text));
        }

        // P3-R: a log printed by the ToString() of another log's message. P3-R：另一条日志的消息在 ToString() 里打的日志。
        [Test]
        public void NestedLog_BelongsToTheCodeThatPrintedIt()
        {
            Rules(Namespace("B", 2), Namespace("A"));
            Assert.AreEqual(1, KeyOf("x", "UnityEngine.Debug:Log (object)\nA.Foo:ToString ()\nUnityEngine.Logger:GetString (object)\n" +
                "UnityEngine.Logger:Log (UnityEngine.LogType,object)\nUnityEngine.Debug:Log (object)\nB.Bar:Run ()"));
        }

        // P3-R: IL2CPP names a coroutine of a class without a namespace like this; the engine frame that runs it isn't the caller.
        // P3-R：没有命名空间的类，IL2CPP 这样写它的协程；运行它的引擎帧不是调用者。
        [TestCase("<Co>d__5:MoveNext()")]
        [TestCase("<>c:<Run>b__0_0()")]
        public void Il2cppFrameWithoutANamespace_IsNotTakenForTheEngine(string frame)
        {
            Rules(Namespace("UnityEngine"), Assembly("UnityEngine.CoreModule"));
            Assert.AreEqual(None, KeyOf("x", "UnityEngine.Debug:Log(Object)\n" + frame +
                "\nUnityEngine.SetupCoroutine:InvokeMoveNext(IEnumerator, IntPtr)"));
        }

        [TestCase("A.B.Foo:Run ()", 1)]
        [TestCase("A.B.C.Foo:Run () (at Assets/X.cs:1)", 1)]
        [TestCase("A.B.Foo/<>c:<Run>b__0_0 ()", 1)]
        [TestCase("A.B.<Co>d__5:MoveNext()", 1)] // IL2CPP
        [TestCase("A.BC.Foo:Run ()", None)]
        [TestCase("A.B:Run ()", None)] // a type named B in namespace A. 命名空间 A 里名叫 B 的类型。
        [TestCase("a.b.Foo:Run ()", None)]
        [TestCase("Foo:Run ()", None)]
        [TestCase("X.Foo:Run ()\nA.B.Foo:Run ()", None)] // only the caller counts. 只看调用者。
        public void NamespaceOfTheCaller(string frames, int key)
        {
            Rules(Namespace("A.B"));
            Assert.AreEqual(key, KeyOf("x", "UnityEngine.Debug:Log (object)\n" + frames + "\n"));
        }

        [TestCase("UnityEngine.Logger:Log (UnityEngine.LogType,object)\nA.Foo:Run ()")]
        [TestCase("UnityEngine.MonoBehaviour:print (object)\nA.Foo:Run ()")]
        [TestCase("System.Collections.Generic.List`1<object>:ForEach (System.Action`1<object>)\nA.Foo:Run ()")]
        [TestCase("Assertion failure. Value was False\nExpected: True\nUnityEngine.Assertions.Assert:IsTrue (bool,string)\nA.Foo:Run ()")]
        [TestCase("UnityEngine.DebugLogHandler:LogFormat (UnityEngine.LogType,UnityEngine.Object,string,object[])\n" +
                  "B.Handler:LogFormat (UnityEngine.LogType,UnityEngine.Object,string,object[]) (at Assets/H.cs:5)\nUnityEngine.Debug:Log (object)\nA.Foo:Run ()")]
        [TestCase("UnityEngine.Debug:Log (object)\nDebugxLogger:LogBlur (object,bool,bool)\nA.Foo:Run ()")]
        public void FramesInFrontOfTheCaller_AreSkipped(string stack)
        {
            Rules(Namespace("B", 2), Namespace("System", 2), Namespace("UnityEngine", 2), Namespace("A"));
            Assert.AreEqual(1, KeyOf("x", stack));
        }

        [TestCase("A.Foo.Run () (at Assets/X.cs:1)")]
        [TestCase("A.Foo+<>c.<Run>b__8_4 () (at <d64679adee9545448832b5c75abe6e4a>:0)")]
        [TestCase("A.Foo`1[T].M[U] () (at Assets/X.cs:1)")]
        [TestCase("A.Foo.Run[T] (T x)")]
        [TestCase("A.Foo.<Run>g__Local|8_10 (System.Int32 i) (at Assets/X.cs:1)")]
        [TestCase("A.Foo..ctor ()")]
        [TestCase("Parameter name: index\nSystem.Collections.Generic.List`1[T].get_Item (System.Int32 index) (at <1071a2cb>:0)\nA.Foo.Run ()")]
        [TestCase("UnityEngine.Object+MarshalledUnityObject.TryThrowEditorNullExceptionObject (UnityEngine.Object o, System.String p) (at <de88>:0)\n" +
                  "UnityEngine.Bindings.ThrowHelper.ThrowNullReferenceException (System.Object obj) (at <de88>:0)\nUnityEngine.GameObject.SetActive (System.Boolean value) (at <de88>:0)\nA.Foo.Run ()")]
        [TestCase("UnityEngine.Debug:LogException(Exception)\nA.Foo:Run() (at Assets/Probe.cs:24)")] // never thrown. 从未抛出。
        public void Exception_BelongsToTheCodeThatThrewIt(string stack)
        {
            Rules(Namespace("B", 2), Namespace("UnityEngine", 2), Namespace("A"));
            Assert.AreEqual(1, KeyOf("Exception: x", stack + "\nB.Bar.Catch ()\nUnityEngine.Debug:LogException(Exception)\nB.Bar:Catch()", LogType.Exception));
        }

        [Test]
        public void EngineMessage_BelongsToTheEngine()
        {
            Rules(Namespace("A"), Namespace("UnityEngine", 2));
            Assert.AreEqual(2, KeyOf("Can't add component", "UnityEngine.GameObject:AddComponent<UnityEngine.Camera> ()\nA.Foo:Run ()"));
        }

        private static class Generic<T>
        {
            public static void Log() => Debug.Log("generic");
        }

        // Not a lambda: Unity leaves the outer type out of its name here, so its assembly can't be told.
        // 不用 lambda：此时 Unity 打出的名字里没有外层类型，查不出程序集。
        private static void NotThrown() => Debug.LogException(new Exception("not thrown"));

        [HideInCallstack]
        private static void Hidden() => Debug.Log("hidden");

        // Real logs, with the stack Unity gives them. 真实的日志，堆栈由 Unity 给出。
        [Test]
        public void RealLogs_AreTracedToTheirNamespaceAndAssembly([Values] bool byAssembly)
        {
            LogAssert.ignoreFailingMessages = true;
            Rules(byAssembly
                ? new[] { Assembly("mscorlib", 2), Assembly("UnityEngine.CoreModule", 2), Assembly("Debugx.Tests", 2), Assembly(" Debugx.Tests.Editor ") }
                : new[] { Namespace("System", 2), Namespace("DebugxLog.Test", 2), Namespace("DebugxLog.Tests") });
            int captured = 3;
            void Local() => Debug.LogWarning("local");
            Assert.AreEqual(1, KeyOf(() => Debug.Log("lambda")));
            Assert.AreEqual(1, KeyOf(() => Debug.LogFormat("closure {0}", captured)));
            Assert.AreEqual(1, KeyOf(Local));
            Assert.AreEqual(1, KeyOf(Generic<int>.Log));
            Assert.AreEqual(1, KeyOf(() => new List<object> { "direct" }.ForEach(Debug.Log)));
            Assert.AreEqual(1, KeyOf(NotThrown));
            Assert.AreEqual(1, KeyOf(() =>
            {
                try { new List<int>().RemoveAt(3); }
                catch (Exception e) { Debug.LogException(e); }
            }));
        }

        // The rule sees the same frame as a double click does. 规则看的是双击跳到的那一帧。
        [Test]
        public void HiddenFrames_AreSkipped()
        {
            KeyOf(Hidden);
            string stack = _entries.Single().StackTrace;
            int hiddenAt = stack.IndexOf("MemberRuleTests:Hidden", StringComparison.Ordinal);
            Assert.Greater(hiddenAt, 0, stack);
            Rules(Namespace("DebugxLog.Tests", 2), Namespace("A"));
            Assert.AreEqual(1, KeyOf("x", stack.Substring(0, stack.IndexOf('\n', hiddenAt)) + "\nA.Foo:Run ()"));
        }

        [Test]
        public void FirstMatchWins()
        {
            const string stack = "UnityEngine.Debug:Log (object)\nA.B.Foo:Run ()";
            Rules(Namespace("X"), Namespace("A", 2), Text("[Net]"));
            Assert.AreEqual(2, KeyOf("[Net] x", stack));
            Rules(Text("[Net]"), Namespace("A", 2));
            Assert.AreEqual(1, KeyOf("[Net] x", stack));
        }

        [Test]
        public void WithoutAStack_OnlyTheTextRulesApply([Values(null, "", "\n", "(at Assets/X.cs:3)")] string stack)
        {
            Rules(Namespace("A"), Assembly("Assembly-CSharp"), Text("[Net]", 2));
            Assert.AreEqual(None, KeyOf("x", stack));
            Assert.AreEqual(2, KeyOf("[Net] x", stack));
        }

        // Neither may swallow every log. 两者都不能把所有日志吞掉。
        [Test]
        public void RulesOfADeletedMember_AndEmptyOnes_AreIgnored()
        {
            Rules(Text("[Net]", 99), Text(""), Text(null), Namespace(" "), Text("[Net]", 2));
            Assert.AreEqual(2, KeyOf("[Net] x", "A.Foo:Run ()"));
            Assert.AreEqual(None, KeyOf("x", "A.Foo:Run ()"));
            Rules(Text("[Net]", 99));
            Assert.AreEqual(None, KeyOf("[Net] x"));
            _collector.SetMemberRules(null);
            Assert.AreEqual(None, KeyOf("[Net] x"));
        }

        [Test]
        public void CompileMessages_AndLogsThatHaveAMember_AreLeftAlone()
        {
            Rules(Text("["), Namespace("DebugxLog"));
            _collector.InjectExternal(LogType.Error, "[x] error CS0001", null, LogEntryCategory.Compile);
            _collector.InjectExternal(LogType.Log, Device + "[Debugx][Sig: Two] restored", null);
            Debugx.LogAdm("adm");
            _collector.Pump();
            CollectionAssert.AreEqual(new[] { LogEntryCategory.Compile, LogEntryCategory.Member, LogEntryCategory.Admin }, _entries.Select(e => e.Category));
            Assert.AreEqual(2, _entries[1].MemberKey);
        }

        [Test]
        public void DebugxOnly_AndTheMemberFilter_TreatThemLikeTheMembersLogs()
        {
            Rules(Text("[Net]"));
            _collector.InjectExternal(LogType.Log, "[Net] x", null);
            _collector.InjectExternal(LogType.Log, "other", null);
            _collector.InjectExternal(LogType.Error, "compile", null, LogEntryCategory.Compile);
            _collector.Pump();

            var filter = new LogFilter();
            filter.SetCriteria(new LogFilterCriteria { OnlyDebugx = true });
            CollectionAssert.AreEqual(new[] { true, false, false }, _entries.Select(filter.IsVisible));
            filter.SetCriteria(new LogFilterCriteria { VisibleMemberKeys = new HashSet<int> { 1 } });
            CollectionAssert.AreEqual(new[] { true, false, true }, _entries.Select(filter.IsVisible));
            filter.SetCriteria(new LogFilterCriteria { Search = new SearchQuery { Text = "one" } });
            CollectionAssert.AreEqual(new[] { true, false, false }, _entries.Select(filter.IsVisible), "searched by the member's name");
        }

        // The Consoles convert one to the other by value. 两个 Console 按数值把前者转成后者。
        [Test]
        public void TheAssetsRuleTypes_MatchTheConsoles() => CollectionAssert.AreEqual(
            Enum.GetValues(typeof(LogMemberRuleType)).Cast<int>().Select(v => (v, ((LogMemberRuleType)v).ToString())),
            Enum.GetValues(typeof(DebugxMemberRuleType)).Cast<int>().Select(v => (v, ((DebugxMemberRuleType)v).ToString())));
    }

    // In the window: the rules come from the settings asset, and what tells plain logs from Debugx ones still works for a log a
    // rule put under a member. 在窗口里：规则取自设置资源；日志被规则归入成员后，区分普通日志与 Debugx 日志的各处仍然有效。
    public class MemberRuleWindowTests : ConsoleWindowTestBase
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private DebugxProjectSettingsAsset _userAsset, _asset;
        private DebugxConsoleWindow _window;

        [SetUp]
        public void SetUp()
        {
            _userAsset = DebugxProjectSettingsAsset.Instance;
            _asset = ScriptableObject.CreateInstance<DebugxProjectSettingsAsset>();
            DebugxProjectSettingsAsset.Instance = _asset;
            // Normal is a preset member, so every project has it. Normal 是预设成员，每个工程都有。
            _asset.memberRules = new[]
            {
                new DebugxMemberRuleAsset { type = DebugxMemberRuleType.TextStart, match = "Can't add", memberKey = DebugxProjectSettings.NormalInfoKey },
                new DebugxMemberRuleAsset { type = DebugxMemberRuleType.TextStart, match = "Assets", memberKey = DebugxProjectSettings.NormalInfoKey },
                new DebugxMemberRuleAsset { type = DebugxMemberRuleType.Assembly, match = "Debugx.Tests.Editor", memberKey = DebugxProjectSettings.NormalInfoKey },
            };
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            Call("OnEditorUpdate");
        }

        [TearDown]
        public void TearDown()
        {
            Close(_window);
            DebugxProjectSettingsAsset.Instance = _userAsset;
            Object.DestroyImmediate(_asset);
        }

        private object Call(string name, params object[] args)
        {
            MethodInfo m = typeof(DebugxConsoleWindow).GetMethod(name, Private | BindingFlags.Static);
            Assert.IsNotNull(m, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return m.Invoke(_window, args);
        }

        private DebugxLogStore Store => (DebugxLogStore)typeof(DebugxConsoleWindow).GetField("_store", Private).GetValue(_window);

        private List<DebugxLogEntry> Find(string text)
        {
            Store.Pump();
            return Enumerable.Range(0, Store.Buffer.Count).Select(i => Store.Buffer[i]).Where(e => e.PlainText.Contains(text)).ToList();
        }

        // An engine message arrives through the callback and is in Unity's store too. 引擎消息经回调到达，Unity 的存储里也有一份。
        [Test]
        public void EngineMessage_ShowsOnce_AndKeepsItsObject()
        {
            LogAssert.ignoreFailingMessages = true;
            var go = new GameObject("rule-" + Guid.NewGuid().ToString("N"));
            try
            {
                Call("ScanNativeRows");
                go.AddComponent<Camera>();
                go.AddComponent<Camera>(); // refused with a message. 被拒绝，并打出消息。
                for (int scan = 0; scan < 3; scan++)
                {
                    Find(go.name);
                    Call("ScanNativeRows");
                    DebugxLogEntry e = Find(go.name).Single();
                    Assert.AreEqual(DebugxProjectSettings.NormalInfoKey, e.MemberKey);
                    Assert.AreEqual(go.GetInstanceID(), Call("FindContextId", e));
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PlainLog_KeepsItsObject_AlsoAfterReopening()
        {
            string text = "rule-" + Guid.NewGuid().ToString("N");
            var go = new GameObject("context");
            try
            {
                Debug.Log(text, go);
                DebugxLogEntry e = Find(text).Single();
                Assert.AreEqual(DebugxProjectSettings.NormalInfoKey, e.MemberKey);
                Assert.AreEqual(go.GetInstanceID(), Call("FindContextId", e));

                Close(_window);
                _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
                e = Find(text).Single();
                Assert.AreEqual((DebugxProjectSettings.NormalInfoKey, false, (long)go.GetInstanceID()), (e.MemberKey, e.IsDebugx, e.ContextId));
            }
            finally { Object.DestroyImmediate(go); }
        }

        // The first scan after a domain reload reads script rows too. 域重载后的第一次扫描连脚本行也读。
        [Test]
        public void AfterAReload_LogsFromTheCallback_ShowOnce()
        {
            string text = "rule-" + Guid.NewGuid().ToString("N");
            Call("ScanNativeRows");
            typeof(DebugxConsoleWindow).GetField("_nativeScanScriptRows", Private).SetValue(_window, true);
            Debug.Log("<b>" + text + "</b>");
            Find(text);
            Call("ScanNativeRows");
            Assert.AreEqual(DebugxProjectSettings.NormalInfoKey, Find(text).Single().MemberKey);
        }

        // The callback's copy of a compile message must give way to the mirrored one, rule or not.
        // 回调送来的那份编译消息必须让位给镜像来的，有没有规则都一样。
        [Test]
        public void CompileMessageFromTheCallback_IsStillAbsorbed()
        {
            string text = $"Assets/X{Guid.NewGuid():N}.cs(1,2): error CS0103: x";
            Store.Collector.InjectExternal(LogType.Error, text, null); // not logged: Unity's log must not show a compile error. 不真的打印：Unity 的日志里不能出现编译错误。
            DebugxLogEntry e = Find(text).Single();
            Assert.AreEqual(DebugxProjectSettings.NormalInfoKey, e.MemberKey);
            Assert.IsTrue((bool)Call("IsAbsorbableLiveCompile", e, new HashSet<string> { text }));
        }

        [Test]
        public void ChangedRules_ApplyToLaterLogs()
        {
            string text = "rule-" + Guid.NewGuid().ToString("N");
            Debug.Log(text);
            Find(text);
            _asset.memberRules = null; // an asset saved before the field existed. 在有这个字段之前保存的资源。
            Call("OnSettingsApplied");
            Debug.Log(text);
            CollectionAssert.AreEqual(new[] { DebugxProjectSettings.NormalInfoKey, DebugxLogEntry.UncategorizedKey }, Find(text).Select(e => e.MemberKey));
        }
    }
}
#endif

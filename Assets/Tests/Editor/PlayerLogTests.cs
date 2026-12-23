#if DEBUG_X // Debugx.Log calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.Log 调用会被编译移除。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Tests
{
    // Logs of a connected player reach the editor as text behind a device prefix; the collector tells their member from it. The
    // text is the one the DLL really composes, and the entry must equal the one made when the same log is captured directly.
    // 已连接玩家程序的日志以“设备前缀 + 文本”到达编辑器，采集器据此认出成员。文本取 DLL 实际拼出来的，得到的条目必须与直接采集同一条
    // 日志时的一致。
    public class PlayerLogTests
    {
        private const string Device = "<i>AndroidPlayer \"My (Phone) 1\"</i> ";
        private const string PlayerEnd = "\n\n"; // what Unity ends a player's log with. Unity 加在玩家程序日志末尾的内容。

        private readonly List<DebugxLogEntry> _entries = new List<DebugxLogEntry>();
        private DebugxLogCollector _collector;
        private DebugxMemberInfo[] _members;
        private bool _enableLog, _enableLogMember, _allowUnregistered;
        private int _onlyKey;

        private static DebugxProjectSettings Settings => DebugxProjectSettings.Instance;

        private static DebugxMemberInfo Member(int key, string signature, string color = "C8F0FF", string header = null, bool logSignature = true) =>
            new DebugxMemberInfo(key, signature) { color = color, header = header, haveHeader = header != null, logSignature = logSignature };

        [SetUp]
        public void SetUp()
        {
            _members = Settings.members;
            _enableLog = Debugx.enableLog;
            _enableLogMember = Debugx.enableLogMember;
            _allowUnregistered = Debugx.allowUnregisteredMember;
            _onlyKey = Debugx.logThisKeyMemberOnly;
            Use(Member(1, "Blur"), Member(2, "Net", "FF8000", "NetHead"), Member(3, "NoColor", null), Member(4, "NoColorHead", null, "H"),
                Member(5, "a"), Member(6, "a] b.*(x)$"), Member(7, "中文 <b>名</b>", "00FF00", "<b>头</b>"), Member(8, "Silent", logSignature: false));

            _entries.Clear();
            _collector = new DebugxLogCollector();
            _collector.EntryProduced += _entries.Add;
            _collector.Start();
        }

        [TearDown]
        public void TearDown()
        {
            _collector.Stop();
            Debugx.SetServerCheck(null);
            Use(_members);
            Debugx.enableLog = _enableLog;
            Debugx.enableLogMember = _enableLogMember;
            Debugx.allowUnregisteredMember = _allowUnregistered;
            Debugx.logThisKeyMemberOnly = _onlyKey;
        }

        private static void Use(params DebugxMemberInfo[] members)
        {
            Settings.members = members;
            Debugx.OnAwake(); // rebuilds the member switches. 重建成员开关。
            Debugx.enableLog = Debugx.enableLogMember = Debugx.allowUnregisteredMember = true;
            Debugx.logThisKeyMemberOnly = 0;
        }

        // The entry of a log captured directly. 直接采集一条日志得到的条目。
        private DebugxLogEntry Captured(Action log)
        {
            _entries.Clear();
            log();
            _collector.Pump();
            return _entries.Last(); // the first log with an unknown key warns before it. 未知 key 的第一条日志之前会先打一条警告。
        }

        // The entry of a text that arrives without member data. 没有成员信息的文本到达后得到的条目。
        private DebugxLogEntry Arrived(string text, LogType type = LogType.Log)
        {
            _entries.Clear();
            long id = _collector.InjectExternal(type, text, "stack");
            _collector.Pump();
            DebugxLogEntry e = _entries.Single();
            Assert.AreEqual(text, e.RichText, "the text shown stays as it came");
            Assert.AreEqual("stack", e.StackTrace);
            Assert.AreEqual(type, e.LogType);
            Assert.AreEqual(id, e.SequenceId);
            return e;
        }

        private static string Describe(DebugxLogEntry e) =>
            $"{e.Category} {e.MemberKey} '{e.MemberSignature}' {e.ColorHex} '{e.Header}' {e.NetTag} debugx={e.IsDebugx} |{e.PlainText}|";

        private static void AssertUncategorized(DebugxLogEntry e)
        {
            Assert.AreEqual(LogEntryCategory.Uncategorized, e.Category, e.RichText);
            Assert.AreEqual(DebugxLogEntry.UncategorizedKey, e.MemberKey);
            Assert.IsFalse(e.IsDebugx);
        }

        [Test]
        public void EveryFormTheDllWrites_IsRestored(
            [Values(1, 2, 3, 4, 5, 6, 7, 987654)] int key, [Values] bool time, [Values("", "server", "client")] string net)
        {
            if (net != "") Debugx.SetServerCheck(() => net == "server");
            foreach (string message in new[] { "plain", "line1\nline2\n\nline4", "", "<color=#ff0000>red</color> <b>x</b> : [Sig: Net] y", "[Debugx][Sig: Net] z" })
            {
                DebugxLogEntry direct = Captured(() => Debugx.LogWarning(key, message, time, true));
                Assert.AreEqual(net == "" ? NetTag.None : net == "server" ? NetTag.Server : NetTag.Client, direct.NetTag);
                Assert.AreEqual(Describe(direct), Describe(Arrived(Device + direct.RichText + PlayerEnd, LogType.Warning)), "from a player");
                Assert.AreEqual(Describe(direct), Describe(Arrived(direct.RichText)), "without a device prefix");
            }
        }

        [Test]
        public void AdminLog_IsRestored()
        {
            DebugxLogEntry direct = Captured(() => Debugx.LogAdm("adm"));
            Assert.AreEqual(LogEntryCategory.Admin, direct.Category);
            Assert.AreEqual(Describe(direct), Describe(Arrived(Device + direct.RichText + PlayerEnd)));
        }

        // The time is written with the separator of the player's culture. 时间用玩家程序所在区域的分隔符。
        [Test]
        public void TimeWithAnotherSeparator_IsRestored() =>
            Assert.AreEqual("Member 1 'Blur' C8F0FF '' None debugx=True |x|",
                Describe(Arrived(Device + "[Debugx] [10.32.55] [Sig: Blur] <color=#C8F0FF>x</color>")));

        // The editor's settings win: the player may have been built before they changed. 以编辑器的设置为准：玩家程序可能是在改设置之前打的包。
        [Test]
        public void ColorAndHeader_ComeFromTheEditor()
        {
            string text = Captured(() => Debugx.Log(2, "x")).RichText;
            Use(Member(20, "Net", "00FF00", "New"));
            Assert.AreEqual("Member 20 'Net' 00FF00 'New' None debugx=True |NetHead : x|", Describe(Arrived(Device + text)));
        }

        [Test]
        public void DeletedMember_IsUnregistered_AndKeepsItsSignatureInTheText()
        {
            string text = Captured(() => Debugx.Log(6, "x")).RichText;
            Use(Member(1, "Blur"));
            DebugxLogEntry e = Arrived(Device + text + PlayerEnd);
            Assert.AreEqual($"Unregistered {DebugxRawLog.UnregisteredKey} ''  '' None debugx=True |[Sig: a] b.*(x)$] x|", Describe(e));
        }

        [Test]
        public void MemberThatDoesNotPrintItsSignature_StaysUncategorized() =>
            AssertUncategorized(Arrived(Device + Captured(() => Debugx.Log(8, "x")).RichText));

        [TestCase("prefix [Debugx][Sig: Blur] <color=#C8F0FF>x</color>")]
        [TestCase(" [Debugx][Sig: Blur] x")]
        [TestCase("\n[Debugx][Sig: Blur] x")]
        [TestCase("[Debugx]")]
        [TestCase("[Debugx] LogOutput: something")]
        [TestCase("[Debugx][Sig: Blur]")]
        [TestCase("[Debugx][Sig: Blur")]
        [TestCase("[Debugx]x[Sig: Blur] x")]
        [TestCase("[Debugx] [99:99] [Sig: Blur] x")]
        [TestCase("[debugx][Sig: Blur] x")]
        [TestCase("")]
        public void OtherText_StaysUncategorized(string text)
        {
            AssertUncategorized(Arrived(text));
            AssertUncategorized(Arrived(Device + text));
        }

        // Text in front of the tag that only looks a bit like a device prefix. 标签前只是有点像设备前缀的文本。
        [TestCase("<i>quote</i> [Debugx][Sig: Blur] x")]
        [TestCase("<i>first\nsecond \"y\"</i> [Debugx][Sig: Blur] x")]
        [TestCase("<b>AndroidPlayer \"x\"</b> [Debugx][Sig: Blur] x")]
        public void OtherPrefix_StaysUncategorized(string text) => AssertUncategorized(Arrived(text));

        [Test]
        public void CompileMessage_IsLeftAlone()
        {
            _collector.InjectExternal(LogType.Error, "[Debugx][Sig: Blur] x", null, LogEntryCategory.Compile);
            _collector.Pump();
            Assert.AreEqual(LogEntryCategory.Compile, _entries.Single().Category);
        }
    }

    // The two ways a player's logs get into the window: the log callback, and (Unity 6, players that batch) only the editor
    // console's store. 玩家程序的日志进入窗口的两条路：日志回调；以及（Unity 6、成批发送的玩家程序）只写进编辑器控制台的存储。
    public class PlayerLogWindowTests : ConsoleWindowTestBase
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private DebugxConsoleWindow _window;

        [SetUp]
        public void SetUp() => _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();

        [TearDown]
        public void TearDown() => Close(_window);

        private static object Receiver
        {
            get
            {
                Type type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayerConnectionLogReceiver");
                Assert.IsNotNull(type, "UnityEditor.PlayerConnectionLogReceiver not found: see EditorLogEntriesMirror.StartPlayerLogReceiver");
                return typeof(ScriptableSingleton<>).MakeGenericType(type)
                    .GetField("s_Instance", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            }
        }

        // Unity creates it only when its own Console window opens. Unity 只在自己的 Console 窗口打开时才创建它。
        [Test]
        public void OpeningTheWindow_StartsReceivingPlayerLogs() => Assert.IsTrue((UnityEngine.Object)Receiver != null);

        private List<DebugxLogEntry> Scan(string token)
        {
            var store = (DebugxLogStore)typeof(DebugxConsoleWindow).GetField("_store", Private).GetValue(_window);
            store.Pump();
            MethodInfo scan = typeof(DebugxConsoleWindow).GetMethod("ScanNativeRows", Private);
            Assert.IsNotNull(scan, "DebugxConsoleWindow.ScanNativeRows not found; update this test after renaming it.");
            scan.Invoke(_window, null);
            store.Pump();
            var found = new List<DebugxLogEntry>();
            for (int i = 0; i < store.Buffer.Count; i++)
                if (store.Buffer[i].RichText.Contains(token)) found.Add(store.Buffer[i]);
            return found;
        }

        private void AfterReload() => typeof(DebugxConsoleWindow).GetField("_nativeScanScriptRows", Private).SetValue(_window, true);

        // Normal is a preset member, so every project has it. Normal 是预设成员，每个工程都有。
        [Test]
        public void LogFromTheCallback_ShowsOnce([Values] bool afterReload)
        {
            string token = Guid.NewGuid().ToString("N");
            Scan(token);
            if (afterReload) AfterReload(); // that scan reads script rows too. 那次扫描连脚本行也读。
            for (int i = 0; i < 2; i++)
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "<i>WindowsPlayer \"PC\"</i> [Debugx][Sig: Normal] " + token + "\n\n");
            for (int scan = 0; scan < 3; scan++)
            {
                List<DebugxLogEntry> found = Scan(token);
                Assert.AreEqual(2, found.Count, "scan " + scan);
                Assert.IsTrue(found.All(e => e.MemberKey == DebugxProjectSettings.NormalInfoKey && e.PlainText == token));
            }
        }

#if UNITY_6000_3_OR_NEWER
        // What the editor does with a batch from a player. 编辑器收到玩家程序的一批日志时的处理。
        private static void ReceiveBatch(params (LogType Type, string Text, string Stack)[] logs)
        {
            var data = new List<byte>();
            void Add(string s)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(s);
                data.AddRange(BitConverter.GetBytes(bytes.Length));
                data.AddRange(bytes);
            }
            foreach ((LogType type, string text, string stack) in logs)
            {
                data.AddRange(BitConverter.GetBytes((int)type));
                Add(text);
                Add("[10:00:00]");
                Add(stack);
            }
            object receiver = Receiver;
            MethodInfo receive = receiver.GetType().GetMethod("LogMessageMultiple", Private);
            Assert.IsNotNull(receive, "PlayerConnectionLogReceiver.LogMessageMultiple is gone: check how players send their logs now");
            receive.Invoke(receiver, new object[] { new UnityEngine.Networking.PlayerConnection.MessageEventArgs { data = data.ToArray() } });
        }

        [Test]
        public void BatchedLogs_ShowOnce_WithTheirLevelAndStack([Values] bool afterReload)
        {
            string token = Guid.NewGuid().ToString("N"), foreign = Guid.NewGuid().ToString("N");
            Scan(token);
            if (afterReload) AfterReload();
            const string stack = "Foo:Bar () (at Assets/Foo.cs:12)";
            Debug.Log(foreign); // the editor's own log is not read again. 编辑器自己的日志不会被再读一遍。
            ReceiveBatch(
                (LogType.Log, "[Debugx][Sig: Normal] <color=#FFFFFF>" + token + "\n中文 2</color>", ""),
                (LogType.Warning, "[Debugx]Server:  [10:00:00] [Sig: Normal] <color=#FFFFFF>" + token + "</color>", stack + "\n"),
                (LogType.Error, "[Debugx][Sig: Normal] <color=#FFFFFF>" + token + "</color>", stack + "\n"),
                (LogType.Log, "same " + token, ""), (LogType.Log, "same " + token, ""));

            for (int scan = 0; scan < 3; scan++)
            {
                List<DebugxLogEntry> found = Scan(token);
                Assert.AreEqual(5, found.Count, "scan " + scan);
                CollectionAssert.AreEqual(new[] { LogType.Log, LogType.Warning, LogType.Error, LogType.Log, LogType.Log }, found.Select(e => e.LogType));
                Assert.AreEqual(token + "\n中文 2", found[0].PlainText);
                Assert.AreEqual(token, found[1].PlainText);
                Assert.AreEqual(token, found[2].PlainText);
                Assert.IsTrue(found.Take(3).All(e => e.MemberKey == DebugxProjectSettings.NormalInfoKey));
                Assert.AreEqual(NetTag.Server, found[1].NetTag);
                Assert.IsTrue(found.Skip(1).Take(2).All(e => e.StackTrace == stack), found[1].StackTrace);
                Assert.IsTrue(found.Skip(3).All(e => e.Category == LogEntryCategory.Uncategorized));
                Assert.AreEqual(1, Scan(foreign).Count, "the editor's own log");
            }
        }
#endif
    }
}
#endif

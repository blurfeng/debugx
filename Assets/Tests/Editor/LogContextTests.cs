#if DEBUG_X // Debugx.Log calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.Log 调用会被编译移除。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // P2-4: the overloads that take a context object. UnityEngine.Object converts to bool implicitly, so before they existed
    // Debugx.Log(key, msg, obj) compiled with the object as showTime; now every object must pick the new overload, and every
    // bool the old one. How the Console uses the object is tested in DebugxLogCollectorTests and ConsoleContextPingTests.
    // P2-4：带 context 物体的重载。UnityEngine.Object 能隐式转成 bool，故在它们出现之前 Debugx.Log(key, msg, obj) 也能编译，物体被当成
    // showTime；现在传物体必须选中新重载，传 bool 必须选中旧重载。Console 如何使用该物体在 DebugxLogCollectorTests 与
    // ConsoleContextPingTests 里测。
    public class LogContextTests
    {
        // Unregistered, so the result doesn't depend on the project's members; DebugxLogger is tested through the preset Normal.
        // 未注册，结果不依赖工程的成员配置；DebugxLogger 用预设成员 Normal 测。
        private const int Key = 987656;
        private const string Signature = "no-such-member-987656";
        private const int NormalKey = -1;
        private const string Msg = "context-overload-probe";

        public sealed class ProbeAsset : ScriptableObject { }

        // Records what Unity's logger is given and prints nothing, so the LogError cases don't fail the test.
        // 记录 Unity 的 logger 收到的内容、但不打印，使 LogError 的用例不会让测试失败。
        private sealed class CaptureHandler : ILogHandler
        {
            public readonly List<Object> Contexts = new List<Object>();
            public void LogFormat(LogType logType, Object context, string format, params object[] args)
            {
                if (args.Length > 0 && args[0].ToString().Contains(Msg)) Contexts.Add(context);
            }
            public void LogException(Exception exception, Object context) { }
        }

        private readonly List<DebugxRawLog> _raw = new List<DebugxRawLog>();
        private bool _enableLog, _enableLogMember, _allowUnregistered;
        private int _onlyKey;

        private void OnRawLog(DebugxRawLog raw)
        {
            if (raw.MessageText == Msg) lock (_raw) _raw.Add(raw);
        }

        [SetUp]
        public void SetUp()
        {
            _enableLog = Debugx.enableLog;
            _enableLogMember = Debugx.enableLogMember;
            _allowUnregistered = Debugx.allowUnregisteredMember;
            _onlyKey = Debugx.logThisKeyMemberOnly;

            Debugx.OnAwake(); // fills the member switches, so Normal can be turned on. 填充成员开关，使 Normal 可以打开。
            Debugx.SetMemberEnable(NormalKey, true);
            Debugx.enableLog = Debugx.enableLogMember = Debugx.allowUnregisteredMember = true;
            Debugx.logThisKeyMemberOnly = 0;
            Debugx.SetServerCheck(() => true); // makes the showNetTag default visible. 让 showNetTag 的默认值看得出来。

            _raw.Clear();
            Debugx.OnRawLog += OnRawLog;
        }

        [TearDown]
        public void TearDown()
        {
            Debugx.OnRawLog -= OnRawLog;
            Debugx.SetServerCheck(null);
            Debugx.OnAwake(); // puts the member switches back. 还原成员开关。
            Debugx.enableLog = _enableLog;
            Debugx.enableLogMember = _enableLogMember;
            Debugx.allowUnregisteredMember = _allowUnregistered;
            Debugx.logThisKeyMemberOnly = _onlyKey;
        }

        public delegate void ContextCalls(GameObject go, Transform component, ProbeAsset asset);

        private static TestCaseData Case(string name, LogType type, ContextCalls with, Action without) =>
            new TestCaseData(type, with, without).SetName("OverloadIsPickedByTheArgument(" + name + ")");

        // Every public method, called with a context (GameObject, Component, ScriptableObject, null, all arguments), then
        // without one (none, showTime by position, by name, showNetTag by name, both by position).
        // 每个公开方法：先带 context 调用（GameObject、Component、ScriptableObject、null、写全参数），再不带 context 调用
        //（不写、按位置写 showTime、按名字写 showTime、按名字写 showNetTag、按位置写两个）。
        private static IEnumerable<TestCaseData> Methods()
        {
            yield return Case("Debugx.Log key", LogType.Log,
                (g, c, a) => { Debugx.Log(Key, Msg, g); Debugx.Log(Key, Msg, c); Debugx.Log(Key, Msg, a); Debugx.Log(Key, Msg, null); Debugx.Log(Key, Msg, g, true, false); },
                () => { Debugx.Log(Key, Msg); Debugx.Log(Key, Msg, true); Debugx.Log(Key, Msg, showTime: true); Debugx.Log(Key, Msg, showNetTag: false); Debugx.Log(Key, Msg, false, false); });
            yield return Case("Debugx.LogWarning key", LogType.Warning,
                (g, c, a) => { Debugx.LogWarning(Key, Msg, g); Debugx.LogWarning(Key, Msg, c); Debugx.LogWarning(Key, Msg, a); Debugx.LogWarning(Key, Msg, null); Debugx.LogWarning(Key, Msg, g, true, false); },
                () => { Debugx.LogWarning(Key, Msg); Debugx.LogWarning(Key, Msg, true); Debugx.LogWarning(Key, Msg, showTime: true); Debugx.LogWarning(Key, Msg, showNetTag: false); Debugx.LogWarning(Key, Msg, false, false); });
            yield return Case("Debugx.LogError key", LogType.Error,
                (g, c, a) => { Debugx.LogError(Key, Msg, g); Debugx.LogError(Key, Msg, c); Debugx.LogError(Key, Msg, a); Debugx.LogError(Key, Msg, null); Debugx.LogError(Key, Msg, g, true, false); },
                () => { Debugx.LogError(Key, Msg); Debugx.LogError(Key, Msg, true); Debugx.LogError(Key, Msg, showTime: true); Debugx.LogError(Key, Msg, showNetTag: false); Debugx.LogError(Key, Msg, false, false); });

            yield return Case("Debugx.Log signature", LogType.Log,
                (g, c, a) => { Debugx.Log(Signature, Msg, g); Debugx.Log(Signature, Msg, c); Debugx.Log(Signature, Msg, a); Debugx.Log(Signature, Msg, null); Debugx.Log(Signature, Msg, g, true, false); },
                () => { Debugx.Log(Signature, Msg); Debugx.Log(Signature, Msg, true); Debugx.Log(Signature, Msg, showTime: true); Debugx.Log(Signature, Msg, showNetTag: false); Debugx.Log(Signature, Msg, false, false); });
            yield return Case("Debugx.LogWarning signature", LogType.Warning,
                (g, c, a) => { Debugx.LogWarning(Signature, Msg, g); Debugx.LogWarning(Signature, Msg, c); Debugx.LogWarning(Signature, Msg, a); Debugx.LogWarning(Signature, Msg, null); Debugx.LogWarning(Signature, Msg, g, true, false); },
                () => { Debugx.LogWarning(Signature, Msg); Debugx.LogWarning(Signature, Msg, true); Debugx.LogWarning(Signature, Msg, showTime: true); Debugx.LogWarning(Signature, Msg, showNetTag: false); Debugx.LogWarning(Signature, Msg, false, false); });
            yield return Case("Debugx.LogError signature", LogType.Error,
                (g, c, a) => { Debugx.LogError(Signature, Msg, g); Debugx.LogError(Signature, Msg, c); Debugx.LogError(Signature, Msg, a); Debugx.LogError(Signature, Msg, null); Debugx.LogError(Signature, Msg, g, true, false); },
                () => { Debugx.LogError(Signature, Msg); Debugx.LogError(Signature, Msg, true); Debugx.LogError(Signature, Msg, showTime: true); Debugx.LogError(Signature, Msg, showNetTag: false); Debugx.LogError(Signature, Msg, false, false); });

            yield return Case("DebugxLogger.LogNormal", LogType.Log,
                (g, c, a) => { DebugxLogger.LogNormal(Msg, g); DebugxLogger.LogNormal(Msg, c); DebugxLogger.LogNormal(Msg, a); DebugxLogger.LogNormal(Msg, null); DebugxLogger.LogNormal(Msg, g, true, false); },
                () => { DebugxLogger.LogNormal(Msg); DebugxLogger.LogNormal(Msg, true); DebugxLogger.LogNormal(Msg, showTime: true); DebugxLogger.LogNormal(Msg, showNetTag: false); DebugxLogger.LogNormal(Msg, false, false); });
            yield return Case("DebugxLogger.LogWarningNormal", LogType.Warning,
                (g, c, a) => { DebugxLogger.LogWarningNormal(Msg, g); DebugxLogger.LogWarningNormal(Msg, c); DebugxLogger.LogWarningNormal(Msg, a); DebugxLogger.LogWarningNormal(Msg, null); DebugxLogger.LogWarningNormal(Msg, g, true, false); },
                () => { DebugxLogger.LogWarningNormal(Msg); DebugxLogger.LogWarningNormal(Msg, true); DebugxLogger.LogWarningNormal(Msg, showTime: true); DebugxLogger.LogWarningNormal(Msg, showNetTag: false); DebugxLogger.LogWarningNormal(Msg, false, false); });
            yield return Case("DebugxLogger.LogErrorNormal", LogType.Error,
                (g, c, a) => { DebugxLogger.LogErrorNormal(Msg, g); DebugxLogger.LogErrorNormal(Msg, c); DebugxLogger.LogErrorNormal(Msg, a); DebugxLogger.LogErrorNormal(Msg, null); DebugxLogger.LogErrorNormal(Msg, g, true, false); },
                () => { DebugxLogger.LogErrorNormal(Msg); DebugxLogger.LogErrorNormal(Msg, true); DebugxLogger.LogErrorNormal(Msg, showTime: true); DebugxLogger.LogErrorNormal(Msg, showNetTag: false); DebugxLogger.LogErrorNormal(Msg, false, false); });
        }

        [TestCaseSource(nameof(Methods))]
        public void OverloadIsPickedByTheArgument(LogType type, ContextCalls with, Action without)
        {
            var go = new GameObject(Msg);
            var asset = ScriptableObject.CreateInstance<ProbeAsset>();
            var handler = new CaptureHandler();
            ILogHandler original = Debug.unityLogger.logHandler;

            string Name(Object o) => ReferenceEquals(o, null) ? "none" : ReferenceEquals(o, go) ? "go" : ReferenceEquals(o, asset) ? "asset" : o is Transform ? "component" : "?";
            string Describe(IEnumerable<DebugxRawLog> logs) => string.Join(" ", logs.Select(r =>
                Name(r.Context) + (r.ShowTime ? "+time" : "") + (r.NetTagShown ? "" : "-net")));

            Debug.unityLogger.logHandler = handler;
            try
            {
                with(go, go.transform, asset);
                Assert.AreEqual("go component asset none go+time-net", Describe(_raw), "calls with a context");
                Assert.AreEqual("go component asset none go", string.Join(" ", handler.Contexts.Select(Name)), "contexts Unity's logger received");
                string withContext = _raw[0].FinalText;

                _raw.Clear();
                handler.Contexts.Clear();
                without();
                Assert.AreEqual("none none+time none+time none-net none-net", Describe(_raw), "calls without a context");
                Assert.AreEqual("none none none none none", string.Join(" ", handler.Contexts.Select(Name)));
                Assert.AreEqual(_raw[0].FinalText, withContext, "the context must not change the printed text");
                Assert.IsTrue(_raw.All(r => r.LogType == type));
            }
            finally
            {
                Debug.unityLogger.logHandler = original;
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(asset);
            }
        }

        // Unity 6 throws when a destroyed object is logged from a background thread, and Unity's own null check throws there for
        // most types: neither may reach the caller, and the log must print once either way.
        // Unity 6 在后台线程用已销毁的物体打日志会抛异常，而且 Unity 自己的判空在那里对多数类型也会抛：两者都不能传到调用方，日志都要照常打印一次。
        [Test]
        public void LiveOrDestroyedContext_OnAnyThread_PrintsOnce([Values(false, true)] bool destroyed, [Values(false, true)] bool background)
        {
            var kinds = new Dictionary<string, Func<Object>>
            {
                ["GameObject"] = () => new GameObject(Msg),
                ["built-in component"] = () => new GameObject(Msg).AddComponent<Light>(),
                ["ScriptableObject"] = () => ScriptableObject.CreateInstance<ProbeAsset>(),
                ["Texture2D"] = () => new Texture2D(1, 1),
            };
            void Destroy(Object o) => Object.DestroyImmediate(o is Component c ? c.gameObject : o);

            foreach (KeyValuePair<string, Func<Object>> kind in kinds)
            {
                Object context = kind.Value();
                if (destroyed) Destroy(context);

                int printed = 0;
                Exception thrown = null;
                Application.LogCallback count = (m, s, t) => { if (m.Contains(Msg)) Interlocked.Increment(ref printed); };
                void Log()
                {
                    try { Debugx.Log(Key, Msg, context); }
                    catch (Exception ex) { thrown = ex; }
                }

                _raw.Clear();
                Application.logMessageReceivedThreaded += count;
                try
                {
                    if (background)
                    {
                        var thread = new Thread(Log);
                        thread.Start();
                        thread.Join();
                    }
                    else Log();
                }
                finally { Application.logMessageReceivedThreaded -= count; }

                Assert.IsNull(thrown, kind.Key);
                Assert.AreEqual(1, printed, kind.Key);
                Assert.IsTrue(ReferenceEquals(destroyed ? null : context, _raw.Single().Context), kind.Key + ": a destroyed object counts as none");
                if (!destroyed) Destroy(context);
            }
        }
    }
}
#endif

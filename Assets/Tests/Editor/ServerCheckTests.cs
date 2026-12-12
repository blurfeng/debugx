#if DEBUG_X // Debugx.Log / SetServerCheck calls compile away without DEBUG_X. 没有 DEBUG_X 时这些调用会被编译移除。
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DebugxLog.Tests
{
    // Audit item 2: a throwing server check must not escape Debugx.Log, and the check can be cleared.
    // 审查第 2 条：服务器判断方法抛异常时不能从 Debugx.Log 抛出；判断方法可以被清除。
    public class ServerCheckTests
    {
        // An unregistered key, so the result doesn't depend on the project's members. 未注册的 key，结果不依赖工程的成员配置。
        private const int Key = 987655;

        private bool _enableLog, _enableLogMember, _allowUnregistered;
        private int _onlyKey;
        private readonly List<KeyValuePair<LogType, string>> _received = new List<KeyValuePair<LogType, string>>();

        private void OnLog(string message, string stackTrace, LogType type) =>
            _received.Add(new KeyValuePair<LogType, string>(type, message));

        [SetUp]
        public void SetUp()
        {
            _enableLog = Debugx.enableLog;
            _enableLogMember = Debugx.enableLogMember;
            _allowUnregistered = Debugx.allowUnregisteredMember;
            _onlyKey = Debugx.logThisKeyMemberOnly;

            // OnAwake clears the once-per-run warnings, so "warned once" is counted from here.
            // OnAwake 清空“每次运行只警告一次”的记录，使“只警告一次”从这里开始计数。
            Debugx.OnAwake();
            EnableLogging();
            _received.Clear();
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            Debugx.SetServerCheck(null);
            // SetUp's OnAwake and OnDestroy_ClearsTheCheck reset the member switches; start them again as a run would (before the switches below, which it also resets).
            // SetUp 的 OnAwake 与 OnDestroy_ClearsTheCheck 重置了成员开关；像一次运行开始时那样重新初始化（放在下面的总开关之前，它也会重置总开关）。
            Debugx.OnAwake();
            Debugx.enableLog = _enableLog;
            Debugx.enableLogMember = _enableLogMember;
            Debugx.allowUnregisteredMember = _allowUnregistered;
            Debugx.logThisKeyMemberOnly = _onlyKey;
        }

        private static void EnableLogging()
        {
            Debugx.enableLog = Debugx.enableLogMember = Debugx.allowUnregisteredMember = true;
            Debugx.logThisKeyMemberOnly = 0;
        }

        // Log a token and return the message Unity received for it. 打一条带 token 的日志，返回 Unity 收到的消息。
        private string LogAndGet()
        {
            string token = "probe-" + Guid.NewGuid().ToString("N");
            Debugx.Log(Key, token);
            string hit = _received.Select(r => r.Value).FirstOrDefault(m => m.Contains(token));
            Assert.IsNotNull(hit, "the log was not printed");
            return hit;
        }

        private static bool HasNetTag(string message) => message.Contains("Server: ") || message.Contains("Client: ");

        [Test]
        public void Check_TagsTheLog()
        {
            Debugx.SetServerCheck(() => true);
            StringAssert.Contains("Server: ", LogAndGet());
            Debugx.SetServerCheck(() => false);
            StringAssert.Contains("Client: ", LogAndGet());
        }

        [Test]
        public void ThrowingCheck_DoesNotThrow_LogHasNoTag_WarnsOnce()
        {
            Debugx.SetServerCheck(() => throw new InvalidOperationException("probe check failure"));

            string first = null, second = null;
            Assert.DoesNotThrow(() => first = LogAndGet());
            Assert.DoesNotThrow(() => second = LogAndGet());
            Assert.IsFalse(HasNetTag(first), first);
            Assert.IsFalse(HasNetTag(second), second);

            int warnings = _received.Count(r => r.Key == LogType.Warning && r.Value.Contains("SetServerCheck"));
            Assert.AreEqual(1, warnings, "the failing check must be reported exactly once");
        }

        [Test]
        public void SetServerCheckNull_ClearsTheCheck()
        {
            Debugx.SetServerCheck(() => true);
            Debugx.SetServerCheck(null);
            Assert.IsFalse(HasNetTag(LogAndGet()));
        }

        [Test]
        public void OnDestroy_ClearsTheCheck()
        {
            Debugx.SetServerCheck(() => true);
            Debugx.OnDestroy();
            EnableLogging(); // OnDestroy reset the switches to the project defaults. OnDestroy 把开关重置成了工程默认值。
            Assert.IsFalse(HasNetTag(LogAndGet()));
        }
    }
}
#endif

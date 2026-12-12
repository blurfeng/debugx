#if DEBUG_X // Debugx.LogAdm calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.LogAdm 调用会被编译移除。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using DebugxLog.Tools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DebugxLog.Tests
{
    // The log file: which logs reach it (audit item 3's follow-up), stack layout (item 3), Flush (item 13), one report per
    // failed recording (item 6) and the closing notice (appendix A10). Each test records into its own temp folder.
    // 日志文件：哪些日志会写入（第 3 条的附带建议）、堆栈格式（第 3 条）、Flush（第 13 条）、写入失败每次录制只报一次（第 6 条）、
    // 结束提示（附录 A10）。每个测试录制到各自的临时目录。
    public class LogOutputTests
    {
        private static DebugxProjectSettings Settings => DebugxProjectSettings.Instance;

        private string _dir;
        private bool _logOutput, _recordAll, _logStack, _warningStack, _errorStack, _enableLog;
        private StackTraceLogType _errorStackType, _assertStackType;
        private readonly List<string> _received = new List<string>();

        private void OnLog(string message, string stackTrace, LogType type) => _received.Add(message);

        [SetUp]
        public void SetUp()
        {
            DebugxProjectSettings s = Settings;
            _logOutput = s.logOutput;
            _recordAll = s.recordAllNonDebugxLogs;
            _logStack = s.enableLogStackTrace;
            _warningStack = s.enableWarningStackTrace;
            _errorStack = s.enableErrorStackTrace;
            _enableLog = Debugx.enableLog;
            _errorStackType = Application.GetStackTraceLogType(LogType.Error);
            _assertStackType = Application.GetStackTraceLogType(LogType.Assert);

            s.logOutput = true;
            s.recordAllNonDebugxLogs = false;
            s.enableLogStackTrace = s.enableWarningStackTrace = false;
            s.enableErrorStackTrace = true;
            Debugx.enableLog = true;
            Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.ScriptOnly);
            Application.SetStackTraceLogType(LogType.Assert, StackTraceLogType.ScriptOnly);

            _received.Clear();
            Application.logMessageReceived += OnLog;

            _dir = Path.Combine(Path.GetTempPath(), "DebugxLogOutputTests_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            LogOutput.RecordOver(); // no-op when the test already stopped. 测试已停止录制时什么也不做。
            Application.logMessageReceived -= OnLog;

            DebugxProjectSettings s = Settings;
            s.logOutput = _logOutput;
            s.recordAllNonDebugxLogs = _recordAll;
            s.enableLogStackTrace = _logStack;
            s.enableWarningStackTrace = _warningStack;
            s.enableErrorStackTrace = _errorStack;
            Debugx.enableLog = _enableLog;
            Application.SetStackTraceLogType(LogType.Error, _errorStackType);
            Application.SetStackTraceLogType(LogType.Assert, _assertStackType);

            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
            catch (IOException) { }
        }

        // Call from the test body: a value set in SetUp does not reach the test's log scope (test framework 1.1).
        // 在测试方法体内调用：在 SetUp 里设置的值不会作用到测试自己的日志范围（test framework 1.1）。
        private void Start()
        {
            LogAssert.ignoreFailingMessages = true; // the probes log errors, exceptions and asserts on purpose. 探针故意打出错误、异常与断言。
            LogOutput.DirectoryPath = _dir;
            LogOutput.RecordStart();
        }

        // Stop recording and return everything written (the file is archived under a timestamped name on stop).
        // 停止录制并返回写入的全部内容（停止时文件会改名存档）。
        private string Stop()
        {
            LogOutput.RecordOver();
            return string.Concat(Directory.GetFiles(_dir).Select(File.ReadAllText));
        }

        // Read the live file while the writer still holds it open. 在写入流仍打开时读取文件。
        private string ReadLive()
        {
            string path = Path.Combine(_dir, "DebugxLog.log");
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs))
                return reader.ReadToEnd();
        }

        private static string Id() => Guid.NewGuid().ToString("N");

        // One log of each kind; returns e.g. "log-,warning-,error+,exception+,assert+,debugx+" (+ = in the file).
        // 每种日志各打一条；返回如 "log-,warning-,error+,exception+,assert+,debugx+"（+ 表示写进了文件）。
        private string WriteOneOfEach(bool recordAll)
        {
            Settings.recordAllNonDebugxLogs = recordAll;
            string id = Id();
            Start();
            Debug.Log("probe-log-" + id);
            Debug.LogWarning("probe-warning-" + id);
            Debug.LogError("probe-error-" + id);
            Debug.LogException(new InvalidOperationException("probe-exception-" + id));
            Debug.LogAssertion("probe-assert-" + id);
            Debugx.LogAdm("probe-debugx-" + id);
            string text = Stop();

            string[] kinds = { "log", "warning", "error", "exception", "assert", "debugx" };
            return string.Join(",", kinds.Select(k => k + (text.Contains("probe-" + k + "-" + id) ? "+" : "-")));
        }

        [Test]
        public void RecordAllOff_WritesNonDebugxErrorsExceptionsAsserts()
        {
            Assert.AreEqual("log-,warning-,error+,exception+,assert+,debugx+", WriteOneOfEach(false));
        }

        [Test]
        public void RecordAllOn_WritesEverything()
        {
            Assert.AreEqual("log+,warning+,error+,exception+,assert+,debugx+", WriteOneOfEach(true));
        }

        // Item 3: one blank line between an entry's stack and the next entry, not two.
        // 第 3 条：一条日志的堆栈与下一条日志之间只空一行，而不是两行。
        [Test]
        public void ErrorStack_IsFollowedByOneBlankLine()
        {
            string id = Id();
            Start();
            Debug.LogError("probe-error-" + id);
            Debugx.LogAdm("probe-next-" + id);
            string text = Stop().Replace("\r\n", "\n");

            int at = text.IndexOf("probe-error-" + id, StringComparison.Ordinal);
            int next = text.LastIndexOf('\n', text.IndexOf("probe-next-" + id, StringComparison.Ordinal)) + 1;
            Assert.GreaterOrEqual(at, 0, "the error was not written");
            string entry = text.Substring(at, next - at);
            StringAssert.Contains(nameof(ErrorStack_IsFollowedByOneBlankLine), entry, "the error's stack was not written");
            StringAssert.EndsWith("\n\n", entry, "expected one blank line after the stack");
            StringAssert.DoesNotEndWith("\n\n\n", entry, "expected only one blank line after the stack");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowProbe(string id) => throw new InvalidOperationException("probe-exception-" + id);

        // Exceptions and asserts follow the Error stack setting, and the stack starts on the line after the message.
        // 异常与断言跟随 Error 的堆栈设置，且堆栈从消息的下一行开始。
        [TestCase(true)]
        [TestCase(false)]
        public void ErrorExceptionAssert_StackFollowsErrorSetting_OnItsOwnLine(bool errorStack)
        {
            Settings.enableErrorStackTrace = errorStack;
            string id = Id();
            Start();
            try { ThrowProbe(id); }
            catch (InvalidOperationException e) { Debug.LogException(e); }
            Debug.LogAssertion("probe-assert-" + id);
            Debug.LogError("probe-error-" + id);
            string text = Stop();

            const string self = nameof(ErrorExceptionAssert_StackFollowsErrorSetting_OnItsOwnLine);
            AssertStack(text, "probe-exception-" + id, nameof(ThrowProbe), errorStack);
            AssertStack(text, "probe-assert-" + id, self, errorStack);
            AssertStack(text, "probe-error-" + id, self, errorStack);
        }

        private static void AssertStack(string text, string token, string frame, bool expected)
        {
            int at = text.IndexOf(token, StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, token + " was not written");
            int eol = text.IndexOf('\n', at);
            if (eol < 0) eol = text.Length;
            StringAssert.DoesNotContain(frame, text.Substring(at, eol - at), "the stack must start on its own line: " + token);

            // This entry's stack: up to the next probe line. 本条的堆栈：到下一条探针行为止。
            int next = text.IndexOf("probe-", eol, StringComparison.Ordinal);
            string stack = text.Substring(eol, (next < 0 ? text.Length : next) - eol);
            Assert.AreEqual(expected, stack.Contains(frame), "stack of " + token + ":\n" + stack);
        }

        [Test]
        public void Flush_WritesBufferedPlainLogsNow()
        {
            Settings.recordAllNonDebugxLogs = true;
            string token = "probe-flush-" + Id();
            Start();
            Debug.Log(token);
            StringAssert.DoesNotContain(token, ReadLive(), "a plain log is expected to stay buffered until a flush");

            LogOutput.Flush();
            StringAssert.Contains(token, ReadLive());
        }

        // Swap in a writer whose stream always fails, like a full disk. 换上一个总是写入失败的写入流，类似磁盘已满。
        private static void BreakWriter()
        {
            FieldInfo writerField = typeof(LogOutput).GetField("_writer", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(writerField, "LogOutput._writer not found; update this test after renaming it.");
            ((StreamWriter)writerField.GetValue(null)).Dispose();
            writerField.SetValue(null, new StreamWriter(new FailingStream()));
        }

        private int WriteFailureReports() => _received.Count(m => m.Contains("LogOutput 写入失败"));

        // The failures here happen in Flush / RecordOver, outside Unity's log callback: a report logged from inside that
        // callback reaches the native Console but not Application.logMessageReceived, so this test couldn't see it.
        // 这里的失败发生在 Flush / RecordOver 中、Unity 日志回调之外：在回调里打出的报告只进原生 Console，
        // 不会经过 Application.logMessageReceived，本测试看不到。
        [Test]
        public void WriteFailure_IsReportedOncePerRecording()
        {
            for (int recording = 1; recording <= 2; recording++)
            {
                Start();
                BreakWriter();
                // Plain logs stay in the writer's buffer, so nothing fails inside the log callback.
                // 普通日志留在写入流的缓冲里，所以日志回调里不会失败。
                for (int i = 0; i < 3; i++) Debug.Log(DebugxProjectSettings.DebugxTag + " probe-write-" + i);
                LogOutput.Flush();
                LogOutput.Flush();
                LogOutput.RecordOver();

                Assert.AreEqual(recording, WriteFailureReports(),
                    "expected one write-failure report per recording:\n" + string.Join("\n", _received));
            }
        }

        private sealed class FailingStream : Stream
        {
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => 0; set => throw new NotSupportedException(); }
            public override void Flush() => throw new IOException("probe: disk full");
            public override void Write(byte[] buffer, int offset, int count) => throw new IOException("probe: disk full");
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        // Appendix A10: the "logOutput over" notice is quiet while logging is switched off.
        // 附录 A10：关掉日志时不打印 "logOutput over" 提示。
        [TestCase(true)]
        [TestCase(false)]
        public void RecordOver_ClosingNotice_FollowsEnableLog(bool enableLog)
        {
            Start();
            Debugx.LogAdm("probe-content-" + Id()); // an empty file is deleted without a notice. 空文件会被直接删除且不提示。
            Debugx.enableLog = enableLog;
            LogOutput.RecordOver();

            Assert.AreEqual(enableLog, _received.Any(m => m.Contains("logOutput over")));
            Assert.AreEqual(1, Directory.GetFiles(_dir).Length, "the log is archived either way");
        }
    }
}
#endif

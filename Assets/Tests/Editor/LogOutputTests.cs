#if DEBUG_X // Debugx.LogAdm calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.LogAdm 调用会被编译移除。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using DebugxLog.Tools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DebugxLog.Tests
{
    // The log file: which logs reach it (audit item 3's follow-up), stack layout (item 3), Flush (item 13), one report per
    // failed recording (item 6), the closing notice (appendix A10), the file header and rolling a full file (P2-3). Each test
    // records into its own temp folder.
    // 日志文件：哪些日志会写入（第 3 条的附带建议）、堆栈格式（第 3 条）、Flush（第 13 条）、写入失败每次录制只报一次（第 6 条）、
    // 结束提示（附录 A10）、文件头与换新文件（P2-3）。每个测试录制到各自的临时目录。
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
            return ReadShared(LivePath);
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
            ((StreamWriter)WriterField.GetValue(null)).Dispose();
            WriterField.SetValue(null, new StreamWriter(new FailingStream()));
        }

        private static FieldInfo WriterField
        {
            get
            {
                FieldInfo writerField = typeof(LogOutput).GetField("_writer", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(writerField, "LogOutput._writer not found; update this test after renaming it.");
                return writerField;
            }
        }

        private int WriteFailureReports() => _received.Sum(m => Count(m, "LogOutput 写入失败"));

        // The failures here happen in Flush / RecordOver, outside Unity's log callback, so they are reported at once. Failures
        // inside the callback are covered by the WriteFailureInCallback tests below.
        // 这里的失败发生在 Flush / RecordOver 中、Unity 日志回调之外，会立即报告。回调里的失败见下面的 WriteFailureInCallback 系列。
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

        // A warning/error is flushed inside Unity's log callback, so with a broken writer the failure happens there.
        // Unity doesn't pass a log printed inside that callback on to managed subscribers (both Debugx Consoles are such
        // subscribers), so the report has to come later, from outside the callback.
        // 警告/错误在 Unity 日志回调里刷盘，写入流坏掉时失败就发生在回调里。Unity 不会把回调里打的日志再传给托管订阅者
        //（两个 Debugx Console 都是这种订阅者），所以报告必须稍后在回调之外发出。
        private static void FailInCallback() => Debug.LogError("probe-fail-in-callback");

        // Wait until the main thread's context has run everything posted so far (it runs in order). In edit mode that can take
        // more than a few editor updates, so counting frames is not enough.
        // 等到主线程上下文把此前排队的都执行完（按顺序执行）。编辑模式下可能不止几次编辑器更新，所以不能只数帧数。
        private static IEnumerator WaitForDeferredReports()
        {
            bool done = false;
            SynchronizationContext.Current.Post(_ => done = true, null);
            double start = UnityEditor.EditorApplication.timeSinceStartup;
            while (!done && UnityEditor.EditorApplication.timeSinceStartup - start < 10) yield return null;
            Assert.IsTrue(done, "the main thread's context did not run within 10 s");
        }

        [UnityTest]
        public IEnumerator WriteFailureInCallback_IsReportedOnceOnALaterFrame()
        {
            Start();
            BreakWriter();
            FailInCallback();
            FailInCallback();
            yield return WaitForDeferredReports();
            Assert.AreEqual(1, WriteFailureReports(), string.Join("\n", _received));

            FailInCallback();
            yield return WaitForDeferredReports();
            LogOutput.RecordOver();
            yield return WaitForDeferredReports();
            Assert.AreEqual(1, WriteFailureReports(), "later failures of the same recording must stay quiet");
        }

        // _received is filled by Application.logMessageReceived, which only fires for main-thread logs, so this also checks
        // that the report is printed on the main thread.
        // _received 由 Application.logMessageReceived 填充，它只在主线程触发，所以这里也验证了报告是在主线程打出的。
        [UnityTest]
        public IEnumerator WriteFailureInCallback_OnWorkerThreads_IsReportedOnce()
        {
            Start();
            BreakWriter();
            var threads = new Thread[4];
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new Thread(() => { for (int n = 0; n < 20; n++) FailInCallback(); });
                threads[i].Start();
            }
            foreach (Thread thread in threads) thread.Join();
            yield return WaitForDeferredReports();
            Assert.AreEqual(1, WriteFailureReports(), string.Join("\n", _received));
        }

        // The app may quit (RecordOver) or be killed in the background (Flush) before the next frame: both send a waiting
        // report at once, and the deferred one must not repeat it.
        // 程序可能在下一帧之前退出（RecordOver）或在后台被杀（Flush）：两者都立即补发等待中的报告，之后推迟的那次不能再重复。
        [UnityTest]
        public IEnumerator WriteFailureInCallback_IsReportedAtOnce_ByRecordOverOrFlush([Values(true, false)] bool recordOver)
        {
            Start();
            BreakWriter();
            FailInCallback();
            if (recordOver) LogOutput.RecordOver();
            else LogOutput.Flush();
            Assert.AreEqual(1, WriteFailureReports(), string.Join("\n", _received));

            yield return WaitForDeferredReports();
            Assert.AreEqual(1, WriteFailureReports(), "the deferred report repeated it");
        }

        // Two recordings within one frame: the first one's deferred call is still queued when the second one fails.
        // 同一帧内两次录制：第二次失败时，第一次推迟的调用还在排队。
        [UnityTest]
        public IEnumerator WriteFailureInCallback_IsReportedOncePerRecording_WithinOneFrame()
        {
            for (int recording = 1; recording <= 2; recording++)
            {
                Start();
                BreakWriter();
                FailInCallback();
                LogOutput.RecordOver();
                Assert.AreEqual(recording, WriteFailureReports(), string.Join("\n", _received));
            }

            yield return WaitForDeferredReports();
            Assert.AreEqual(2, WriteFailureReports(), "a deferred report repeated one already sent");
        }

        // Queues posted work and never runs it, like the context of a run that is over.
        // 只排队、从不执行，类似已结束的那次运行留下的上下文。
        private sealed class DeadContext : SynchronizationContext
        {
            public int Posts;
            public override void Post(SendOrPostCallback d, object state) => Interlocked.Increment(ref Posts);
        }

        // With domain reload disabled the statics survive into the next run: neither the old context nor an unsent report may.
        // 关闭域重载时静态字段会留到下一次运行：旧的上下文和没发出的报告都不能留下。
        [UnityTest]
        public IEnumerator RecordStart_DropsThePreviousRunsContextAndUnsentReport()
        {
            var dead = new DeadContext();
            SynchronizationContext current = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(dead);
            try { Start(); }
            finally { SynchronizationContext.SetSynchronizationContext(current); }
            BreakWriter();
            FailInCallback();
            Assert.AreEqual(1, dead.Posts, "the failure was not deferred to the context of RecordStart");

            // The next run starts without RecordOver having run. The broken writer is dropped so that RecordStart succeeds.
            // 没有执行过 RecordOver 就开始下一次运行。丢掉坏的写入流，使 RecordStart 能成功。
            WriterField.SetValue(null, null);
            Start();
            LogOutput.Flush();
            yield return WaitForDeferredReports();
            Assert.AreEqual(0, WriteFailureReports(), "the previous run's report leaked into this one");

            BreakWriter();
            FailInCallback();
            yield return WaitForDeferredReports();
            Assert.AreEqual(1, WriteFailureReports(), "this run's report did not arrive");
            Assert.AreEqual(1, dead.Posts, "this run still used the previous run's context");
        }

        private sealed class FailingStream : Stream
        {
            public long At; // the size the writer sees. 写入流看到的大小。
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => At; set => throw new NotSupportedException(); }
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

        private const string HeaderMark = "==== Debugx Log ====";

        private string LivePath => Path.Combine(_dir, "DebugxLog.log");

        private string[] Archives() => Directory.GetFiles(_dir, "DebugxLog-*.log");

        // Read a file that may still be open for writing. 读取可能仍在写入的文件。
        private static string ReadShared(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs))
                return reader.ReadToEnd();
        }

        private static int Count(string text, string part) => text.Split(new[] { part }, StringSplitOptions.None).Length - 1;

        private static int CountInAll(IEnumerable<string> paths, string part) => paths.Sum(p => Count(ReadShared(p), part));

        private static long MaxLogFileSize
        {
            get
            {
                FieldInfo field = typeof(LogOutput).GetField("MaxLogFileSize", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(field, "LogOutput.MaxLogFileSize not found; update this test after renaming it.");
                return (long)field.GetRawConstantValue();
            }
        }

        // Jump to the size limit without writing 20 MB of logs, which would go to Editor.log too.
        // 直接跳到大小上限，不真写 20 MB 日志（那会同时灌进 Editor.log）。
        private static void FillToLimit()
        {
            var writer = (StreamWriter)WriterField.GetValue(null);
            writer.Flush();
            writer.BaseStream.SetLength(MaxLogFileSize);
            writer.BaseStream.Position = MaxLogFileSize;
        }

        // Occurrences, not logs: reports waiting for the same frame are printed as one log.
        // 数出现次数而不是日志条数：等同一帧的几条报告会合成一条日志打出。
        private int RollFailureReports() => _received.Sum(m => Count(m, "LogOutput 换新的日志文件失败"));

        [Test]
        public void Header_IsWrittenOnce_BeforeTheFirstLine()
        {
            Start();
            Assert.AreEqual(0, new FileInfo(LivePath).Length, "nothing may be written before the first log");
            string first = "probe-first-" + Id();
            Debugx.LogAdm(first);
            Debugx.LogAdm("probe-second");
            string text = Stop();

            StringAssert.StartsWith(HeaderMark, text);
            Assert.AreEqual(1, Count(text, HeaderMark));
            string header = text.Substring(0, text.IndexOf(first, StringComparison.Ordinal));
            foreach (string value in new[]
                     {
                         Application.version, Application.unityVersion, SystemInfo.deviceModel, SystemInfo.operatingSystem,
                         SystemInfo.systemMemorySize + " MB", Screen.width + " x " + Screen.height
                     })
                StringAssert.Contains(value, header);
        }

        [Test]
        public void NoLogs_LeavesNoFile()
        {
            Start();
            LogOutput.RecordOver();
            Assert.IsEmpty(Directory.GetFiles(_dir));
        }

        [Test]
        public void FullFile_IsArchived_AndTheNextLineStartsANewFileWithAHeader()
        {
            Start();
            Debugx.LogAdm("probe-before");
            FillToLimit();
            Assert.AreEqual(0, Archives().Length, "the file must not roll before the next log");
            Debugx.LogAdm("probe-after");
            LogOutput.Flush();

            Assert.AreEqual(1, Archives().Length);
            string old = ReadShared(Archives()[0]);
            StringAssert.Contains("probe-before", old);
            StringAssert.DoesNotContain("probe-after", old);
            string live = ReadLive();
            StringAssert.StartsWith(HeaderMark, live);
            StringAssert.Contains("probe-after", live);
            StringAssert.DoesNotContain("probe-before", live);
        }

        // Full, but no further log: only the full file remains, no file with just a header.
        // 写满后不再有日志：只留下写满的文件，没有只含文件头的文件。
        [Test]
        public void FullFile_WithoutFurtherLogs_LeavesNoHeaderOnlyFile()
        {
            Start();
            Debugx.LogAdm("probe-before");
            FillToLimit();
            Debugx.LogAdm("probe-after");
            FillToLimit();
            LogOutput.RecordOver();

            string[] files = Directory.GetFiles(_dir);
            Assert.AreEqual(2, files.Length);
            foreach (string file in files) StringAssert.Contains("probe-", ReadShared(file));
        }

        // The roll happens on whichever thread logs: no main-thread-only API there, and no line lost or written twice.
        // 换文件发生在打日志的那个线程上：不能用只限主线程的 API，日志也不能丢失或重复。
        [UnityTest]
        public IEnumerator FullFile_RollsOnWorkerThreads_WithoutLosingLines()
        {
            const int threadCount = 4, lines = 50;
            Start();
            Debugx.LogAdm("probe-before");
            FillToLimit();
            string token = Id();
            var threads = new Thread[threadCount];
            for (int i = 0; i < threads.Length; i++)
            {
                int t = i;
                threads[i] = new Thread(() => { for (int n = 0; n < lines; n++) Debugx.LogAdm($"probe-{token}-{t}-{n}."); });
                threads[i].Start();
            }
            foreach (Thread thread in threads) thread.Join();
            LogOutput.Flush();
            yield return WaitForDeferredReports();

            Assert.AreEqual(1, Archives().Length);
            string live = ReadLive();
            StringAssert.StartsWith(HeaderMark, live);
            for (int t = 0; t < threadCount; t++)
                for (int n = 0; n < lines; n++)
                    Assert.AreEqual(1, Count(live, $"probe-{token}-{t}-{n}."), $"thread {t}, line {n}");
            Assert.AreEqual(0, RollFailureReports() + WriteFailureReports(), string.Join("\n", _received));
        }

        // The full file can't be renamed (another program holds it): keep writing it, try only once, report once and later.
        // 写满的文件改不了名（被其他程序占用）：继续写它，只尝试一次，只报一次，且推迟报告。
        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)] // only Windows locks an open file. 只有 Windows 会锁住打开的文件。
        public IEnumerator RollFailure_CannotRename_KeepsWritingTheSameFile_ReportedOnce()
        {
            Start();
            Debugx.LogAdm("probe-before");
            FillToLimit();
            using (new FileStream(LivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                for (int i = 0; i < 5; i++) Debug.LogError("probe-held-" + i);
                Assert.AreEqual(0, RollFailureReports(), "the report must wait until the log callback is over");
                yield return WaitForDeferredReports();
            }
            // Free again, but this recording must not retry. 文件已放开，但本次录制不再重试。
            for (int i = 0; i < 5; i++) Debug.LogError("probe-released-" + i);
            yield return WaitForDeferredReports();

            Assert.AreEqual(1, RollFailureReports(), string.Join("\n", _received));
            Assert.AreEqual(0, WriteFailureReports(), string.Join("\n", _received));
            Assert.AreEqual(0, Archives().Length);
            string live = ReadLive();
            Assert.AreEqual(1, Count(live, HeaderMark));
            StringAssert.Contains("probe-before", live);
            for (int i = 0; i < 5; i++)
            {
                StringAssert.Contains("probe-held-" + i, live);
                StringAssert.Contains("probe-released-" + i, live);
            }
        }

        // Neither a new file nor the old one can be opened: stop, and report that once.
        // 新文件和原来的文件都打不开：停止录制，只报一次。
        [UnityTest]
        public IEnumerator RollFailure_NothingCanBeOpened_StopsAndReportsOnce()
        {
            Start();
            FillToLimit();
            ((StreamWriter)WriterField.GetValue(null)).Dispose();
            File.Delete(LivePath);
            Directory.CreateDirectory(LivePath); // a folder with the file's name. 与文件同名的文件夹。
            WriterField.SetValue(null, new StreamWriter(new FailingStream { At = MaxLogFileSize }));
            for (int i = 0; i < 5; i++) FailInCallback();
            yield return WaitForDeferredReports();

            Assert.IsFalse(LogOutput.IsRecording);
            Assert.AreEqual(1, RollFailureReports(), string.Join("\n", _received));
            StringAssert.Contains("停止写入", _received.Single(m => m.Contains("LogOutput 换新的日志文件失败")));
        }

        // Failing to roll must not use up the write-failure report: a disk that fills up later is still reported.
        // 换文件失败不能占掉写入失败的那次报告：之后磁盘写满仍要报。
        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)] // only Windows locks an open file. 只有 Windows 会锁住打开的文件。
        public IEnumerator RollFailure_ThenWriteFailure_EachReportedOnce()
        {
            Start();
            FillToLimit();
            using (new FileStream(LivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                Debug.LogError("probe-held");
            BreakWriter();
            for (int i = 0; i < 3; i++) FailInCallback();
            yield return WaitForDeferredReports();
            FailInCallback();
            yield return WaitForDeferredReports();

            Assert.AreEqual(1, RollFailureReports(), string.Join("\n", _received));
            Assert.AreEqual(1, WriteFailureReports(), string.Join("\n", _received));
        }

        // A full file whose last buffered lines can't be written (disk full): reported once, and a new file is still started.
        // 写满的文件最后一段缓冲写不进去（磁盘已满）：只报一次，仍会换新文件。
        [UnityTest]
        public IEnumerator RollWithFailingWriter_IsReportedOnce_AndGoesOnInANewFile()
        {
            Start();
            Debugx.LogAdm("probe-before");
            LogOutput.Flush();
            ((StreamWriter)WriterField.GetValue(null)).Dispose();
            WriterField.SetValue(null, new StreamWriter(new FailingStream { At = MaxLogFileSize }));
            // Something in the buffer, so that closing the writer fails. 缓冲里留点内容，使关闭写入流时失败。
            ((StreamWriter)WriterField.GetValue(null)).Write("buffered");
            for (int i = 0; i < 3; i++) Debug.LogError("probe-after-" + i);
            yield return WaitForDeferredReports();

            Assert.AreEqual(1, WriteFailureReports(), string.Join("\n", _received));
            Assert.AreEqual(0, RollFailureReports(), string.Join("\n", _received));
            Assert.AreEqual(1, Archives().Length);
            string live = ReadLive();
            for (int i = 0; i < 3; i++) StringAssert.Contains("probe-after-" + i, live);
        }

        // Another game instance is writing DebugxLog.log: this one writes, rolls and archives a file of its own.
        // 另一个游戏实例正在写 DebugxLog.log：本实例写自己的文件，换文件与存档也都用自己的。
        [Test]
        [UnityPlatform(RuntimePlatform.WindowsEditor)] // only Windows locks an open file. 只有 Windows 会锁住打开的文件。
        public void FileHeldByAnotherInstance_IsLeftAlone_AndALogOfItsOwnIsWritten()
        {
            Directory.CreateDirectory(_dir);
            using (var other = new FileStream(LivePath, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite))
            {
                other.Write(new byte[] { 1, 2, 3 }, 0, 3);
                other.Flush();
                Start();
                string own = Archives().Single();
                StringAssert.Contains(Path.GetFileName(own), _received.Single(m => m.Contains("LogOutput 无法存档或新建")));

                Debugx.LogAdm("probe-before");
                FillToLimit();
                Debugx.LogAdm("probe-after");
                LogOutput.Flush();
                StringAssert.StartsWith(HeaderMark, ReadShared(own));
                StringAssert.Contains("probe-after", ReadShared(own));
                StringAssert.DoesNotContain("probe-before", ReadShared(own));

                LogOutput.RecordOver();
                CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, ReadShared(LivePath).Select(c => (byte)c));
            }

            Assert.AreEqual(2, Archives().Length);
            foreach (string archive in Archives()) StringAssert.StartsWith(HeaderMark, ReadShared(archive));
            Assert.AreEqual(1, CountInAll(Archives(), "probe-before"));
            Assert.AreEqual(1, CountInAll(Archives(), "probe-after"));
        }

        // Another game instance can take the archive name between the check and the rename. The method is private, so the test plays
        // the other instance inside its callback.
        // 检查之后、改名之前，存档的名字可能被另一个游戏实例占用。该方法是私有的，测试在它的回调里扮演另一个实例。
        [Test]
        public void ArchiveNameTakenMeanwhile_UsesTheNextOne_OtherFailuresAreThrown()
        {
            MethodInfo method = typeof(LogOutput).GetMethod("UseTimestampedPath", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "LogOutput.UseTimestampedPath not found; update this test after renaming it.");
            string Use(Action<string> create) => (string)method.Invoke(null, new object[] { _dir, new DateTime(2000, 1, 1), create });

            Directory.CreateDirectory(_dir);
            string source = Path.Combine(_dir, "source");
            File.WriteAllText(source, "mine");
            int calls = 0;
            string used = Use(path =>
            {
                if (++calls <= 2) File.WriteAllText(path, "other");
                File.Move(source, path);
            });
            Assert.AreEqual("DebugxLog-2000.01.01-00.00.00-2.log", Path.GetFileName(used));
            Assert.AreEqual("mine", File.ReadAllText(used));
            Assert.AreEqual(2, Archives().Count(p => File.ReadAllText(p) == "other"));

            calls = 0;
            var thrown = Assert.Throws<TargetInvocationException>(() => Use(path => { calls++; throw new IOException("probe: disk full"); }));
            StringAssert.Contains("disk full", thrown.InnerException.Message);
            Assert.AreEqual(3, calls);

            // A create that leaves its file behind and still fails must not go on forever. 留下文件却仍失败的 create 不能一直循环下去。
            Assert.Throws<TargetInvocationException>(() => Use(path => { File.WriteAllText(path, ""); throw new IOException("probe"); }));
        }

        private class LogsWhileConstructed : MonoBehaviour
        {
            public static string Message;
            private readonly bool _logged = Log();

            private static bool Log()
            {
                if (Message != null) Debugx.LogAdm(Message);
                return true;
            }
        }

        // Time.frameCount can't be read there. 那里不能读取 Time.frameCount。
        [Test]
        public void LogFromAFieldInitializer_IsWritten_AndReachesLaterSubscribers()
        {
            Start();
            int reached = 0;
            Application.LogCallback later = (message, stack, type) => { if (message.Contains("probe-constructed")) reached++; };
            Application.logMessageReceivedThreaded += later; // after LogOutput's own. 排在 LogOutput 自己的之后。
            GameObject go = null;
            try
            {
                LogsWhileConstructed.Message = "probe-constructed";
                go = new GameObject("LogsWhileConstructed", typeof(LogsWhileConstructed));
            }
            finally
            {
                LogsWhileConstructed.Message = null;
                Application.logMessageReceivedThreaded -= later;
                if (go) UnityEngine.Object.DestroyImmediate(go);
            }
            Debugx.LogAdm("probe-next");

            Assert.AreEqual(1, reached);
            string[] lines = Stop().Split('\n').Where(l => l.Contains("probe-")).ToArray();
            Assert.AreEqual(2, lines.Length, string.Join("\n", lines));
            StringAssert.IsMatch(@"^\[[\d\-]+ [\d:]+\]\[-\].*probe-constructed", lines[0]);
            StringAssert.IsMatch(@"^\[[\d\-]+ [\d:]+\]\[\d+\].*probe-next", lines[1]);
        }

        // Rolling also removes old archives beyond the limit, after the log callback is over.
        // 换文件时也会清理超出数量的旧存档，在日志回调结束之后进行。
        [UnityTest]
        public IEnumerator FullFile_CleansUpOldArchives()
        {
            Start();
            for (int i = 0; i < 25; i++)
            {
                string path = Path.Combine(_dir, $"DebugxLog-2000.01.01-00.00.{i:00}.log");
                File.WriteAllText(path, "old");
                File.SetLastWriteTime(path, new DateTime(2000, 1, 1, 0, 0, i));
            }
            Debugx.LogAdm("probe-before");
            FillToLimit();
            Debugx.LogAdm("probe-after");
            Assert.AreEqual(26, Archives().Length, "nothing may be deleted while logging");
            yield return WaitForDeferredReports();

            string[] archives = Archives();
            Assert.AreEqual(20, archives.Length);
            Assert.AreEqual(1, CountInAll(archives, "probe-before"), "the file just archived must be kept");
            Assert.IsFalse(archives.Any(p => p.EndsWith("00.00.05.log")), "the oldest must go first");
            Assert.IsTrue(archives.Any(p => p.EndsWith("00.00.06.log")));
        }

        // The previous run never reached RecordOver and its writer is broken: the next recording still starts.
        // 上一次运行没有走到 RecordOver，且写入流已损坏：下一次录制仍能开始。
        [Test]
        public void RecordStart_AfterABrokenWriter_StillRecords()
        {
            Start();
            BreakWriter();
            Debug.Log(DebugxProjectSettings.DebugxTag + " probe-buffered"); // so that closing the writer fails. 使关闭写入流时失败。
            Start();
            Assert.IsTrue(LogOutput.IsRecording);
            Assert.AreEqual(1, WriteFailureReports(), "the previous recording's failure is reported");
            Debugx.LogAdm("probe-next");
            StringAssert.Contains("probe-next", Stop());
            Assert.IsFalse(LogOutput.IsRecording);
        }
    }
}
#endif

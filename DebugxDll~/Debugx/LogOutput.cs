using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;

namespace DebugxLog.Tools
{
    /// <summary>
    /// Utility class for outputting logs to a local .txt file.
    /// 输出Log到本地txt文件工具类。
    /// </summary>
    public static class LogOutput
    {
        private static DebugxProjectSettings Settings => DebugxProjectSettings.Instance;
        private static bool Enable => Settings != null && Settings.logOutput;
        private static bool LogStackTrace => Settings != null && Settings.enableLogStackTrace;
        private static bool WarningStackTrace => Settings != null && Settings.enableWarningStackTrace;
        private static bool ErrorStackTrace => Settings != null && Settings.enableErrorStackTrace;
        private static bool RecordAllNonDebugxLogs => Settings != null && Settings.recordAllNonDebugxLogs;

        private const string FileName = "DebugxLog";
        private const string FileNameFull = "DebugxLog.log";
        private const string FileType = ".log";
        private static string _directoryPath;
        
        /// <summary>
        /// Output folder path.
        /// 输出文件夹路径。
        /// </summary>
        public static string DirectoryPath
        {
            get => _directoryPath;
            set { if (!string.IsNullOrEmpty(value)) _directoryPath = value; }
        }
        private static string _savePath;
        private static readonly System.Object _locker = new System.Object();
        private static readonly StringBuilder _logBuilder = new StringBuilder();
        private static StreamWriter _writer;
        private static bool _isSubscribed;
        // Set in RecordStart (main thread). Time.frameCount may only be read there; other threads' lines get "-".
        // 在 RecordStart（主线程）中记录。Time.frameCount 只能在主线程读取；其他线程的行写 "-"。
        private static int _mainThreadId;
        // A write failure (e.g. a full disk) is reported once per recording, see FirstWriteError. Guarded by _locker.
        // 写入失败（如磁盘已满）每次录制只报告一次，见 FirstWriteError。由 _locker 保护。
        private static bool _writeFailureReported;
        // A failure inside LogCallBack waits here until it can be reported outside Unity's log callback: Unity doesn't pass
        // logs printed inside it on to managed subscribers such as the Debugx Consoles. Guarded by _locker.
        // LogCallBack 里的失败先存在这里，等到 Unity 日志回调之外再报告：回调里打的日志，Unity 不会再传给托管订阅者
        //（如 Debugx Console）。由 _locker 保护。
        private static string _pendingWriteError;
        // The main thread's context, taken in RecordStart: runs the deferred report on the next frame. Guarded by _locker.
        // 在 RecordStart 中取得的主线程上下文：在下一帧执行推迟的报告。由 _locker 保护。
        private static SynchronizationContext _mainContext;

        // Regular expression used to trim color code.
        // 用于裁剪color代码的正则表达式。
        // 标签正则由 DebugxProjectSettings.DebugxTag 常量动态构造，避免标签改动后与硬编码正则不同步。
        // The tag regex is built from the DebugxProjectSettings.DebugxTag constant to stay in sync if the tag changes.
        // color 标签匹配任意 <color=...>（含 6/8 位十六进制与命名颜色），不再只认 6 位十六进制。
        // The color pattern matches any <color=...> (6/8-digit hex or named colors), not just 6-digit hex.
        private static readonly string _tagEscaped = Regex.Escape(DebugxProjectSettings.DebugxTag);
        private static readonly Regex _regexMessageCut = new Regex($@"<color=[^>]*>|</color>|{_tagEscaped}", RegexOptions.Compiled);

        /// <summary>
        /// Start of logging.
        /// 记录开始。
        /// </summary>
        public static void RecordStart()
        {
            if (!Enable) return;

            if (string.IsNullOrEmpty(_directoryPath))
            {
                _directoryPath = Application.persistentDataPath;
            }

            string savePath = Path.Combine(DirectoryPath, FileNameFull);

            // PC directory: C:\Users\UserName\AppData\LocalLow\DefaultCompany\ProjectName
            // PC目录为：C:\Users\UserName\AppData\LocalLow\DefaultCompany\ProjectName

            if (string.IsNullOrEmpty(savePath)) return;

            FileInfo fileInfo = new FileInfo(savePath);

            // Create folder.
            // 创建文件夹。
            _directoryPath = fileInfo.DirectoryName;
            if (!string.IsNullOrEmpty(_directoryPath) && !Directory.Exists(_directoryPath))
            {
                Directory.CreateDirectory(_directoryPath);
            }

            try
            {
                // 在 _locker 内切换写入流并发布 _savePath，与可能来自后台线程的 LogCallBack 互斥；
                // _savePath 仅在写入流就绪后才发布，维持 "_savePath 非空 ⇒ _writer 有效" 的不变式。
                // Swap the writer and publish _savePath inside _locker so a possibly background-thread LogCallBack cannot
                // race the dispose/create. Publish _savePath only after the writer is ready to keep the invariant
                // "_savePath non-null ⇒ _writer valid".
                lock (_locker)
                {
                    // With domain reload disabled these outlive the previous run: take over neither.
                    // 关闭域重载时这两个会留到下一次运行：都不沿用。
                    _pendingWriteError = null;
                    _mainContext = SynchronizationContext.Current;

                    if (_writer != null)
                    {
                        _writer.Dispose();
                        _writer = null;
                    }

                    // A log left by a session that never reached RecordOver (crash, killed process) would be wiped by
                    // FileMode.Create: archive it first, named after its last write time (about when that session ended).
                    // If it can't be moved (e.g. held by another game instance), append to it instead of truncating it.
                    // 未走到 RecordOver 的会话（崩溃、进程被杀）留下的日志会被 FileMode.Create 清空：先按其最后写入时间
                    // （约为该会话结束的时间）存档。若无法移动（如被另一个游戏实例占用），改为追加写入而不是清空。
                    FileMode mode = FileMode.Create;
                    try
                    {
                        ArchiveLogFile(savePath, File.GetLastWriteTime(savePath));
                    }
                    catch (Exception ex)
                    {
                        mode = FileMode.Append;
                        UnityEngine.Debug.LogError("[Debugx] LogOutput.RecordStart 无法存档上次的日志，改为追加写入。" + ex.Message);
                    }

                    // 保持文件流常驻，减少每条日志的打开/关闭开销。
                    FileStream fs = new FileStream(savePath, mode, FileAccess.Write, FileShare.ReadWrite);
                    _writer = new StreamWriter(fs, new UTF8Encoding(false));
                    // 关闭自动刷盘，避免每条日志一次同步磁盘写；Log 级别缓冲，Warning/Error 及 RecordOver 时显式 Flush。
                    // Disable auto-flush to avoid a sync disk write per line; plain logs buffer, warnings/errors and RecordOver flush explicitly.
                    _writer.AutoFlush = false;
                    _writeFailureReported = false;
                    _savePath = savePath;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[Debugx] LogOutput.RecordStart 无法打开日志文件。" + ex.Message);
                return;
            }

            DeleteOldArchives(fileInfo.DirectoryName);

            _mainThreadId = Thread.CurrentThread.ManagedThreadId;

            // The threaded event also carries logs from worker threads; Application.logMessageReceived only fires for
            // main-thread logs, so worker-thread logs never reached the file.
            // threaded 事件也会带上子线程的日志；Application.logMessageReceived 只在主线程触发，子线程日志此前进不了文件。
            if (!_isSubscribed)
            {
                Application.logMessageReceivedThreaded += LogCallBack;
                _isSubscribed = true;
            }
        }

        /// <summary>
        /// End of logging.
        /// 记录结束。
        /// </summary>
        public static void RecordOver()
        {
            if (_isSubscribed)
            {
                Application.logMessageReceivedThreaded -= LogCallBack;
                _isSubscribed = false;
            }

            // 在 _locker 内关闭写入流并清空 _savePath，与在途的 LogCallBack 互斥，避免向已释放的流写入。
            // 清空 _savePath 后，任何后续 LogCallBack 都会因 _writer/_savePath 为空而不再触碰文件。
            // Close the writer and clear _savePath inside _locker so an in-flight LogCallBack cannot write to a disposed
            // stream. Once _savePath is cleared, any later LogCallBack stops touching the file.
            string savePath;
            string writeError = null;
            lock (_locker)
            {
                if (_writer != null)
                {
                    // Dispose flushes, and closes the file even when that flush fails (e.g. disk full), so the failure is
                    // reported instead of escaping into the caller (DebugxManager.OnDestroy).
                    // Dispose 会刷盘，且即使刷盘失败（如磁盘已满）也会关闭文件；失败被报告，而不是抛进调用方（DebugxManager.OnDestroy）。
                    try { _writer.Dispose(); }
                    catch (Exception ex) { writeError = FirstWriteError(ex); }
                    _writer = null;
                }

                // There may be no next frame: send a report still waiting for it now.
                // 可能已经没有下一帧：还在等下一帧的报告现在就发。
                writeError = TakePendingWriteError() ?? writeError;

                savePath = _savePath;
                _savePath = null;
            }

            ReportWriteError(writeError);

            try
            {
                // Rename the printed file so a later session can't overwrite it.
                // 将打印的文件重命名，避免之后的会话覆盖它。
                string archivedPath = ArchiveLogFile(savePath, DateTime.Now);
                if (archivedPath != null && Debugx.enableLog) // quiet while logging is switched off. 关掉日志时不提示。
                    Debugx.LogAdm($"logOutput over, file path : {archivedPath}");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[Debugx] LogOutput.RecordOver 执行失败。" + ex.Message);
            }
        }

        // Move a finished log to a timestamped name in the same folder so a later session can't overwrite it; an empty
        // file is deleted instead. Returns the archived path, or null when there was nothing to keep. Throws on I/O errors.
        // 将已结束的日志改名为同目录下带时间戳的文件，避免之后的会话覆盖它；空文件直接删除。返回存档路径，无需保留时返回 null。
        // I/O 出错时抛出异常。
        // Archived logs kept per folder. Every session archives one, so a device or machine that runs a development build
        // every day would otherwise collect log files forever.
        // 每个目录保留的存档日志数。每次运行都会存档一个，否则每天运行开发版的设备/机器会一直累积日志文件。
        private const int MaxArchivedLogs = 20;

        // Delete the oldest archived logs beyond MaxArchivedLogs. Best effort: a file that can't be deleted is left alone.
        // 删除超出 MaxArchivedLogs 的最旧存档日志。尽力而为：删不掉的文件保留不动。
        private static void DeleteOldArchives(string directory)
        {
            try
            {
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return;

                string[] archives = Directory.GetFiles(directory, FileName + "-*" + FileType);
                if (archives.Length <= MaxArchivedLogs) return;

                Array.Sort(archives, (a, b) => File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)));
                for (int i = 0; i < archives.Length - MaxArchivedLogs; i++)
                {
                    try { File.Delete(archives[i]); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[Debugx] LogOutput 清理旧日志失败。" + ex.Message);
            }
        }

        private static string ArchiveLogFile(string logPath, DateTime stamp)
        {
            if (string.IsNullOrEmpty(logPath) || !File.Exists(logPath)) return null;

            FileInfo fileInfo = new FileInfo(logPath);
            if (fileInfo.Length == 0)
            {
                fileInfo.Delete();
                return null;
            }

            string directory = fileInfo.DirectoryName;
            string stampText = stamp.ToString("yyyy.MM.dd-HH.mm.ss", CultureInfo.InvariantCulture);
            string archivedPath = Path.Combine(directory, $"{FileName}-{stampText}{FileType}");
            int suffix = 1;
            while (File.Exists(archivedPath))
            {
                archivedPath = Path.Combine(directory, $"{FileName}-{stampText}-{suffix}{FileType}");
                suffix++;
            }

            File.Move(logPath, archivedPath);
            return archivedPath;
        }

        private static void LogCallBack(string message, string stackTrace, LogType type)
        {
            if (string.IsNullOrEmpty(_savePath)) return;

            message = message ?? string.Empty;
            // Non-Debugx errors, exceptions and failed asserts are always written: they are what a log file is read for.
            // Other non-Debugx logs only with recordAllNonDebugxLogs. An Ordinal substring check spots a Debugx log.
            // 非 Debugx 的错误、异常和断言失败总是写入：查日志文件主要就是为了它们。其他非 Debugx 日志只在开启
            // recordAllNonDebugxLogs 时写入。用 Ordinal 子串查找识别 Debugx 日志。
            if (!RecordAllNonDebugxLogs
                && type != LogType.Error && type != LogType.Exception && type != LogType.Assert
                && message.IndexOf(DebugxProjectSettings.DebugxTag, StringComparison.Ordinal) < 0) return;

            string writeError = null;
            SynchronizationContext mainContext;
            lock (_locker)
            {
                mainContext = _mainContext;

                // Trim color code.
                // 裁剪Color代码。
                message = _regexMessageCut.Replace(message, "");

                string strTime = DateTime.Now.ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                _logBuilder.Append('[').Append(strTime).Append("][");
                if (Thread.CurrentThread.ManagedThreadId == _mainThreadId) _logBuilder.Append(Time.frameCount);
                else _logBuilder.Append('-');
                _logBuilder.Append(']').Append(message);

                // Whether to write the stack trace. Exceptions and asserts are errors too, so they follow the Error setting.
                // 是否写入堆栈跟踪。异常与断言也属于错误，跟随 Error 的设置。
                bool isError = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
                if (!string.IsNullOrEmpty(stackTrace)
                    && (type == LogType.Log && LogStackTrace
                        || type == LogType.Warning && WarningStackTrace
                        || isError && ErrorStackTrace))
                {
                    // The stack starts on its own line instead of running on from the end of the message.
                    // 堆栈另起一行，而不是接在消息末尾。
                    // Unity's stack ends with a line break, so WriteLine below leaves one blank line after it, as before.
                    // Unity 给的堆栈以换行结尾，下面的 WriteLine 再换一行，堆栈后照旧空一行。
                    _logBuilder.Append('\n').Append(stackTrace);
                }

                if (_logBuilder.Length > 0)
                {
                    try
                    {
                        // _writer 与 _savePath 在 _locker 内成对发布/清空，锁内 _writer 为空即表示录制已停止，直接跳过写入。
                        // _writer and _savePath are published/cleared together under _locker; a null _writer here means
                        // recording has stopped, so the line is simply skipped.
                        if (_writer != null)
                        {
                            _writer.WriteLine(_logBuilder.ToString());
                            // 重要日志（Warning/Error/Exception/Assert）立即刷盘，保证崩溃时不丢失。
                            // Flush important logs (Warning/Error/Exception/Assert) immediately so they survive a crash.
                            if (type != LogType.Log)
                                _writer.Flush();
                        }
                    }
                    catch (Exception ex)
                    {
                        writeError = FirstWriteError(ex);
                        if (writeError != null && mainContext != null) _pendingWriteError = writeError;
                    }

                    _logBuilder.Length = 0;
                }
            }

            if (writeError == null) return;

            // Outside the lock: the report is itself a [Debugx] log, which comes straight back into this callback.
            // 在锁外报告：这条报告本身也是 [Debugx] 日志，会立刻回到本回调。
            if (mainContext != null) mainContext.Post(ReportPendingWriteError, null);
            else ReportWriteError(writeError); // no context: only the native Console and Player.log get it. 没有上下文：只进原生 Console 与 Player.log。
        }

        // Runs outside Unity's log callback, on the frame after the failure. Finds nothing when RecordOver or Flush already
        // sent the report.
        // 在失败后的下一帧、Unity 日志回调之外执行。RecordOver 或 Flush 已发出报告时，这里什么也取不到。
        private static void ReportPendingWriteError(object state)
        {
            string writeError;
            lock (_locker) writeError = TakePendingWriteError();
            ReportWriteError(writeError);
        }

        // Call inside _locker. Whoever takes the waiting report is the only one to print it.
        // 在 _locker 内调用。等待中的报告被谁取走，就只由谁打印。
        private static string TakePendingWriteError()
        {
            string writeError = _pendingWriteError;
            _pendingWriteError = null;
            return writeError;
        }

        /// <summary>
        /// Write the buffered log lines to the file now. Plain logs are buffered and only warnings/errors flush, so call
        /// this when the app may be killed without notice, e.g. when it goes to the background on mobile
        /// (DebugxManager does this when the app is paused).
        /// 立即把缓冲中的日志行写入文件。普通日志会先缓冲，只有警告/错误才刷盘；应用可能被直接杀掉时调用，例如移动端切到后台
        ///（DebugxManager 会在应用暂停时调用）。
        /// </summary>
        public static void Flush()
        {
            string writeError = null;
            lock (_locker)
            {
                try
                {
                    if (_writer != null) _writer.Flush();
                }
                catch (Exception ex)
                {
                    writeError = FirstWriteError(ex);
                }

                // The app may be killed before the next frame (see above): don't leave a report waiting for it.
                // 应用可能在下一帧之前就被杀掉（见上）：不让报告继续等下一帧。
                writeError = TakePendingWriteError() ?? writeError;
            }

            ReportWriteError(writeError);
        }

        // Call inside _locker. The text to report for this failure, or null when this recording already reported one: with
        // a full disk every line fails, and a report per line would bury everything else.
        // 在 _locker 内调用。返回本次失败要报告的文本；本次录制已报告过则返回 null：磁盘满时每一行都会失败，每行都报会淹没其他日志。
        private static string FirstWriteError(Exception ex)
        {
            if (_writeFailureReported) return null;
            _writeFailureReported = true;
            return ex.Message;
        }

        // Call outside _locker. 在 _locker 外调用。
        private static void ReportWriteError(string writeError)
        {
            if (writeError != null)
                UnityEngine.Debug.LogError("[Debugx] LogOutput 写入失败，本次录制不再重复提示。 Writing the log file failed (reported once per recording). " + writeError);
        }
    }
}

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

        /// <summary>
        /// Whether logs are being written to a file under DirectoryPath right now. DirectoryPath is also set when file output is
        /// off, so it alone doesn't mean there is a log file.
        /// 当前是否正在把日志写入 DirectoryPath 下的文件。没有开启文件输出时 DirectoryPath 也有值，所以单看它不能说明有日志文件。
        /// </summary>
        public static bool IsRecording
        {
            get { lock (_locker) return _writer != null; }
        }

        // The file being written: DebugxLog.log, or a timestamped one when that couldn't be archived at start (see RecordStart)
        // or after a failed roll (see RollLogFile). Guarded by _locker.
        // 正在写的文件：DebugxLog.log；开始时无法将其存档（见 RecordStart）或换文件失败后（见 RollLogFile），则是带时间戳的文件。
        // 由 _locker 保护。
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
        // App and device info for the top of each file. Its APIs are main-thread only, so RecordStart takes it once.
        // 每个文件开头的程序与设备信息。取它的 API 只能在主线程调用，所以由 RecordStart 取一次。
        private static string _header;
        // Written together with the file's first line, so a file without logs stays empty and is deleted. Guarded by _locker.
        // 与文件的第一条日志一起写入，没有日志的文件因此仍是空的、会被删除。由 _locker 保护。
        private static bool _headerWritten;
        // Rolling failed: this recording keeps writing the file it has and doesn't try again. Guarded by _locker.
        // 换文件失败过：本次录制继续写现有的文件，不再尝试。由 _locker 保护。
        private static bool _rollFailed;
        // A failure inside LogCallBack waits here until it can be reported outside Unity's log callback: Unity doesn't pass
        // logs printed inside it on to managed subscribers such as the Debugx Consoles. Guarded by _locker.
        // LogCallBack 里的失败先存在这里，等到 Unity 日志回调之外再报告：回调里打的日志，Unity 不会再传给托管订阅者
        //（如 Debugx Console）。由 _locker 保护。
        private static string _pendingReport;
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

            // DebugxManager sets the directory: the project's Logs folder in the editor, <GameName>_Data in a Windows build
            // (persistentDataPath when that can't be written to), persistentDataPath/Log on Android, persistentDataPath elsewhere.
            // 目录由 DebugxManager 设置：编辑器中为工程的 Logs 文件夹；Windows 包为 <游戏名>_Data（不可写时改用 persistentDataPath）；
            // Android 为 persistentDataPath/Log；其他平台为 persistentDataPath。

            if (string.IsNullOrEmpty(savePath)) return;

            FileInfo fileInfo = new FileInfo(savePath);
            string header = BuildHeader();

            // Create folder.
            // 创建文件夹。
            _directoryPath = fileInfo.DirectoryName;
            if (!string.IsNullOrEmpty(_directoryPath) && !Directory.Exists(_directoryPath))
            {
                Directory.CreateDirectory(_directoryPath);
            }

            string previousError = null;
            string ownFileNotice = null;
            try
            {
                // 在 _locker 内切换写入流并发布 _savePath，与可能来自后台线程的 LogCallBack 互斥；
                // _savePath 仅在写入流就绪后才发布；非空时写入流也可能已停（见 RollLogFile），写入前仍要检查 _writer。
                // Swap the writer and publish _savePath inside _locker so a possibly background-thread LogCallBack cannot
                // race the dispose/create. Publish _savePath only after the writer is ready; the writer can still be gone while
                // it is set (see RollLogFile), so check _writer before writing.
                lock (_locker)
                {
                    // With domain reload disabled these outlive the previous run: take over neither.
                    // 关闭域重载时这两个会留到下一次运行：都不沿用。
                    _pendingReport = null;
                    _mainContext = SynchronizationContext.Current;

                    if (_writer != null)
                    {
                        // Left by a run that never reached RecordOver. Its failure (e.g. disk full) must not stop this recording.
                        // 未走到 RecordOver 的上一次运行留下的。它的失败（如磁盘已满）不能让这次录制起不来。
                        try { _writer.Dispose(); }
                        catch (Exception ex) { previousError = FirstWriteError(ex); }
                        _writer = null;
                    }

                    // Archive a log left by a session that never reached RecordOver (crash, killed process), named after its
                    // last write time (about when that session ended). If it can't be moved, another game instance is probably
                    // writing it: write a timestamped file instead of sharing it, as each instance writes at its own position
                    // and would overwrite the other's lines. CreateNew, as the other instance may be starting right now.
                    // 未走到 RecordOver 的会话（崩溃、进程被杀）留下的日志，按其最后写入时间（约为该会话结束的时间）存档。若无法移动，
                    // 多半是另一个游戏实例正在写它：另写一个带时间戳的文件，不共用，因为各实例按自己的位置写，会盖掉对方的内容。
                    // 用 CreateNew，因为另一个实例可能也正在启动。
                    try
                    {
                        ArchiveLogFile(savePath, File.GetLastWriteTime(savePath));
                        _writer = OpenWriter(savePath, FileMode.CreateNew);
                    }
                    catch (Exception ex)
                    {
                        savePath = UseTimestampedPath(_directoryPath, DateTime.Now, path => _writer = OpenWriter(path, FileMode.CreateNew));
                        ownFileNotice = "[Debugx] LogOutput 无法存档或新建 " + FileNameFull + "（可能正被另一个游戏实例使用），本次日志写入 "
                            + Path.GetFileName(savePath) + "。 " + FileNameFull + " can't be archived or created (another game instance"
                            + " may be using it), so this recording writes to " + Path.GetFileName(savePath) + ". " + ex.Message;
                    }

                    _header = header;
                    _headerWritten = false;
                    _rollFailed = false;
                    _writeFailureReported = false;
                    _savePath = savePath;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[Debugx] LogOutput.RecordStart 无法打开日志文件。" + ex.Message);
                return;
            }
            finally { Report(previousError); }

            if (ownFileNotice != null) UnityEngine.Debug.LogWarning(ownFileNotice);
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

        // Main thread only. 只能在主线程调用。
        private static string BuildHeader()
        {
            return string.Join(Environment.NewLine, new[]
            {
                "==== Debugx Log ====",
                "App version: " + Application.version,
                "Unity version: " + Application.unityVersion,
                "Device model: " + SystemInfo.deviceModel,
                "OS: " + SystemInfo.operatingSystem,
                "Memory: " + SystemInfo.systemMemorySize + " MB",
                "Resolution: " + Screen.width + " x " + Screen.height,
                "====================",
            });
        }

        private static StreamWriter OpenWriter(string path, FileMode mode)
        {
            // 保持文件流常驻，减少每条日志的打开/关闭开销。
            FileStream fs = new FileStream(path, mode, FileAccess.Write, FileShare.ReadWrite);
            StreamWriter writer = new StreamWriter(fs, new UTF8Encoding(false));
            // 关闭自动刷盘，避免每条日志一次同步磁盘写；Log 级别缓冲，Warning/Error 及 RecordOver 时显式 Flush。
            // Disable auto-flush to avoid a sync disk write per line; plain logs buffer, warnings/errors and RecordOver flush explicitly.
            writer.AutoFlush = false;
            return writer;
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
            string report = null;
            lock (_locker)
            {
                if (_writer != null)
                {
                    // Dispose flushes, and closes the file even when that flush fails (e.g. disk full), so the failure is
                    // reported instead of escaping into the caller (DebugxManager.OnDestroy).
                    // Dispose 会刷盘，且即使刷盘失败（如磁盘已满）也会关闭文件；失败被报告，而不是抛进调用方（DebugxManager.OnDestroy）。
                    try { _writer.Dispose(); }
                    catch (Exception ex) { report = FirstWriteError(ex); }
                    _writer = null;
                }

                // There may be no next frame: send a report still waiting for it now.
                // 可能已经没有下一帧：还在等下一帧的报告现在就发。
                report = JoinReports(TakePendingReport(), report);

                savePath = _savePath;
                _savePath = null;
            }

            Report(report);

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

        // Size at which a file is archived and a new one started, checked before each line: a file may end up a line longer.
        // With MaxArchivedLogs this keeps a folder at about 420 MB.
        // 单个文件达到这个大小就存档并换新文件。每条日志写入前检查，所以文件可能多出一条日志的长度。
        // 与 MaxArchivedLogs 一起，使一个目录最多约 420 MB。
        private const long MaxLogFileSize = 20L * 1024 * 1024;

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

            return UseTimestampedPath(fileInfo.DirectoryName, stamp, path => File.Move(logPath, path));
        }

        // Create a file at an unused DebugxLog-<time>[-N].log in directory with create, and return its path. Another game instance
        // may take the name between the check and create: then go on to the next one. Any other failure is thrown,
        // after two more tries: the name can be free again by now, when that instance has renamed its file in turn.
        // 用 create 在 directory 中一个未被占用的 DebugxLog-<时间>[-N].log 处生成文件，返回其路径。检查之后、create 之前，这个名字可能被
        // 另一个游戏实例抢先占用：此时换下一个名字。其他失败再试两次后照常抛出：那个实例可能紧接着又把它的文件改了名，这时名字已经空出来了。
        private static string UseTimestampedPath(string directory, DateTime stamp, Action<string> create)
        {
            string stampText = stamp.ToString("yyyy.MM.dd-HH.mm.ss", CultureInfo.InvariantCulture);
            int taken = 0, failed = 0;
            for (int suffix = 0; ; suffix++)
            {
                string path = Path.Combine(directory, $"{FileName}-{stampText}{(suffix == 0 ? "" : "-" + suffix)}{FileType}");
                if (File.Exists(path)) continue;
                try
                {
                    create(path);
                    return path;
                }
                catch (IOException)
                {
                    // The limits guard against looping forever. 上限用来防止死循环。
                    if (File.Exists(path) ? ++taken >= 100 : ++failed >= 3) throw;
                }
            }
        }

        // Call inside _locker, on any thread: archive the full file and start a new one. Returns the text to report, or null.
        // When that fails, writing goes on in the file that holds the logs so far: the same file if it can't be renamed (e.g.
        // another program holds it), the archive if the new file can't be created.
        // 在 _locker 内调用，任意线程：把写满的文件存档并换新文件。返回要报告的文本，没有则返回 null。
        // 失败时继续写存有已有日志的那个文件：改不了名（如被其他程序占用）时是原文件，新文件建不出来时是那个存档。
        private static string RollLogFile()
        {
            string report = null;
            // Windows can't rename an open file, so close it first. 文件打开时 Windows 不能改名，所以先关闭。
            try { _writer.Dispose(); }
            catch (Exception ex) { report = FirstWriteError(ex); }
            _writer = null;

            string current = _savePath;
            try
            {
                current = ArchiveLogFile(_savePath, DateTime.Now) ?? current;
                // CreateNew: never truncate a file another game instance created meanwhile.
                // CreateNew：绝不清空另一个游戏实例在此期间建出来的文件。
                _writer = OpenWriter(_savePath, FileMode.CreateNew);
                _headerWritten = false;
            }
            catch (Exception ex)
            {
                _rollFailed = true;
                string outcome;
                try
                {
                    _writer = OpenWriter(current, FileMode.Append);
                    _savePath = current;
                    outcome = "本次录制继续写原来的文件。 This recording keeps writing the file it has: " + Path.GetFileName(current) + ". ";
                }
                catch (Exception reopenError)
                {
                    outcome = "本次录制停止写入。 This recording stops, the file it had can't be reopened: " + reopenError.Message + " ";
                }
                report = JoinReports(report, "LogOutput 换新的日志文件失败，" + outcome + ex.Message);
            }

            return report;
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

            string report = null;
            string cleanUpDirectory = null;
            SynchronizationContext mainContext;
            lock (_locker)
            {
                mainContext = _mainContext;

                // Trim color code.
                // 裁剪Color代码。
                message = _regexMessageCut.Replace(message, "");

                string strTime = DateTime.Now.ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                _logBuilder.Append('[').Append(strTime).Append("][");
                if (Thread.CurrentThread.ManagedThreadId == _mainThreadId)
                {
                    // Not readable inside a MonoBehaviour's constructor or field initializer, even on the main thread.
                    // 在 MonoBehaviour 的构造函数或字段初始化器里，即使是主线程也不能读取。
                    try { _logBuilder.Append(Time.frameCount); }
                    catch (UnityException) { _logBuilder.Append('-'); }
                }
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
                        // 锁内 _writer 为空即表示录制已停止，直接跳过写入。
                        // A null _writer here means recording has stopped, so the line is simply skipped.
                        // Position is kept in memory by FileStream (no file system call).
                        // Position 由 FileStream 记在内存里（不查文件系统）。
                        if (_writer != null && !_rollFailed && _writer.BaseStream.Position >= MaxLogFileSize)
                        {
                            report = RollLogFile();
                            if (!_rollFailed) cleanUpDirectory = Path.GetDirectoryName(_savePath);
                        }

                        if (_writer != null)
                        {
                            if (!_headerWritten)
                            {
                                _writer.WriteLine(_header);
                                _writer.WriteLine();
                                _headerWritten = true;
                            }

                            _writer.WriteLine(_logBuilder.ToString());
                            // 重要日志（Warning/Error/Exception/Assert）立即刷盘，保证崩溃时不丢失。
                            // Flush important logs (Warning/Error/Exception/Assert) immediately so they survive a crash.
                            if (type != LogType.Log)
                                _writer.Flush();
                        }
                    }
                    catch (Exception ex)
                    {
                        report = JoinReports(report, FirstWriteError(ex));
                    }

                    _logBuilder.Length = 0;
                }

                if (report != null && mainContext != null) _pendingReport = JoinReports(_pendingReport, report);
            }

            // Deferred like the reports: it may print a warning, and it shouldn't hold up the thread that is logging.
            // 与报告一样推迟执行：它可能打出警告，也不该拖住正在打日志的线程。
            if (cleanUpDirectory != null)
            {
                if (mainContext != null) mainContext.Post(directory => DeleteOldArchives((string)directory), cleanUpDirectory);
                else DeleteOldArchives(cleanUpDirectory);
            }

            if (report == null) return;

            // Outside the lock: the report is itself a [Debugx] log, which comes straight back into this callback.
            // 在锁外报告：这条报告本身也是 [Debugx] 日志，会立刻回到本回调。
            if (mainContext != null) mainContext.Post(ReportPending, null);
            else Report(report); // no context: only the native Console and Player.log get it. 没有上下文：只进原生 Console 与 Player.log。
        }

        // Runs outside Unity's log callback, on the frame after the failure. Finds nothing when RecordOver or Flush already
        // sent the report.
        // 在失败后的下一帧、Unity 日志回调之外执行。RecordOver 或 Flush 已发出报告时，这里什么也取不到。
        private static void ReportPending(object state)
        {
            string report;
            lock (_locker) report = TakePendingReport();
            Report(report);
        }

        // Call inside _locker. Whoever takes the waiting report is the only one to print it.
        // 在 _locker 内调用。等待中的报告被谁取走，就只由谁打印。
        private static string TakePendingReport()
        {
            string report = _pendingReport;
            _pendingReport = null;
            return report;
        }

        private static string JoinReports(string first, string second)
        {
            return first == null ? second : second == null ? first : first + "\n" + second;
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
            string report = null;
            lock (_locker)
            {
                try
                {
                    if (_writer != null) _writer.Flush();
                }
                catch (Exception ex)
                {
                    report = FirstWriteError(ex);
                }

                // The app may be killed before the next frame (see above): don't leave a report waiting for it.
                // 应用可能在下一帧之前就被杀掉（见上）：不让报告继续等下一帧。
                report = JoinReports(TakePendingReport(), report);
            }

            Report(report);
        }

        // Call inside _locker. The text to report for this failure, or null when this recording already reported one: with
        // a full disk every line fails, and a report per line would bury everything else.
        // 在 _locker 内调用。返回本次失败要报告的文本；本次录制已报告过则返回 null：磁盘满时每一行都会失败，每行都报会淹没其他日志。
        private static string FirstWriteError(Exception ex)
        {
            if (_writeFailureReported) return null;
            _writeFailureReported = true;
            return "LogOutput 写入失败，本次录制不再重复提示。 Writing the log file failed (reported once per recording). " + ex.Message;
        }

        // Call outside Unity's log callback when possible, see _pendingReport. 尽量在 Unity 日志回调之外调用，见 _pendingReport。
        private static void Report(string report)
        {
            if (report != null) UnityEngine.Debug.LogError("[Debugx] " + report);
        }
    }
}

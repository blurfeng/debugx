using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Reads script-compile messages from Unity's internal editor console store (<c>UnityEditor.LogEntries</c>) via
    /// reflection. This is the authoritative source of compile warnings/errors for the Debugx Console: it matches the
    /// native console exactly and survives domain reloads (unlike our in-memory buffer), so callers re-read on every
    /// window enable. Note some compile errors ALSO arrive on <c>Application.logMessageReceived(Threaded)</c> (the live
    /// channel); those live copies are NOT dropped — the Console keeps them and reconciles duplicates against this
    /// authoritative set on the main thread (see DebugxConsoleWindow.CompileMirror), matching a live copy to its
    /// authoritative entry via <see cref="LooksLikeCompileMessage"/> + message text. Historical messages (logged before
    /// the window opened, or already present after a reload) are re-sourced here. It also reads the native-only engine
    /// messages (e.g. a graphics-thread assert) that never reach the live channel at all, see <see cref="ReadNativeEntries"/>.
    ///
    /// All reflection is resolved once and guarded: if any internal member is missing (the API changed across Unity
    /// versions), the mirror disables itself and returns an empty list rather than throwing. Must be used on the main
    /// thread (it touches editor state).
    ///
    /// 通过反射从 Unity 内部编辑器控制台存储（<c>UnityEditor.LogEntries</c>）读取脚本编译消息。这是 Debugx Console 编译
    /// 警告/错误的权威来源：与原生控制台完全一致、且能跨域重载存活（不同于我们的内存缓冲），故调用方每次窗口启用时重读。
    /// 注意部分编译错误也会经 <c>Application.logMessageReceived(Threaded)</c>（live 通道）到达；这些 live 副本不再被丢弃——
    /// Console 保留它们，并在主线程按此权威集对账去重（见 DebugxConsoleWindow.CompileMirror），用 <see cref="LooksLikeCompileMessage"/>
    /// + 消息文本把 live 副本匹配到其权威条目。历史消息（窗口打开前打印的、或重载后已存在的）在此重新拉取。它也读取根本不经
    /// live 通道的纯原生引擎消息（如图形线程的断言），见 <see cref="ReadNativeEntries"/>。
    /// 所有反射一次解析并加保护：任一内部成员缺失（跨 Unity 版本 API 变化）时，镜像自禁用、返回空列表而非抛异常。
    /// 必须在主线程使用（会触碰编辑器状态）。
    /// </summary>
    internal static class EditorLogEntriesMirror
    {
        // Bit values of the internal UnityEditor.ConsoleWindow.Mode flags. Stable across 2019–2022. We mirror ONLY
        // script-compile messages: they are the case that matters, they survive domain reloads in LogEntries, and they
        // have a stable, recognisable text format so a live copy (some compile errors DO arrive on the live channel) can
        // be reconciled against this authoritative set. Asset-import messages are left to the live channel.
        // 内部 UnityEditor.ConsoleWindow.Mode 标志的位值。2019–2022 稳定。我们只镜像 脚本编译 消息：它是关键场景、在 LogEntries
        // 里跨域重载存活、且文本格式稳定可识别，便于把 live 副本（部分编译错误确实会经 live 通道到达）与此权威集对账。资源导入消息交给 live 通道。
        private const int ModeScriptCompileError = 1 << 11;
        private const int ModeScriptCompileWarning = 1 << 12;
        private const int CompileMask = ModeScriptCompileError | ModeScriptCompileWarning;

        // Further Mode bits for the native-only mirror (ReadNativeEntries). Rows carrying a scripting bit were logged
        // through managed code and always reach Application.logMessageReceived, so they are skipped there — except right
        // after a domain reload, when the Console was not subscribed yet (see its includeScripting).
        // 供“纯原生”镜像（ReadNativeEntries）使用的其余 Mode 位。带脚本位的行经托管代码打出，必然到达 Application.logMessageReceived，故在那里跳过——
        // 域重载刚结束时除外，那时 Console 还没有订阅（见其 includeScripting 参数）。
        private const int ModeError = 1 << 0;
        private const int ModeAssert = 1 << 1;
        private const int ModeFatal = 1 << 4;
        private const int ModeAssetImportError = 1 << 6;
        private const int ModeAssetImportWarning = 1 << 7;
        private const int ModeGraphCompileError = 1 << 20;
        private const int ModeVisualScriptingError = 1 << 22;
        private const int NativeErrorMask =
            ModeError | ModeFatal | ModeAssetImportError | ModeGraphCompileError | ModeVisualScriptingError;
        private const int ModeScriptingError = 1 << 8;
        private const int ModeScriptingWarning = 1 << 9;
        private const int ModeScriptingLog = 1 << 10;
        private const int ModeScriptingException = 1 << 17;
        private const int ModeScriptingAssertion = 1 << 21;
        private const int ScriptingMask =
            ModeScriptingError | ModeScriptingWarning | ModeScriptingLog | ModeScriptingException | ModeScriptingAssertion;

        // LogMessageFlags.kDontExtractStacktrace and kStacktraceIsPostprocessed. The latter is on every exception logged in the
        // editor; without a scripting bit, the same bit is ModeVisualScriptingError.
        // LogMessageFlags.kDontExtractStacktrace 与 kStacktraceIsPostprocessed。编辑器里的每条异常都带有后者；没有脚本位时，
        // 同一位表示 ModeVisualScriptingError。
        private const int ModeDontExtractStack = 1 << 18;
        private const int ModeStackProcessed = 1 << 22;

        // Matches Unity's C# compile message format: "...(line,col): error CS0103: ..." / "...: warning CS0414: ...".
        // Used by LooksLikeCompileMessage to spot a live-channel copy of a compile message so it can be reconciled
        // against the authoritative mirror set (absorbed into the single Compile entry) instead of showing twice.
        // 匹配 Unity 的 C# 编译消息格式："...(行,列): error CS0103: ..." / "...: warning CS0414: ..."。
        // 供 LooksLikeCompileMessage 识别 live 通道的编译消息副本，以便与权威镜像集对账（吸收进唯一的 Compile 条目）而非重复显示。
        private static readonly Regex _compileMsgRegex = new Regex(
            @"\(\d+,\d+\):\s*(error|warning)\s+\w+:", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>One mirrored script-compile entry. 一条镜像来的脚本编译条目。</summary>
        internal struct Entry
        {
            public LogType Type;
            public string Message;
            public string File;
            public int Line;
            public int Mode;
            public string Stack; // native mirror only; null for compile entries. 仅原生镜像使用；编译条目为 null。
            public bool FromPlayer; // native mirror only. A player's log that never reached the log callback. 仅原生镜像使用。没有经过日志回调的玩家程序日志。
            public long ContextId; // native mirror only. The object's id, 0 for none. 仅原生镜像使用。物体的 ID，没有时为 0。

            /// <summary>Stable identity used to de-dup across repeated scans. 用于多次扫描去重的稳定标识。</summary>
            public string Key => Mode + "|" + File + "|" + Line + "|" + Message;
        }

        private static bool _resolved;
        private static bool _available;

        private static MethodInfo _start;     // int StartGettingEntries()  (returns the row count)
        private static MethodInfo _end;       // void EndGettingEntries()
        private static MethodInfo _getEntry;  // bool GetEntryInternal(int, LogEntry)
        // void GetLinesAndModeFromEntryInternal(int row, int numberOfLines, ref int mode, ref string text) (optional), bound
        // as a typed delegate: through MethodInfo.Invoke the per-row boxing costs about as much as it saves.
        // （可选）绑成强类型委托：经 MethodInfo.Invoke 调用时，每行的装箱开销与它省下的差不多。
        private delegate void LinesAndModeFn(int row, int numberOfLines, ref int mode, ref string text);
        private static LinesAndModeFn _linesAndMode;
        private static Type _logEntryType;    // UnityEditor.LogEntry
        private static FieldInfo _fMessage;   // string message / condition
        private static FieldInfo _fFile;      // string file
        private static FieldInfo _fLine;      // int line
        private static FieldInfo _fMode;      // int mode
        private static FieldInfo _fCallstackStart;     // int callstackTextStartUTF16 (where the stack begins in message; optional)
        private static FieldInfo _fContextId;          // int instanceID, or EntityId entityId from 6000.4 on (the log's object; optional)
        private static MethodInfo _getCountsByType;    // void GetCountsByType(ref int, ref int, ref int) (optional)
        private static PropertyInfo _consoleFlags;     // int consoleFlags (native Console filter toggles; optional)
        private static MethodInfo _getFilteringText;   // string GetFilteringText() (native Console search; optional)
        private static MethodInfo _setFilteringText;   // void SetFilteringText(string) (optional)

        // ConsoleWindow.ConsoleFlags LogLevelLog | LogLevelWarning | LogLevelError: the native Console only lists those rows
        // when set; CollapseEntries merges identical rows into one.
        // ConsoleWindow.ConsoleFlags 的 LogLevelLog | LogLevelWarning | LogLevelError：原生 Console 仅在置位时才列出这些行；
        // CollapseEntries 会把相同的行合并为一行。
        private const int ShowAllLevels = (1 << 7) | (1 << 8) | (1 << 9);
        private const int CollapseFlag = 1 << 0;

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                Assembly editorAsm = typeof(UnityEditor.Editor).Assembly;
                Type logEntries = editorAsm.GetType("UnityEditor.LogEntries");
                _logEntryType = editorAsm.GetType("UnityEditor.LogEntry");
                if (logEntries == null || _logEntryType == null) return;

                const BindingFlags SFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                const BindingFlags IFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

                _start = logEntries.GetMethod("StartGettingEntries", SFlags, null, Type.EmptyTypes, null);
                _end = logEntries.GetMethod("EndGettingEntries", SFlags, null, Type.EmptyTypes, null);
                _getEntry = logEntries.GetMethod("GetEntryInternal", SFlags, null,
                    new[] { typeof(int), _logEntryType }, null);
                MethodInfo linesAndMode = logEntries.GetMethod("GetLinesAndModeFromEntryInternal", SFlags, null,
                    new[] { typeof(int), typeof(int), typeof(int).MakeByRefType(), typeof(string).MakeByRefType() }, null);
                if (linesAndMode != null)
                    _linesAndMode = (LinesAndModeFn)Delegate.CreateDelegate(typeof(LinesAndModeFn), linesAndMode, false);

                _fMessage = _logEntryType.GetField("message", IFlags) ?? _logEntryType.GetField("condition", IFlags);
                _fFile = _logEntryType.GetField("file", IFlags);
                _fLine = _logEntryType.GetField("line", IFlags);
                _fMode = _logEntryType.GetField("mode", IFlags);
                _fCallstackStart = _logEntryType.GetField("callstackTextStartUTF16", IFlags);
#if UNITY_6000_4_OR_NEWER
                _fContextId = _logEntryType.GetField("entityId", IFlags);
                if (_fContextId?.FieldType != typeof(EntityId)) _fContextId = null;
#else
                _fContextId = _logEntryType.GetField("instanceID", IFlags);
                if (_fContextId?.FieldType != typeof(int)) _fContextId = null;
#endif
                _getCountsByType = logEntries.GetMethod("GetCountsByType", SFlags, null,
                    new[] { typeof(int).MakeByRefType(), typeof(int).MakeByRefType(), typeof(int).MakeByRefType() }, null);

                _consoleFlags = logEntries.GetProperty("consoleFlags", SFlags);
                _getFilteringText = logEntries.GetMethod("GetFilteringText", SFlags, null, Type.EmptyTypes, null);
                _setFilteringText = logEntries.GetMethod("SetFilteringText", SFlags, null, new[] { typeof(string) }, null);

                _available = _start != null && _start.ReturnType == typeof(int) && _end != null && _getEntry != null &&
                             _fMessage != null && _fMode != null;
            }
            catch (Exception ex)
            {
                _available = false;
                Debug.LogWarning("[Debugx] Console compile-log mirror disabled (reflection resolve failed): " + ex.Message);
            }
        }

        /// <summary>Resolve (once) and report whether the reflection into UnityEditor.LogEntries succeeded. Main thread only. 解析（一次）并返回反射进 UnityEditor.LogEntries 是否成功。仅主线程。</summary>
        internal static bool EnsureAvailable()
        {
            Resolve();
            return _available;
        }

        /// <summary>
        /// Make the editor take in the logs of connected players. Unity only starts that when its own Console window opens, so
        /// with the Debugx Console alone they would show nowhere. Whether they are received is still up to the user's "Player
        /// Logging" setting there. Main thread only.
        /// 让编辑器接收已连接玩家程序的日志。Unity 要等自己的 Console 窗口打开过才开始接收，只用 Debugx Console 时哪里都看不到它们。
        /// 是否接收仍由用户在原生 Console 里的 “Player Logging” 设置决定。仅主线程。
        /// </summary>
        internal static void StartPlayerLogReceiver()
        {
            try
            {
                Type receiver = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayerConnectionLogReceiver");
                if (receiver == null) return;
                typeof(UnityEditor.ScriptableSingleton<>).MakeGenericType(receiver)
                    .GetProperty("instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Debugx] Console can't receive the logs of connected players until the native Console window is opened: " + ex.Message);
            }
        }

        /// <summary>
        /// Whether a log condition looks like a Unity C# compile message. Used by the Console's reconciliation to spot a
        /// live-channel copy of a compile message and absorb it into the authoritative mirror set. Thread-safe (pure).
        /// 某条日志文本是否像 Unity C# 编译消息。供 Console 对账识别 live 通道的编译消息副本并吸收进权威镜像集。线程安全（纯函数）。
        /// </summary>
        internal static bool LooksLikeCompileMessage(string condition)
            => !string.IsNullOrEmpty(condition) && _compileMsgRegex.IsMatch(condition);

        /// <summary>
        /// Read all current script-compile entries from the editor console. Returns an empty list when the internal API
        /// is unavailable. Main thread only.
        /// 从编辑器控制台读取当前全部 脚本编译 条目。内部 API 不可用时返回空列表。仅主线程。
        /// </summary>
        internal static List<Entry> ReadCompileEntries()
        {
            var result = new List<Entry>();
            ReadAllRows((count, row) =>
            {
                for (int i = 0; i < count; i++)
                {
                    int mode = ModeAt(i, row);
                    if ((mode & CompileMask) == 0) continue;

                    object logEntry = row(i);
                    result.Add(new Entry
                    {
                        Mode = mode,
                        Message = _fMessage.GetValue(logEntry) as string ?? string.Empty,
                        File = _fFile != null ? _fFile.GetValue(logEntry) as string : null,
                        Line = _fLine != null ? Convert.ToInt32(_fLine.GetValue(logEntry)) : 0,
                        Type = (mode & ModeScriptCompileError) != 0 ? LogType.Error : LogType.Warning,
                    });
                }
            });
            return result;
        }

        /// <summary>
        /// Total entry count of the editor console (errors + warnings + logs), ignoring its search text; a cheap change probe.
        /// -1 when unavailable, or while the native Console collapses rows (its counts then miss a repeated message, so the
        /// caller should scan anyway). Main thread only.
        /// 编辑器控制台的条目总数（错误 + 警告 + 日志），不受其搜索词影响；用作廉价的变化探测。不可用时，或原生 Console 开着折叠时
        /// （此时计数是折叠后的行数，漏掉重复的消息，调用方应照常扫描）返回 -1。仅主线程。
        /// </summary>
        internal static int GetTotalCount()
        {
            Resolve();
            if (!_available || _getCountsByType == null) return -1;
            try
            {
                if (_consoleFlags != null && (Convert.ToInt32(_consoleFlags.GetValue(null)) & CollapseFlag) != 0) return -1;

                var counts = new object[] { 0, 0, 0 };
                _getCountsByType.Invoke(null, counts);
                return (int)counts[0] + (int)counts[1] + (int)counts[2];
            }
            catch { return -1; }
        }

        /// <summary>
        /// Read the native-only entries appended since a cursor: engine messages (e.g. a graphics-thread assert) that Unity
        /// writes only into the editor console and never raises on <c>Application.logMessageReceived(Threaded)</c>.
        /// Scripting and compile rows are skipped (they reach the Console another way), except the logs a connected player
        /// sent in batches, which only exist here. <paramref name="rowsSeen"/> +
        /// <paramref name="anchor"/> (the last row read that is not a compile message, see ResumeIndex) form the cursor and
        /// are advanced to the end; rows deleted before the anchor are tolerated, while a store cleared since restarts from
        /// row 0. With <paramref name="collect"/>
        /// false only the cursor moves. With <paramref name="includeScripting"/> script rows are returned too (only compile
        /// rows are skipped): for the first scan after a domain reload, whose script rows never reached the Console's log
        /// callback. Returns null when the internal API is unavailable. Main thread only.
        /// 读取自游标以来新增的“纯原生”条目：Unity 只写进编辑器控制台、从不经 <c>Application.logMessageReceived(Threaded)</c>
        /// 发出的引擎消息（如图形线程的断言）。脚本与编译行被跳过（它们另有途径到达 Console），已连接的玩家程序成批发来的日志除外，它们只存在于此。
        /// <paramref name="rowsSeen"/> +
        /// <paramref name="anchor"/>（最后读到的非编译行的消息，见 ResumeIndex）构成游标，并前移到末尾；锚点之前有行被删掉时可以接着读，
        /// 其后原生存储被清空过则从第 0 行重来。
        /// <paramref name="collect"/> 为 false 时只移动游标。<paramref name="includeScripting"/> 为 true 时脚本行也返回（只跳过编译行）：
        /// 用于域重载后的第一次扫描，那段时间的脚本行没有到达 Console 的日志回调。内部 API 不可用时返回 null。仅主线程。
        /// <paramref name="cursorLost"/>: the anchor was not found, so the store was cleared (or the anchor row deleted)
        /// since the last read. Script rows are then read only if the store also shrank: if it didn't, only the anchor row
        /// went, and every row would be read again from row 0, each script row a duplicate of a log already captured.
        /// <paramref name="cursorLost"/>：找不到锚点，即上次读取后原生存储被清空过（或锚点那行被删）。此时只有存储也变小了才读脚本行：
        /// 没变小说明只是锚点那行没了，从第 0 行重读会把已采集过的每条脚本日志再灌一遍。
        /// </summary>
        internal static List<Entry> ReadNativeEntries(ref int rowsSeen, ref string anchor, bool collect,
            out bool cursorLost, bool includeScripting = false)
        {
            var result = new List<Entry>();
            int seen = rowsSeen;
            string anc = anchor;
            bool lost = false;
            bool ok = ReadAllRows((count, row) =>
            {
                int resumed = ResumeIndex(count, row, seen, anc);
                lost = seen > 0 && resumed == 0;
                bool loggedRows = !lost || count < seen;
                int skipMask = includeScripting && loggedRows ? CompileMask : ScriptingMask | CompileMask;
                seen = resumed;

                for (int i = seen; collect && i < count; i++)
                {
                    int mode = ModeAt(i, row);
                    bool fromPlayer = IsPlayerBatchMode(mode) && ConsoleTextUtil.DevicePrefixLength(MessageOf(row(i))) > 0;
                    if (mode == 0 || (fromPlayer ? !loggedRows : (mode & skipMask) != 0)) continue;

                    object logEntry = row(i);
                    (string message, string stack) = SplitMessage(logEntry);
                    result.Add(new Entry
                    {
                        Mode = mode,
                        Message = message,
                        Stack = stack.Length == 0 ? null : stack,
                        ContextId = ContextIdOf(logEntry),
                        FromPlayer = fromPlayer,
                        File = _fFile != null ? _fFile.GetValue(logEntry) as string : null,
                        Line = _fLine != null ? Convert.ToInt32(_fLine.GetValue(logEntry)) : 0,
                        Type = NativeTypeOf(mode),
                    });
                }

                // New cursor: just past the last row that is not a compile message. Unity replaces compile messages in place
                // on every compile (Debug.RemoveLogEntriesByIdentifier); as the anchor they would vanish and restart the read.
                // 新游标：最后一条非编译行之后。Unity 每次编译都会原地替换编译消息（Debug.RemoveLogEntriesByIdentifier）；
                // 若用它们作锚点，锚点会消失，导致从头重读。
                seen = 0;
                anc = null;
                for (int i = count - 1; i >= 0; i--)
                {
                    if ((ModeAt(i, row) & CompileMask) != 0) continue;
                    seen = i + 1;
                    anc = MessageOf(row(i));
                    break;
                }
            });
            cursorLost = lost;
            if (!ok) return null;

            rowsSeen = seen;
            anchor = anc;
            return result;
        }

        // Rows searched back for a moved anchor; past this the read starts over, as before. 为找回移动过的锚点往前查找的行数上限；
        // 超过则像以前一样从头读。
        private const int AnchorSearchLimit = 2000;

        // Where to resume reading: just past the anchor. It is looked for at its old index first, then further back, since rows
        // deleted before it (compile messages replaced in place) move it back; not found means the store was cleared since,
        // so the read starts over from row 0.
        // shortcut: a copy of the anchor message at or before its old index (a clear followed by the same message, or a spammed
        // message) is taken for the anchor and the native rows before it are skipped; an exact row id would avoid that, but
        // LogEntries exposes none.
        // 从哪里继续读：锚点之后。先在它原来的行号找，再往前找，因为它之前被删掉的行（被原地替换的编译消息）会让它前移；找不到说明
        // 其后原生存储被清空过，从第 0 行重读。
        // 捷径：若锚点原位置或其之前出现了同样的消息（清空后又打了同一条，或刷屏消息），会被当成锚点，并跳过它之前的原生行；
        // 原生若提供精确的行 id 可避免，但 LogEntries 没有。
        private static int ResumeIndex(int count, Func<int, object> row, int seen, string anchor)
        {
            if (seen <= 0) return 0;
            string target = anchor ?? string.Empty;
            int from = Math.Min(seen, count) - 1;
            for (int i = from; i >= 0 && i > from - AnchorSearchLimit; i--)
                if (MessageOf(row(i)) == target) return i + 1;
            return 0;
        }

        private static string MessageOf(object logEntry) => _fMessage.GetValue(logEntry) as string ?? string.Empty;

        // The stored message is condition + stack; split where Unity says the stack starts.
        // 存储的消息是 condition + 堆栈；按 Unity 给出的堆栈起点切开。
        private static (string Message, string Stack) SplitMessage(object logEntry)
        {
            string msg = MessageOf(logEntry);
            int split = _fCallstackStart != null ? Convert.ToInt32(_fCallstackStart.GetValue(logEntry)) : -1;
            // Unity leaves the device prefix out of the count there. 那种行 Unity 给出的起点没有算上设备前缀。
            if (split > 0 && IsPlayerBatchMode(Convert.ToInt32(_fMode.GetValue(logEntry)))) split += ConsoleTextUtil.DevicePrefixLength(msg);
            bool hasSplit = split > 0 && split < msg.Length;
            return (TrimLineEnd(hasSplit ? msg.Substring(0, split) : msg), hasSplit ? msg.Substring(split).Trim() : string.Empty);
        }

        // The mode of a row Unity 6's editor wrote for a player that sends its logs in batches
        // (PlayerConnectionLogReceiver.LogMessageMultiple); these never reach Application.logMessageReceived. The editor's own
        // rows have at most one of the two stack bits. Unity documents none of this, so ReadNativeEntries also asks for the device prefix.
        // Unity 6 的编辑器为成批发送日志的玩家程序写入的行（PlayerConnectionLogReceiver.LogMessageMultiple）的 mode，这些行从不到达
        // Application.logMessageReceived。编辑器自己的行至多带两个堆栈位之一。这些都没有文档，故 ReadNativeEntries 还要求有设备前缀。
        private static bool IsPlayerBatchMode(int mode)
        {
            const int both = ModeDontExtractStack | ModeStackProcessed;
            return (mode & both) == both && (mode & ScriptingMask) != 0;
        }

        private static string TrimLineEnd(string s) => s.TrimEnd('\r', '\n');

        // Same value as DebugxLogEntry.ContextId. 与 DebugxLogEntry.ContextId 同值。
        private static long ContextIdOf(object logEntry)
        {
            if (_fContextId == null) return 0;
#if UNITY_6000_4_OR_NEWER
            return (long)EntityId.ToULong((EntityId)_fContextId.GetValue(logEntry));
#else
            return (int)_fContextId.GetValue(logEntry);
#endif
        }

        // shortcut: the search below gives up after this long: past 50,000 rows or more, or about 5,000 when they all repeat the log
        // asked for. An index of the store kept up to date would reach further, at a cost for every log.
        // 捷径：下面的查找超过这个时间就放弃：至少能往回找 5 万行；若全是所查日志的重复，约 5 千行。为存储维护一份索引可以找得更远，
        // 但每条日志都要付出开销。
        private const double ContextSearchSeconds = 0.1;

        /// <summary>
        /// Look up the objects of logs captured from the log callback, which doesn't pass them on. Logs with the same type, text
        /// and stack are told apart by their order from the newest, so <paramref name="newestFirst"/> must hold every such log
        /// captured since the oldest one asked for. Main thread only.
        /// 查找经日志回调采集的日志所带的物体（回调不传物体）。级别、文字、堆栈都相同的日志按“从新到旧第几条”区分，故
        /// <paramref name="newestFirst"/> 必须包含自所查的最旧一条以来采集到的每一条这样的日志。仅主线程。
        /// </summary>
        /// <returns>Object id (0 for none) by <see cref="DebugxLogEntry.SequenceId"/>; logs that were not found are left out.
        /// 以 <see cref="DebugxLogEntry.SequenceId"/> 为键的物体 ID（没有物体时为 0）；没找到的日志不在其中。</returns>
        internal static Dictionary<long, long> ReadContextIds(IEnumerable<DebugxLogEntry> newestFirst)
        {
            var ids = new Dictionary<long, long>();
            Resolve();
            if (_fContextId == null) return ids;

            // One log repeated thousands of times is common, so a repeat reuses the group of the one before it: hashing its text and
            // stack again would take longer than reading the row. 同一条日志重复几千次很常见，故与前一条相同时沿用它的分组：重新计算
            // 文字与堆栈的哈希比读取这一行还慢。
            var wanted = new Dictionary<(LogType, string, string), Queue<long>>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string firstLine = null; // the one all of them share, if any. 它们共同的第一行（若有）。
            DebugxLogEntry last = null;
            Queue<long> group = null;
            int left = 0;
            foreach (DebugxLogEntry e in newestFirst)
            {
                if (watch.Elapsed.TotalSeconds > ContextSearchSeconds) return ids;
                if (last == null || e.LogType != last.LogType || e.RichText != last.RichText || e.StackTrace != last.StackTrace)
                {
                    var key = (e.LogType, TrimLineEnd(e.RichText ?? string.Empty), (e.StackTrace ?? string.Empty).Trim());
                    if (!wanted.TryGetValue(key, out group)) wanted[key] = group = new Queue<long>();
                    string line = FirstLine(e.RichText);
                    firstLine = last == null || line == firstLine ? line : null;
                }
                group.Enqueue(e.SequenceId);
                last = e;
                left++;
            }
            if (left == 0) return ids;

            ReadAllRows((count, row) =>
            {
                string lastMessage = null;
                int lastMode = 0;
                for (int i = count - 1; i >= 0 && ids.Count < left; i--)
                {
                    if (watch.Elapsed.TotalSeconds > ContextSearchSeconds) return;
                    if (firstLine != null && _linesAndMode != null)
                    {
                        // Only the first line is copied, about five times cheaper than the whole row. It starts with the time while
                        // the native Console shows timestamps. 只复制第一行，开销约为整行的五分之一。原生 Console 显示时间戳时，它以时间开头。
                        int mode = 0;
                        string line = null;
                        _linesAndMode(i, 1, ref mode, ref line);
                        if (line == null || !line.EndsWith(firstLine, StringComparison.Ordinal)) continue;
                    }

                    object logEntry = row(i);
                    string message = MessageOf(logEntry);
                    int rowMode = Convert.ToInt32(_fMode.GetValue(logEntry));
                    if (rowMode != lastMode || message != lastMessage)
                    {
                        (string text, string stack) = SplitMessage(logEntry);
                        wanted.TryGetValue((NativeTypeOf(rowMode), text, stack), out group);
                        lastMode = rowMode;
                        lastMessage = message;
                    }
                    if (group != null && group.Count > 0) ids[group.Dequeue()] = ContextIdOf(logEntry);
                }
            });
            return ids;
        }

        private static string FirstLine(string s)
        {
            int nl = s == null ? -1 : s.IndexOf('\n');
            return nl >= 0 ? s.Substring(0, nl) : s ?? string.Empty;
        }

        // Mode of row i, for read callbacks of ReadAllRows. GetLinesAndModeFromEntryInternal copies only the row's first
        // line, not its whole message and stack, so the rows a scan skips (most of them) cost about a fifth. Without it,
        // the whole row is read, as before. numberOfLines must be at least 1: with 0, Unity leaves mode at 0.
        // 第 i 行的 mode，供 ReadAllRows 的读取回调使用。GetLinesAndModeFromEntryInternal 只复制该行的第一行文字，不复制整段消息与
        // 堆栈，故扫描跳过的行（绝大多数）开销约降到五分之一。没有该方法时照旧读取整行。numberOfLines 至少为 1：传 0 时 Unity 不填 mode。
        private static int ModeAt(int i, Func<int, object> row)
        {
            if (_linesAndMode == null) return Convert.ToInt32(_fMode.GetValue(row(i)));
            int mode = 0;
            string text = null;
            _linesAndMode(i, 1, ref mode, ref text);
            return mode;
        }

        // Same severity mapping as the native Console's row icon. 与原生 Console 行图标相同的严重级别映射。
        private static LogType NativeTypeOf(int mode)
        {
            if ((mode & ScriptingMask) != 0) mode &= ~ModeStackProcessed; // not a visual scripting error there. 在脚本行上不表示可视化脚本错误。
            if ((mode & ModeScriptingException) != 0) return LogType.Exception;
            if ((mode & (ModeAssert | ModeScriptingAssertion)) != 0) return LogType.Assert;
            if ((mode & (NativeErrorMask | ModeScriptingError)) != 0) return LogType.Error;
            if ((mode & (ModeAssetImportWarning | ModeScriptingWarning)) != 0) return LogType.Warning;
            return LogType.Log;
        }

        // Run read(rowCount, row) over the editor console's rows with its own filters lifted (every level shown, collapse
        // off, no search text), so row indices cover every entry in arrival order; the filters are restored afterwards
        // and Start/EndGettingEntries stay balanced even on error. row(i) loads row i into one shared LogEntry and
        // returns it. Returns false when the internal API is unavailable or the read failed.
        // 在解除原生控制台自身过滤（显示全部级别、关闭折叠、无搜索文字）的情况下对其各行执行 read(行数, row)，使行号覆盖按到达
        // 顺序的全部条目；之后恢复过滤，且即使出错也保证 Start/EndGettingEntries 配平。row(i) 把第 i 行读进同一个共享 LogEntry
        // 并返回它。内部 API 不可用或读取失败时返回 false。
        private static bool ReadAllRows(Action<int, Func<int, object>> read)
        {
            Resolve();
            if (!_available) return false;

            bool started = false;
            int? savedFlags = null;
            string savedFilter = null;
            try
            {
                object logEntry = Activator.CreateInstance(_logEntryType, nonPublic: true);

                // StartGettingEntries returns the native Console's FILTERED rows: its level toggles, collapse and search
                // text (all persist while that window is closed) would hide or merge rows. Unfilter for the read; restored below.
                // StartGettingEntries 返回原生 Console 过滤后的行：它的级别开关、折叠与搜索文字（原生窗口关着也持续生效）
                // 会隐藏或合并行。读取时去掉过滤，下方 finally 中恢复。
                if (_consoleFlags != null)
                {
                    int flags = Convert.ToInt32(_consoleFlags.GetValue(null));
                    int wanted = (flags | ShowAllLevels) & ~CollapseFlag;
                    if (wanted != flags)
                    {
                        savedFlags = flags;
                        _consoleFlags.SetValue(null, wanted);
                    }
                }
                if (_getFilteringText != null && _setFilteringText != null)
                {
                    string filter = _getFilteringText.Invoke(null, null) as string;
                    if (!string.IsNullOrEmpty(filter))
                    {
                        savedFilter = filter;
                        _setFilteringText.Invoke(null, new object[] { string.Empty });
                    }
                }

                int count = (int)_start.Invoke(null, null);
                started = true;

                var args = new object[2];
                int loaded = -1; // row already in logEntry: ModeAt's fallback and the caller read the same row. 已读进 logEntry 的行。
                read(count, i =>
                {
                    if (i == loaded) return logEntry;
                    args[0] = i;
                    args[1] = logEntry;
                    _getEntry.Invoke(null, args);
                    loaded = i;
                    return logEntry;
                });
                return true;
            }
            catch (Exception ex)
            {
                _available = false;
                Debug.LogWarning("[Debugx] Console log mirror disabled (read failed): " + ex.Message);
                return false;
            }
            finally
            {
                if (started)
                {
                    try { _end.Invoke(null, null); }
                    catch { /* best-effort unlock. 尽力解锁。 */ }
                }

                // Restore the native Console's own filter. 恢复原生 Console 自己的过滤。
                try
                {
                    if (savedFlags.HasValue) _consoleFlags.SetValue(null, savedFlags.Value);
                    if (savedFilter != null) _setFilteringText.Invoke(null, new object[] { savedFilter });
                }
                catch { /* best-effort restore. 尽力恢复。 */ }
            }
        }
    }
}

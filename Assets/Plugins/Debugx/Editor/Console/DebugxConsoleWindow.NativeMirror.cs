using System;
using System.Collections.Generic;
using UnityEditor;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — native-only log mirroring. Some engine messages (e.g. "d3d12: failed to wait for fence", an assert
    /// raised on the graphics thread) are written only into the editor console (<c>UnityEditor.LogEntries</c>) and are
    /// never raised on <c>Application.logMessageReceived(Threaded)</c>, so the live channel cannot see them. This half polls
    /// LogEntries' total count and, when it changes, reads the rows appended since its cursor
    /// (<see cref="EditorLogEntriesMirror.ReadNativeEntries"/>) and injects those the live channel did not deliver as
    /// Uncategorized entries. Many native messages (e.g. "Can't add component") DO reach the live channel, so a row counts as
    /// delivered when a recent live entry not printed by Debugx has the same text and is not yet paired with another row. The cursor
    /// survives domain reloads (SessionState), so no row is mirrored twice; rows logged while the window was closed or during
    /// a reload are picked up by the next scan. Script rows logged during a domain reload, before OnEnable subscribes again
    /// (e.g. by [InitializeOnLoad] code), are read too, by the first scan after the reload; those logged as Play Mode ends, before
    /// OnPlayModeChanged subscribes again, by the scan it makes. So are the logs a connected player sent in batches (Unity 6), always.
    /// Debugx Console —— 纯原生日志镜像。部分引擎消息（如图形线程报出的断言 "d3d12: failed to wait for fence"）只写进编辑器控制台
    /// （<c>UnityEditor.LogEntries</c>），从不经 <c>Application.logMessageReceived(Threaded)</c> 发出，live 通道看不到它们。这半边轮询
    /// LogEntries 的总条数，变化时读取游标之后新增的行（<see cref="EditorLogEntriesMirror.ReadNativeEntries"/>），把 live 通道没送来的
    /// 注入为“未分类”条目。许多原生消息（如 "Can't add component"）确实会经 live 通道到达，故某行若有一条最近的、文本相同且尚未与
    /// 其它行配对的 live 非 Debugx 条目，即视为已送达。游标跨域重载存活（SessionState），任何一行都不会被镜像两次；窗口关着或域重载期间
    /// 打出的行由下一次扫描补上。域重载期间、OnEnable 重新订阅之前由脚本打出的行（如 [InitializeOnLoad] 代码里的）也会读取，由重载后的第一次扫描补上；
    /// 退出 Play 时、OnPlayModeChanged 重新订阅之前打出的，由它做的那次扫描补上。
    /// 已连接的玩家程序成批发来的日志（Unity 6）则始终读取。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private const string NativeCursorRowsKey = "DebugxConsole.NativeMirror.Rows";
        private const string NativeCursorAnchorKey = "DebugxConsole.NativeMirror.Anchor";
        // Set when the window is disabled for a domain reload; cleared again in OnDestroy when it is being closed instead.
        // 窗口因域重载被停用时置位；若其实是在关窗，则在 OnDestroy 中清除。
        private const string NativeReloadPendingKey = "DebugxConsole.NativeMirror.ReloadPending";
        private const double NativePollSeconds = 0.5;
        // A scan waits at least this many times its own duration before the next, keeping the mirror near 5% of the main
        // thread. Scans are slow while the native Console collapses or searches: each read lifts that filter, and Unity
        // refilters its whole store (about 40 ms per 100,000 rows).
        // 两次扫描至少间隔上一次扫描耗时的这么多倍，使镜像约占主线程的 5%。原生 Console 开着折叠或搜索时扫描很慢：每次读取都要解除
        // 该过滤，Unity 会把整个存储重新过滤一遍（每 10 万行约 40 ms）。
        private const double NativePollPerScanTime = 20;

        // True until the first scan after a domain reload or Play Mode, which reads script rows too (see ScanNativeRows).
        // 在域重载或退出 Play 后的第一次扫描之前为 true，那次扫描连脚本行也读取（见 ScanNativeRows）。
        private bool _nativeScanScriptRows;

        // Cursor into LogEntries: rows already handled + message of the last one (detects a native clear).
        // LogEntries 中的游标：已处理的行数 + 最后一行的消息（用于察觉原生清空）。
        private int _nativeRowsSeen;
        private string _nativeAnchor;
        private int _nativeLastTotal = -1;
        private double _nextNativePoll;

        // Live entries newer than the floor may still be the live copy of a row not scanned yet. The floor lags two scans
        // behind, since a row can land in LogEntries a little after its live copy.
        // 比下限新的 live 条目仍可能是某个尚未扫描的行的 live 副本。下限滞后两次扫描，因为行可能比其 live 副本稍晚落进 LogEntries。
        private long _nativeMatchFloorSeq;
        private long _nativeLastScanSeq;

        // Live entries already paired with a row, and the entries this mirror injected: never matched again.
        // 已与某行配对的 live 条目，以及本镜像自己注入的条目：不再参与匹配。
        private readonly HashSet<long> _nativeUsedSeqs = new HashSet<long>();

        // The object id (0 for none) of each entry this mirror injected, by SequenceId: known from its row, so never looked up.
        // 本镜像注入的每个条目的物体 ID（没有时为 0），以 SequenceId 为键：读行时已知，不用再查。
        // shortcut: entries evicted from the buffer stay in here until the next Clear or reload; drop them by the buffer's oldest
        // SequenceId if engine messages ever pile up. 捷径：已被缓冲淘汰的条目会留到下次清空或重载；若引擎消息真的堆积，再按缓冲最旧的 SequenceId 清理。
        private readonly Dictionary<long, long> _mirroredContextIds = new Dictionary<long, long>();
        // Entries up to here are not looked up, since the ones after them may have gaps, which would pair them with another log's
        // object: logs kept from before the window was enabled (looked up when saved), and logs from before some were dropped.
        // 到此为止的条目不再查找，因为它们之后可能有缺漏，会配到别的日志的物体上：窗口启用之前留存的日志（保存时已查过），以及发生丢弃之前的日志。
        private long _contextFloorSeq;
        private long _contextDroppedSeen;

        // Called from OnEnable after the persisted logs are restored. 在 OnEnable 中、恢复持久化日志之后调用。
        private void EnableNativeMirror()
        {
            EditorLogEntriesMirror.StartPlayerLogReceiver();
            _nativeRowsSeen = SessionState.GetInt(NativeCursorRowsKey, 0);
            _nativeAnchor = SessionState.GetString(NativeCursorAnchorKey, string.Empty);
            _nativeScanScriptRows = SessionState.GetBool(NativeReloadPendingKey, false);
            SessionState.EraseBool(NativeReloadPendingKey);
            // Restored entries were paired before the reload. 恢复的条目在重载前已配对过。
            _nativeMatchFloorSeq = _nativeLastScanSeq = _contextFloorSeq = LastBufferSequence();
            _contextDroppedSeen = 0;
            _mirroredContextIds.Clear();
            _nativeLastTotal = -1;
            _nextNativePoll = 0;
        }

        // Called from OnDisable before the logs are saved: mirror what is pending while its live copies can still be
        // matched (after the reload they are below the floor), then keep the cursor.
        // 在 OnDisable 中、保存日志之前调用：趁 live 副本还能匹配（重载后它们已低于下限）把待处理的行镜像掉，再保存游标。
        private void FlushNativeMirror()
        {
            if (_store == null) return;
            _store.Pump();
            ScanNativeRows();
            _store.Pump();
            SessionState.SetInt(NativeCursorRowsKey, _nativeRowsSeen);
            SessionState.SetString(NativeCursorAnchorKey, _nativeAnchor ?? string.Empty);
            // Until OnEnable subscribes again this window misses the log callback, so the first scan after a reload must
            // read script rows as well. 在 OnEnable 重新订阅之前，本窗口收不到日志回调，故重载后的第一次扫描也要读取脚本行。
            SessionState.SetBool(NativeReloadPendingKey, true);
        }

        // Called from OnEditorUpdate AFTER _store.Pump(), so live copies are in the buffer when rows are matched.
        // 在 OnEditorUpdate 中、_store.Pump() 之后调用，使配对时 live 副本已在缓冲里。
        private void PumpNativeMirror()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextNativePoll) return;
            _nextNativePoll = now + NativePollSeconds;

            // shortcut: a native clear refilled to the same total between two polls is only noticed once the total moves
            // again (rows are delayed, not lost: the cursor's anchor then restarts the read).
            // 捷径：两次轮询之间原生清空后又恰好填回相同总数，要等总数再变才会察觉（行只是延迟、不会丢：届时游标的锚点会让读取重来）。
            int total = EditorLogEntriesMirror.GetTotalCount();
            if (total >= 0 && total == _nativeLastTotal) return;
            _nativeLastTotal = total;
            ScanNativeRows();
            double scanSeconds = EditorApplication.timeSinceStartup - now;
            _nextNativePoll = now + Math.Max(NativePollSeconds, scanSeconds * NativePollPerScanTime);
        }

        private void ScanNativeRows()
        {
            // Right after a domain reload (or Play Mode, see OnPlayModeChanged), script rows logged before this window subscribed
            // again (e.g. by [InitializeOnLoad] code) never reached the live channel: read them too. Those that did arrive live are
            // paired below like the native-only rows. 域重载（或 Play，见 OnPlayModeChanged）刚结束时，本窗口重新订阅之前由脚本打出的行
            // （如 [InitializeOnLoad] 代码里的）从未经过 live 通道：这次连它们一起读。已经由 live 送达的，与纯原生行一样在下方配对。
            bool scriptRows = _nativeScanScriptRows;
            List<EditorLogEntriesMirror.Entry> rows = EditorLogEntriesMirror.ReadNativeEntries(
                ref _nativeRowsSeen, ref _nativeAnchor, collect: true, out bool cursorLost, includeScripting: scriptRows);
            if (cursorLost) _compileCacheStale = true;
            if (rows == null) return;
            _nativeScanScriptRows = false;

            long floor = _nativeMatchFloorSeq;
            _nativeMatchFloorSeq = _nativeLastScanSeq;
            _nativeLastScanSeq = LastBufferSequence();
            _nativeUsedSeqs.RemoveWhere(s => s <= floor);
            if (rows.Count == 0) return;
            // Older ones have left a full buffer: they would pair with nothing and come back as the newest logs.
            // 更早的已被满了的缓冲挤掉：它们配不上任何条目，会被当成最新的日志又加回来。
            if (scriptRows && rows.Count > _store.Capacity) rows.RemoveRange(0, rows.Count - _store.Capacity);

            // Unpaired live entries newer than the floor, by text: the ones not printed by Debugx, plus the Debugx ones when
            // script rows are read (a script row's live copy can be a member log; its RichText is the exact string Unity logged).
            // 比下限新、未配对的 live 条目，按文本归组：不是 Debugx 打的条目；读取脚本行时也包括 Debugx 条目（脚本行的 live 副本可能是成员日志，
            // 其 RichText 正是 Unity 收到的原串）。
            var live = new Dictionary<string, List<long>>();
            LogRingBuffer buf = _store.Buffer;
            for (int i = buf.Count - 1; i >= 0; i--)
            {
                DebugxLogEntry e = buf[i];
                if (e.SequenceId <= floor) break;
                if (_nativeUsedSeqs.Contains(e.SequenceId)) continue;
                bool plain = IsPlainLog(e);
                if (!plain && (!scriptRows || e.Category == LogEntryCategory.Compile)) continue;
                string key = NativeMatchText(plain ? e.PlainText : e.RichText);
                if (!live.TryGetValue(key, out List<long> ids)) live[key] = ids = new List<long>();
                ids.Add(e.SequenceId);
            }

            foreach (EditorLogEntriesMirror.Entry r in rows)
            {
                List<long> ids = null;
                if (!r.FromPlayer && live.TryGetValue(NativeMatchText(r.Message), out ids) && ids.Count > 0)
                {
                    _nativeUsedSeqs.Add(ids[ids.Count - 1]); // delivered live already. 已经由 live 送达。
                    ids.RemoveAt(ids.Count - 1);
                    continue;
                }

                string stack = r.Stack ?? (!string.IsNullOrEmpty(r.File) && r.Line > 0 ? $"(at {r.File}:{r.Line})" : null);
                long id = _store.Collector.InjectExternal(r.Type, r.Message, stack);
                _nativeUsedSeqs.Add(id);
                _mirroredContextIds[id] = r.ContextId;
                // The same text was logged both before and after this window subscribed: which of the rows is the live copy's is
                // unknown. 本窗口订阅之前和之后都打过同样的文字：分不清哪一行才是 live 副本的。
                if (scriptRows && ids != null) _contextFloorSeq = _nativeLastScanSeq;
            }
        }

        // Call after pumping: every entry in the buffer may be older than the logs dropped since the last call.
        // 在 Pump 之后调用：缓冲里的每个条目都可能早于上次调用以来丢弃的日志。
        private void NoteDroppedLogs()
        {
            if (_store.DroppedByBackpressure == _contextDroppedSeen) return;
            _contextDroppedSeen = _store.DroppedByBackpressure;
            _contextFloorSeq = LastBufferSequence();
        }

        // Not printed by Debugx, whether or not a rule put it under a member. 不是 Debugx 打的，不论有没有被规则归入成员。
        private static bool IsPlainLog(DebugxLogEntry e) => !e.IsDebugx && e.Category != LogEntryCategory.Compile;

        private bool NeedsContextLookup(DebugxLogEntry e) =>
            IsPlainLog(e) && e.ContextId == 0 && e.SequenceId > _contextFloorSeq
            && !_mirroredContextIds.ContainsKey(e.SequenceId);

        // The id of the object an entry was logged with, 0 when it had none or that can't be told for certain. The log callback
        // doesn't pass the object of a plain Debug.Log(message, context) on, so it is looked up in the editor console's store.
        // 条目所带物体的 ID；没有物体或无法确定时为 0。日志回调不传普通 Debug.Log(message, context) 的物体，故到编辑器控制台的存储里查。
        private long FindContextId(DebugxLogEntry e)
        {
            _store.Pump(); // the store may hold newer logs than the buffer. 原生存储里可能有比缓冲更新的日志。
            NoteDroppedLogs();
            if (!NeedsContextLookup(e)) return _mirroredContextIds.TryGetValue(e.SequenceId, out long known) ? known : e.ContextId;
            // Still shown (a list scrolled up isn't rebuilt), but the buffer has dropped it, and maybe others with the same text after
            // it: which row in the store is its own can't be told. 还显示着（列表上翻时不重建），但缓冲已把它挤掉，它之后同样文字的也可能被挤掉：
            // 分不清存储里哪一行才是它的。
            if (_store.Buffer.Count == 0 || e.SequenceId < _store.Buffer[0].SequenceId) return 0;

            return EditorLogEntriesMirror.ReadContextIds(SameLogsBackTo(e)).TryGetValue(e.SequenceId, out long id) ? id : 0;
        }

        // The logs with the same text as an entry, from the newest back to it. 与某条目文字相同的日志，从最新的往回到它为止。
        private IEnumerable<DebugxLogEntry> SameLogsBackTo(DebugxLogEntry e)
        {
            LogRingBuffer buf = _store.Buffer;
            for (int i = buf.Count - 1; i >= 0 && buf[i] != e; i--)
            {
                DebugxLogEntry other = buf[i];
                if (other.LogType == e.LogType && other.RichText == e.RichText && NeedsContextLookup(other)) yield return other;
            }
            yield return e;
        }

        // Called from ClearConsole: rows logged before the clear are not mirrored afterwards.
        // 由 ClearConsole 调用：清空前打出的行之后不再镜像。
        private void ResetNativeMirrorCursor()
        {
            EditorLogEntriesMirror.ReadNativeEntries(ref _nativeRowsSeen, ref _nativeAnchor, collect: false, out bool cursorLost);
            if (cursorLost) _compileCacheStale = true;
            _nativeUsedSeqs.Clear();
            _mirroredContextIds.Clear();
            _nativeScanScriptRows = false; // script rows after the clear arrive live. 清空之后的脚本行都会经 live 送达。
        }

        private long LastBufferSequence()
        {
            LogRingBuffer buf = _store.Buffer;
            return buf.Count > 0 ? buf[buf.Count - 1].SequenceId : 0;
        }

        private static string NativeMatchText(string s) => s == null ? string.Empty : ConsoleTextUtil.StripRichText(s).Trim();
    }
}

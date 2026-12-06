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
    /// delivered when a recent live Uncategorized entry has the same text and is not yet paired with another row. The cursor
    /// survives domain reloads (SessionState), so no row is mirrored twice; rows logged while the window was closed or during
    /// a reload are picked up by the next scan.
    /// Debugx Console —— 纯原生日志镜像。部分引擎消息（如图形线程报出的断言 "d3d12: failed to wait for fence"）只写进编辑器控制台
    /// （<c>UnityEditor.LogEntries</c>），从不经 <c>Application.logMessageReceived(Threaded)</c> 发出，live 通道看不到它们。这半边轮询
    /// LogEntries 的总条数，变化时读取游标之后新增的行（<see cref="EditorLogEntriesMirror.ReadNativeEntries"/>），把 live 通道没送来的
    /// 注入为“未分类”条目。许多原生消息（如 "Can't add component"）确实会经 live 通道到达，故某行若有一条最近的、文本相同且尚未与
    /// 其它行配对的 live 未分类条目，即视为已送达。游标跨域重载存活（SessionState），任何一行都不会被镜像两次；窗口关着或域重载期间
    /// 打出的行由下一次扫描补上。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private const string NativeCursorRowsKey = "DebugxConsole.NativeMirror.Rows";
        private const string NativeCursorAnchorKey = "DebugxConsole.NativeMirror.Anchor";
        private const double NativePollSeconds = 0.5;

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

        // Called from OnEnable after the persisted logs are restored. 在 OnEnable 中、恢复持久化日志之后调用。
        private void EnableNativeMirror()
        {
            _nativeRowsSeen = SessionState.GetInt(NativeCursorRowsKey, 0);
            _nativeAnchor = SessionState.GetString(NativeCursorAnchorKey, string.Empty);
            // Restored entries were paired before the reload. 恢复的条目在重载前已配对过。
            _nativeMatchFloorSeq = _nativeLastScanSeq = LastBufferSequence();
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
        }

        private void ScanNativeRows()
        {
            List<EditorLogEntriesMirror.Entry> rows =
                EditorLogEntriesMirror.ReadNativeEntries(ref _nativeRowsSeen, ref _nativeAnchor, collect: true);
            if (rows == null) return;

            long floor = _nativeMatchFloorSeq;
            _nativeMatchFloorSeq = _nativeLastScanSeq;
            _nativeLastScanSeq = LastBufferSequence();
            _nativeUsedSeqs.RemoveWhere(s => s <= floor);
            if (rows.Count == 0) return;

            // Unpaired live Uncategorized entries newer than the floor, by text. 比下限新、未配对的 live 未分类条目，按文本归组。
            var live = new Dictionary<string, List<long>>();
            LogRingBuffer buf = _store.Buffer;
            for (int i = buf.Count - 1; i >= 0; i--)
            {
                DebugxLogEntry e = buf[i];
                if (e.SequenceId <= floor) break;
                if (e.Category != LogEntryCategory.Uncategorized || _nativeUsedSeqs.Contains(e.SequenceId)) continue;
                string key = NativeMatchText(e.PlainText);
                if (!live.TryGetValue(key, out List<long> ids)) live[key] = ids = new List<long>();
                ids.Add(e.SequenceId);
            }

            foreach (EditorLogEntriesMirror.Entry r in rows)
            {
                if (live.TryGetValue(NativeMatchText(r.Message), out List<long> ids) && ids.Count > 0)
                {
                    _nativeUsedSeqs.Add(ids[ids.Count - 1]); // delivered live already. 已经由 live 送达。
                    ids.RemoveAt(ids.Count - 1);
                    continue;
                }

                string stack = r.Stack ?? (!string.IsNullOrEmpty(r.File) && r.Line > 0 ? $"(at {r.File}:{r.Line})" : null);
                _nativeUsedSeqs.Add(_store.Collector.InjectExternal(r.Type, r.Message, stack));
            }
        }

        // Called from ClearConsole: rows logged before the clear are not mirrored afterwards.
        // 由 ClearConsole 调用：清空前打出的行之后不再镜像。
        private void ResetNativeMirrorCursor()
        {
            EditorLogEntriesMirror.ReadNativeEntries(ref _nativeRowsSeen, ref _nativeAnchor, collect: false);
            _nativeUsedSeqs.Clear();
        }

        private long LastBufferSequence()
        {
            LogRingBuffer buf = _store.Buffer;
            return buf.Count > 0 ? buf[buf.Count - 1].SequenceId : 0;
        }

        private static string NativeMatchText(string s) => s == null ? string.Empty : ConsoleTextUtil.StripRichText(s).Trim();
    }
}

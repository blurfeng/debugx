using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — log persistence across domain reloads (script recompiles, play-mode entry). The buffer is
    /// non-serialized in-memory state, so without this every recompile would wipe the console. Entries are stashed in
    /// <see cref="SessionState"/> (a serialized string that survives domain reloads but is cleared on editor restart)
    /// on <c>OnDisable</c> and restored on <c>OnEnable</c> — which brackets both domain reloads and window close/reopen.
    ///
    /// This is the mechanism that makes "Clear on Recompile" meaningful when unchecked: with it off, the buffer is
    /// dumped (non-empty) and restored; with it on, the buffer was already cleared before the dump, so nothing returns.
    /// Compile entries are excluded — they are re-sourced from LogEntries each reload (see
    /// <see cref="EditorLogEntriesMirror"/>), so persisting them would duplicate them and resurrect stale ones.
    ///
    /// Debugx Console —— 日志跨域重载（脚本重编译、进入 Play）持久化。缓冲是非序列化的内存状态，若无此机制每次重编译都会清空
    /// 控制台。条目在 <c>OnDisable</c> 存入 <see cref="SessionState"/>（一个跨域重载存活、编辑器重启后清除的序列化字符串），
    /// 在 <c>OnEnable</c> 恢复——覆盖域重载与关/开窗口两种情况。这也是「重编译时清空」不勾选才有意义的关键：不勾时缓冲被
    /// （非空）转存并恢复；勾选时缓冲在转存前已被清空，故不会恢复。编译条目被排除——它们每次重载由 LogEntries 重新拉取
    /// （见 <see cref="EditorLogEntriesMirror"/>），持久化会导致重复并复活过期条目。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        // SessionState survives domain reloads within the editor session and is cleared on editor restart — exactly the
        // lifetime we want. Kept out of the window's serialized layout so it doesn't bloat layout files.
        // SessionState 在编辑器会话内跨域重载存活、重启后清除——正是我们要的生命周期。不进窗口序列化布局，避免撑大布局文件。
        private static string PersistKey => PrefPrefix + "PersistedLogs";

        // Cap on persisted entries (newest kept). Bounds the SessionState blob; older entries are dropped across a reload.
        // 持久化条目上限（保留最新的）。限制 SessionState 体积；更旧的条目在重载时丢弃。
        private const int MaxPersistEntries = 2000;

        // Cap on the text kept (characters across message + stack), so a few huge payloads can't make the JSON blob written
        // on every recompile / play-mode entry / window close hundreds of MB.
        // 保留文本的上限（消息 + 堆栈的字符总数），使少数超大内容不会让每次重编译/进入 Play/关窗时写入的 JSON 达到数百 MB。
        private const int MaxPersistChars = 2000000;

        [Serializable]
        private struct PersistedEntry
        {
            public int logType;
            public string richText;
            public string plainText;
            public string stackTrace;
            public int memberKey;
            public string memberSignature;
            public string colorHex;
            public string header;
            public int netTag;
            public bool isDebugx;
            public int category;
            public long timestampTicks;
            public long sequenceId;
            public long contextId; // still valid: SessionState ends with the session, as ids do. 仍然有效：SessionState 与 ID 一样随会话结束。
            public int frame;      // FrameCount + 1, so that saves without it read back as unknown. 存 FrameCount + 1，没有此字段的旧存档读回来是未知。
        }

        [Serializable]
        private class PersistPayload
        {
            public List<PersistedEntry> entries = new List<PersistedEntry>();
            public long dropped; // logs dropped since the last Clear. 上次清空以来丢弃的条数。
            public long droppedNew; // of which dropped on arrival. 其中新来就丢掉的条数。
        }

        // Dump the buffer (excluding compile entries) to SessionState. Called from OnDisable.
        // 将缓冲（排除编译条目）转存到 SessionState。在 OnDisable 调用。
        private void SavePersistedLogs()
        {
            if (_store == null) return;

            LogRingBuffer buf = _store.Buffer;
            var payload = new PersistPayload
                { dropped = Dropped, droppedNew = _store.DroppedByBackpressure - _droppedNewBaseline };
            NoteDroppedLogs();
            var lookUp = new List<DebugxLogEntry>();

            // Walk newest -> oldest, keep up to MaxPersistEntries non-compile entries, then reverse back to oldest -> newest.
            // 从最新到最旧遍历，保留至多 MaxPersistEntries 条非编译条目，再反转回 最旧->最新。
            long chars = 0;
            for (int i = buf.Count - 1; i >= 0 && payload.entries.Count < MaxPersistEntries; i--)
            {
                DebugxLogEntry e = buf[i];
                if (e.Category == LogEntryCategory.Compile) continue;
                chars += (e.RichText?.Length ?? 0) + (e.PlainText?.Length ?? 0) + (e.StackTrace?.Length ?? 0);
                if (chars > MaxPersistChars && payload.entries.Count > 0) break;
                payload.entries.Add(ToPersisted(e));
                if (NeedsContextLookup(e)) lookUp.Add(e);
            }

            // Look the objects of plain logs up now: logs printed until this window subscribes again are missing from the buffer,
            // so later the kept ones could no longer be told apart by their order.
            // 趁现在查出普通日志的物体：从此刻到本窗口重新订阅之间的日志不会进缓冲，之后就不能再按先后次序区分留存的这些了。
            Dictionary<long, long> found = EditorLogEntriesMirror.ReadContextIds(lookUp);
            for (int i = 0; i < payload.entries.Count; i++)
            {
                PersistedEntry p = payload.entries[i];
                if (!found.TryGetValue(p.sequenceId, out long id) && !_mirroredContextIds.TryGetValue(p.sequenceId, out id)) continue;
                p.contextId = id;
                payload.entries[i] = p;
            }
            payload.entries.Reverse();

            SessionState.SetString(PersistKey, JsonUtility.ToJson(payload));
        }

        // The kept logs: read in OnEnable before the store starts collecting (SeedPersistedSequence), put into the buffer
        // right after it starts (RestorePersistedLogs).
        // 留存的日志：在 OnEnable 里、store 开始采集之前读出（SeedPersistedSequence），开始采集后立即放进缓冲（RestorePersistedLogs）。
        private PersistPayload _keptLogs;

        // Before the store starts collecting: read the kept logs and push the fresh collector's sequence (which restarts at
        // 0) past their ids, so a log captured while they are restored can't reuse one (SequenceId must stay globally unique
        // for selection tracking across eviction).
        // 在 store 开始采集之前：读出留存的日志，并把全新采集器的序号（从 0 起）推过它们的 id，使恢复期间捕获的日志不会重用
        // （SequenceId 须保持全局唯一，供跨淘汰的选中跟踪）。
        private void SeedPersistedSequence()
        {
            _keptLogs = null;
            if (_store == null) return;
            string json = SessionState.GetString(PersistKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;

            PersistPayload payload;
            try { payload = JsonUtility.FromJson<PersistPayload>(json); }
            catch { return; }
            if (payload?.entries == null || payload.entries.Count == 0) return;

            long maxSeq = 0;
            foreach (PersistedEntry p in payload.entries)
                if (p.sequenceId > maxSeq) maxSeq = p.sequenceId;
            _store.Collector.SeedSequence(maxSeq);
            _keptLogs = payload;
        }

        // Put the kept logs into the (fresh) buffer. Called from OnEnable after the store is started.
        // 将留存的日志放进（全新）缓冲。在 OnEnable、store 启动后调用。
        private void RestorePersistedLogs()
        {
            if (_store == null || _keptLogs == null) return;
            foreach (PersistedEntry p in _keptLogs.entries) _store.Buffer.Add(FromPersisted(p));
            _droppedBaseline -= _keptLogs.dropped;
            _droppedNewBaseline -= _keptLogs.droppedNew;
            _keptLogs = null;
            _store.MarkViewDirty();
        }

        private static PersistedEntry ToPersisted(DebugxLogEntry e) => new PersistedEntry
        {
            logType = (int)e.LogType,
            richText = e.RichText,
            plainText = e.PlainText,
            stackTrace = e.StackTrace,
            memberKey = e.MemberKey,
            memberSignature = e.MemberSignature,
            colorHex = e.ColorHex,
            header = e.Header,
            netTag = (int)e.NetTag,
            isDebugx = e.IsDebugx,
            category = (int)e.Category,
            timestampTicks = e.Timestamp.Ticks,
            sequenceId = e.SequenceId,
            contextId = e.ContextId,
            frame = e.FrameCount + 1,
        };

        private static DebugxLogEntry FromPersisted(PersistedEntry p) => new DebugxLogEntry(
            (LogType)p.logType, p.richText, p.plainText, p.stackTrace,
            p.memberKey, p.memberSignature, p.colorHex, p.header,
            (NetTag)p.netTag, p.isDebugx, (LogEntryCategory)p.category,
            new DateTime(p.timestampTicks), p.sequenceId, p.contextId, p.frame - 1);
    }
}

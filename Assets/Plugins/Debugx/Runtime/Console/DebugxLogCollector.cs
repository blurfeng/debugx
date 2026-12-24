using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace DebugxLog.Console
{
    /// <summary>
    /// The single data entry point of the Debugx Console. Captures logs from two channels and produces unified
    /// <see cref="DebugxLogEntry"/> objects, de-duplicating Debugx logs that arrive on both channels:
    ///  - Channel A: <see cref="Debugx.OnRawLog"/> — Debugx logs with full member metadata, fired synchronously on the
    ///    producing thread immediately before unityLogger.Log.
    ///  - Channel B: <see cref="Application.logMessageReceivedThreaded"/> — ALL Unity logs (engine / third-party / raw
    ///    Debug.Log, and also every Debugx log after unityLogger.Log), on the producing thread, carrying the stack trace.
    /// A single Debugx log triggers A then B on the same thread, so pairing is done per thread: A stores its metadata;
    /// the next tagged B whose text contains that metadata's final text takes it and attaches B's stack trace (a custom
    /// logHandler may add a prefix/suffix; one that hands the log to another thread is not supported). Non-tagged B
    /// becomes an "Uncategorized" entry, unless <see cref="Pump"/> can tell its member from the text (logs of a connected
    /// player) or a rule puts it under one (<see cref="SetMemberRules"/>). Capture callbacks may run on background threads, so they
    /// only do the light pairing and push finished entries into a thread-safe queue; <see cref="Pump"/> drains that
    /// queue on the main thread and raises <see cref="EntryProduced"/>.
    /// Debugx Console 的唯一数据入口。从两条通道采集日志并产出统一的 <see cref="DebugxLogEntry"/>，对同时经两条通道到达的
    /// Debugx 日志去重：
    ///  - 通道 A：<see cref="Debugx.OnRawLog"/> —— 带完整成员元数据的 Debugx 日志，在产生线程上、紧邻 unityLogger.Log 之前同步触发。
    ///  - 通道 B：<see cref="Application.logMessageReceivedThreaded"/> —— 全部 Unity 日志（引擎/第三方/裸 Debug.Log，以及每条
    ///    Debugx 日志在 unityLogger.Log 之后），在产生线程上回调，携带堆栈。
    /// 一条 Debugx 日志会在同一线程上先触发 A 再触发 B，故按线程配对：A 暂存其元数据；之后文本完整包含该元数据最终显示串的
    /// 带标签 B 取走它并附上 B 的堆栈（自定义 logHandler 可加前后缀；把日志转到别的线程再输出的不受支持）。未带标签的 B 归为"未分类"，
    /// 除非 <see cref="Pump"/> 能从文本认出成员（已连接的玩家程序的日志），或有规则把它归入某个成员（<see cref="SetMemberRules"/>）。
    /// 采集回调可能在后台线程，故只做轻量配对并把成品条目压入线程安全队列；
    /// <see cref="Pump"/> 在主线程排空该队列并触发 <see cref="EntryProduced"/>。
    /// </summary>
    public sealed class DebugxLogCollector
    {
        /// <summary>
        /// Raised on the main thread (during <see cref="Pump"/>) for each produced entry.
        /// 每产出一条条目时在主线程（<see cref="Pump"/> 内）触发。
        /// </summary>
        public event Action<DebugxLogEntry> EntryProduced;

        // Per-thread pending Debugx metadata (channel A waiting for its channel B). ThreadLocal so it is per-instance
        // AND per-thread, which lets multiple collectors (e.g. an Editor Console and a runtime Console) coexist.
        // 每线程待配对的 Debugx 元数据（通道 A 等待其通道 B）。用 ThreadLocal 做到既按实例又按线程隔离，
        // 从而允许多个采集器（如 Editor 版与运行时版 Console）并存。
        // Newest last: nested logs (a Debugx log printed from an OnRawLog subscriber) complete last-in-first-out.
        // 最新的在末尾：嵌套日志（在 OnRawLog 订阅者里打的 Debugx 日志）按后进先出完成。
        private readonly ThreadLocal<List<DebugxRawLog>> _pending =
            new ThreadLocal<List<DebugxRawLog>>(() => new List<DebugxRawLog>());

        // Cross-thread hand-off of finished entries to the main thread. The log's context object travels next to its entry,
        // since its id can only be read on the main thread; Pump swaps it for the id and lets go of the object.
        // 成品条目到主线程的跨线程交接队列。日志的 context 物体与条目并排传递，因为它的 ID 只能在主线程读取；Pump 换成 ID 后就放掉物体。
        private readonly ConcurrentQueue<(DebugxLogEntry Entry, UnityEngine.Object Context)> _incoming =
            new ConcurrentQueue<(DebugxLogEntry Entry, UnityEngine.Object Context)>();

        private long _sequence;
        private int _incomingCount;   // approximate size of _incoming, for backpressure. 近似队列长度，用于背压。
        private long _droppedByBackpressure;
        private bool _started;
        private int _mainThreadId; // Time.frameCount is only readable there. Time.frameCount 只能在主线程读取。

        /// <summary>
        /// Max number of unconsumed entries buffered between pumps. Beyond this, new entries are dropped (counted in
        /// <see cref="DroppedByBackpressure"/>) so a background log flood cannot grow the queue without bound.
        /// 两次 pump 之间未消费条目的上限。超过后丢弃新条目（计入 <see cref="DroppedByBackpressure"/>），
        /// 避免后台日志洪泛导致队列无界增长。
        /// </summary>
        public int MaxPendingEntries { get; set; } = 20000;

        // Cap on the per-thread pending metadata. Normally 0 or 1; orphans whose channel B never arrives (dropped by
        // unityLogger.filterLogType / logEnabled, or swallowed by a custom logHandler) pile up to this cap, oldest dropped.
        // So at most this many logs per thread keep their message and context object referenced.
        // 每线程待配对元数据的上限。正常为 0 或 1；通道 B 始终不到的孤儿（被 unityLogger.filterLogType / logEnabled 过滤，
        // 或被自定义 logHandler 吞掉）会累积到此上限，超出时丢弃最旧的。因此每个线程最多有这么多条日志的 message 与 context 物体一直被引用。
        private const int PendingCap = 16;

        /// <summary>Total entries dropped due to backpressure. 因背压丢弃的条目总数。</summary>
        public long DroppedByBackpressure => Interlocked.Read(ref _droppedByBackpressure);

        /// <summary>
        /// Subscribe to both channels. Idempotent.
        /// 订阅两条通道。可重复调用（幂等）。
        /// </summary>
        public void Start()
        {
            if (_started) return;
            _started = true;
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            Debugx.OnRawLog += OnRawLog;
            Application.logMessageReceivedThreaded += OnUnityLog;
        }

        /// <summary>
        /// Unsubscribe from both channels. Idempotent.
        /// 退订两条通道。可重复调用（幂等）。
        /// </summary>
        public void Stop()
        {
            if (!_started) return;
            _started = false;
            Debugx.OnRawLog -= OnRawLog;
            Application.logMessageReceivedThreaded -= OnUnityLog;
        }

        /// <summary>
        /// Subscribe to channel B again. The editor stops raising it for every subscriber when Play Mode ends, until any one
        /// subscribes anew.
        /// 重新订阅通道 B。编辑器退出 Play 后不再向任何订阅者触发它，直到有人重新订阅。
        /// </summary>
        internal void Resubscribe()
        {
            if (!_started) return;
            Application.logMessageReceivedThreaded -= OnUnityLog;
            Application.logMessageReceivedThreaded += OnUnityLog;
        }

        /// <summary>
        /// Drain produced entries on the main thread and raise <see cref="EntryProduced"/> for each. Call once per tick
        /// (Editor: EditorApplication.update; runtime: MonoBehaviour.Update).
        /// 在主线程排空成品条目并逐条触发 <see cref="EntryProduced"/>。每帧调用一次（Editor：EditorApplication.update；运行时：MonoBehaviour.Update）。
        /// </summary>
        public void Pump()
        {
            // Bounded drain so a producer flood during Pump cannot spin here forever.
            // 有界排空，避免 Pump 期间的生产者洪泛在此死循环。
            int budget = MaxPendingEntries + 1;
            while (budget-- > 0 && _incoming.TryDequeue(out var item))
            {
                Interlocked.Decrement(ref _incomingCount);
                DebugxLogEntry entry = item.Entry;
                // Sort out logs without member data here, before anything counts, filters or searches them.
                // 没有成员信息的日志在这里归类，赶在统计、过滤、搜索之前。
                if (entry.Category == LogEntryCategory.Uncategorized)
                {
                    entry = DebugxTextParser.Restore(entry);
                    if (_memberRules != null && entry.Category == LogEntryCategory.Uncategorized) entry = _memberRules.Apply(entry);
                }
                if ((object)item.Context != null) entry.ContextId = IdOf(item.Context);
                var handler = EntryProduced;
                if (handler != null)
                {
                    try { handler.Invoke(entry); }
                    catch (Exception ex) { Debug.LogError("[Debugx] Console EntryProduced handler threw: " + ex); }
                }
            }
        }

        private LogMemberRules _memberRules; // null: no rule can match. null 表示没有能匹配的规则。

        /// <summary>
        /// Set the rules that put logs not printed by Debugx under a member of the project settings; the first match wins, and
        /// compile messages are left alone. Affects logs delivered by later <see cref="Pump"/> calls only. The members are looked
        /// up now, so call it again after the settings change. Main thread only.
        /// 设置把非 Debugx 日志归入项目设置中某个成员的规则；取第一条匹配的，编译消息不受影响。只影响之后的 <see cref="Pump"/> 交付的日志。
        /// 成员在此刻查找，故设置改变后要再调用一次。仅限主线程。
        /// </summary>
        internal void SetMemberRules(IEnumerable<LogMemberRule> rules) => _memberRules = LogMemberRules.Create(rules);

        // Main thread only. A destroyed object is fine: it keeps its id in the editor and has none in a build.
        // 仅限主线程。物体已销毁也没关系：编辑器里它仍保留 ID，打包版里则没有 ID。
        private static long IdOf(UnityEngine.Object context) =>
#if UNITY_6000_4_OR_NEWER // GetInstanceID is obsolete there and an error from 6000.5 on, where ids outgrow an int. 6000.4 起过时，6000.5 起是编译错误，且 ID 超出 int。
            (long)EntityId.ToULong(context.GetEntityId());
#else
            context.GetInstanceID();
#endif

        /// <summary>
        /// Inject an externally-sourced, non-Debugx entry (e.g. script-compile messages mirrored from the editor
        /// console, which never arrive via the log channels) into the same pipeline, so it is buffered, filtered,
        /// collapsed and displayed like any other entry. Delivered on the next <see cref="Pump"/>. Intended for
        /// main-thread editor use but thread-safe via the same backpressure-bounded queue.
        /// 注入一条外部来源、非 Debugx 的条目（如从编辑器控制台镜像来的脚本编译消息，它们从不经日志通道到达）进入
        /// 同一管线，使其与其它条目一样被缓冲/过滤/折叠/显示。于下次 <see cref="Pump"/> 交付。面向主线程的编辑器用途，
        /// 但经同一条背压受限队列而线程安全。
        /// Returns the entry's <see cref="DebugxLogEntry.SequenceId"/>. 返回该条目的 <see cref="DebugxLogEntry.SequenceId"/>。
        /// </summary>
        public long InjectExternal(LogType type, string message, string stackTrace,
            LogEntryCategory category = LogEntryCategory.Uncategorized, int memberKey = DebugxLogEntry.UncategorizedKey)
        {
            string msg = message ?? string.Empty;
            string plain = ConsoleTextUtil.StripRichText(msg);
            var entry = new DebugxLogEntry(
                type, msg, plain, stackTrace ?? string.Empty,
                memberKey, null, null, null,
                NetTag.None, false, category,
                DateTime.Now, NextSequence());
            EnqueueIncoming(entry);
            return entry.SequenceId;
        }

        // -1 when unknown. A connected player's log has nothing to do with the editor's frames.
        // 未知时返回 -1。已连接的玩家程序的日志与编辑器的帧号无关。
        private int FrameOf(string condition)
        {
            if (Thread.CurrentThread.ManagedThreadId != _mainThreadId || ConsoleTextUtil.DevicePrefixLength(condition) > 0)
                return -1;
            // Not readable inside a MonoBehaviour's constructor or field initializer, even on the main thread.
            // 在 MonoBehaviour 的构造函数或字段初始化器里，即使是主线程也不能读取。
            try { return Time.frameCount; }
            catch (UnityException) { return -1; }
        }

        // Channel A: Debugx structured event. Just stash the metadata for the immediately-following channel B.
        // 通道 A：Debugx 结构化事件。仅暂存元数据，交给紧随其后的通道 B。
        private void OnRawLog(DebugxRawLog raw)
        {
            try
            {
                List<DebugxRawLog> q = _pending.Value;
                q.Add(raw);
                if (q.Count > PendingCap) q.RemoveAt(0);
            }
            catch (Exception ex) { Debug.LogError("[Debugx] Console OnRawLog capture threw: " + ex); }
        }

        // Channel B: every Unity log, with stack trace, on the producing thread.
        // 通道 B：全部 Unity 日志，带堆栈，在产生线程上回调。
        private void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            try
            {
                List<DebugxRawLog> q = _pending.Value;
                DebugxLogEntry entry = null;
                UnityEngine.Object context = null;

                if (q.Count > 0 && Debugx.IsDebugxTagged(condition))
                {
                    // Pair with the NEWEST pending metadata whose final text equals this condition; failing that, the newest
                    // whose final text this condition contains in full (Ordinal). Containment covers a custom logHandler that
                    // adds a prefix/suffix (time, frame number); trying equality first keeps a newer orphan whose text happens to
                    // lie inside this one (a nested log filtered out by filterLogType) from taking its place. Requiring the whole
                    // final text, not just "[Debugx]", keeps a foreign log that merely contains the tag from stealing metadata.
                    // Newest-first matches nested logs (LIFO) and never pairs an old orphan with a later log that starts with the
                    // same text. Only the match is removed: older entries may still be waiting (nested) or are orphans the cap
                    // will drop.
                    // 先找最终显示串与此 condition 完全相等的最新待配对元数据；找不到，再找最终显示串被它完整包含（Ordinal）的最新一条。
                    // 包含覆盖了自定义 logHandler 加前后缀（时间、帧号）的情况；先找相等，可避免文本恰好落在本条之内的更新孤儿
                    // （被 filterLogType 滤掉的嵌套日志）抢走配对。要求包含整段最终显示串而非仅 "[Debugx]"，使只是碰巧含标签的外部日志
                    // 无法窃取元数据。从最新往旧找，既符合嵌套日志的后进先出，也不会把旧孤儿配给之后以相同文本开头的日志。只移除命中项：
                    // 更旧的可能仍在等待（嵌套），或是交给上限清理的孤儿。
                    int match = -1;
                    for (int i = q.Count - 1; i >= 0 && match < 0; i--)
                        if (string.Equals(q[i].FinalText, condition, StringComparison.Ordinal)) match = i;
                    for (int i = q.Count - 1; i >= 0 && match < 0; i--)
                    {
                        string finalText = q[i].FinalText;
                        if (!string.IsNullOrEmpty(finalText) && condition.IndexOf(finalText, StringComparison.Ordinal) >= 0)
                            match = i;
                    }

                    if (match >= 0)
                    {
                        // Paired: Debugx log. Metadata from channel A; text (as Unity received it) and stack trace from channel B.
                        // 已配对：Debugx 日志。元数据取自通道 A；文本（Unity 实际收到的）与堆栈取自通道 B。
                        entry = BuildDebugxEntry(q[match], condition, stackTrace, FrameOf(condition));
                        context = q[match].Context;
                        q.RemoveAt(match);
                    }
                }

                if (entry == null)
                {
                    // Non-Debugx (or a "[Debugx]" text that matched no pending metadata) -> Uncategorized.
                    // Compile messages are NOT dropped here: the Editor Console keeps them and reconciles duplicates
                    // against its LogEntries mirror on the main thread (see DebugxConsoleWindow.CompileMirror), so a
                    // compile-looking log can never be lost to a mirror timing gap.
                    // 非 Debugx（或含 "[Debugx]" 但未匹配到任何待配对元数据）-> 未分类。
                    // 编译消息不在此丢弃：Editor Console 会保留它们，并在主线程按其 LogEntries 镜像对账去重
                    //（见 DebugxConsoleWindow.CompileMirror），故编译类日志绝不会因镜像时序问题而丢失。
                    entry = BuildUncategorizedEntry(condition, stackTrace, type, FrameOf(condition));
                }

                EnqueueIncoming(entry, context);
            }
            catch (Exception ex) { Debug.LogError("[Debugx] Console OnUnityLog capture threw: " + ex); }
        }

        private DebugxLogEntry BuildDebugxEntry(DebugxRawLog raw, string condition, string stackTrace, int frameCount)
        {
            LogEntryCategory category;
            switch (raw.Category)
            {
                case DebugxLogCategory.Admin: category = LogEntryCategory.Admin; break;
                case DebugxLogCategory.Unregistered: category = LogEntryCategory.Unregistered; break;
                default: category = LogEntryCategory.Member; break;
            }

            NetTag netTag = !raw.NetTagShown ? NetTag.None : (raw.IsServer ? NetTag.Server : NetTag.Client);
            // Strip the caller's own rich-text tags too, the same rule as non-Debugx logs, so "<b>Boss</b> spawned" is found
            // by searching "Boss spawned" and collapses with the same text logged without tags.
            // 调用方自己写的富文本标签也剥掉，与非 Debugx 日志同一规则，使 "<b>Boss</b> spawned" 能被 "Boss spawned" 搜到，
            // 并与不带标签的同一文本折叠在一起。
            // MessageText is the ToString() Debugx already did; calling it again would duplicate any log it prints.
            // MessageText 是 Debugx 已经做过的 ToString()；再调一次会让其中打的日志重复一遍。
            string plain = ConsoleTextUtil.StripRichText(raw.MessageText ?? string.Empty);

            return new DebugxLogEntry(
                raw.LogType, condition, plain, stackTrace,
                raw.Key, raw.Signature, raw.ColorHex, raw.Header,
                netTag, true, category,
                raw.Timestamp, NextSequence(), 0, frameCount);
        }

        private DebugxLogEntry BuildUncategorizedEntry(string condition, string stackTrace, LogType type, int frameCount)
        {
            string plain = ConsoleTextUtil.StripRichText(condition);
            return new DebugxLogEntry(
                type, condition, plain, stackTrace,
                DebugxLogEntry.UncategorizedKey, null, null, null,
                NetTag.None, false, LogEntryCategory.Uncategorized,
                DateTime.Now, NextSequence(), 0, frameCount);
        }

        private void EnqueueIncoming(DebugxLogEntry entry, UnityEngine.Object context = null)
        {
            if (_incomingCount >= MaxPendingEntries)
            {
                Interlocked.Increment(ref _droppedByBackpressure);
                return;
            }
            _incoming.Enqueue((entry, context));
            Interlocked.Increment(ref _incomingCount);
        }

        private long NextSequence()
        {
            return Interlocked.Increment(ref _sequence);
        }

        /// <summary>
        /// Advance the sequence counter so entries produced afterwards get ids strictly greater than
        /// <paramref name="lastId"/>. Used after restoring persisted entries (which carry their pre-domain-reload ids,
        /// while a freshly-constructed collector restarts <see cref="_sequence"/> from 0) so newly-captured entries can
        /// never collide with the restored ones — preserving the global-uniqueness of <see cref="DebugxLogEntry.SequenceId"/>
        /// that selection tracking relies on. No-op when the counter is already ahead. Main-thread call expected.
        /// 将序号计数器推进，使之后产出的条目 id 严格大于 <paramref name="lastId"/>。用于恢复持久化条目（它们携带域重载前的 id，
        /// 而全新构造的采集器会把 <see cref="_sequence"/> 从 0 重新计数）之后，使新捕获条目绝不与恢复条目碰撞——从而维持
        /// 选中跟踪所依赖的 <see cref="DebugxLogEntry.SequenceId"/> 全局唯一性。计数器已领先时为空操作。应在主线程调用。
        /// </summary>
        public void SeedSequence(long lastId)
        {
            long current = Interlocked.Read(ref _sequence);
            if (lastId > current)
                Interlocked.Exchange(ref _sequence, lastId);
        }
    }
}

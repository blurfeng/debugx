using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// The two Consoles and the settings pages are assemblies of their own; what only they need stays internal.
// 两个 Console 与设置页各是一个程序集；只有它们要用的保持 internal。
[assembly: InternalsVisibleTo("Debugx.Editor")]
[assembly: InternalsVisibleTo("DebugxLog.Console.Runtime.UI")]
[assembly: InternalsVisibleTo("Debugx.Tests.Editor")]
[assembly: InternalsVisibleTo("Debugx.Tests.PlayMode")]

namespace DebugxLog.Console
{
    /// <summary>
    /// The central, display-agnostic model of the Debugx Console. Owns the collector, ring buffer, statistics, filter
    /// and collapser, and produces the final display rows. Both the Editor Console and the runtime Console drive the
    /// same store: call <see cref="Start"/> once, <see cref="Pump"/> every tick to ingest new logs, then
    /// <see cref="TryRebuildView"/> to refresh <see cref="Rows"/> only when something changed. Zero UnityEditor
    /// dependency — this is the reuse boundary between the two Console front-ends.
    /// Debugx Console 的中枢、与显示无关的模型。拥有采集器、环形缓冲、统计、过滤与折叠，并产出最终显示行。Editor 版与运行时版
    /// 驱动同一个 store：调用一次 <see cref="Start"/>，每帧 <see cref="Pump"/> 摄入新日志，再用 <see cref="TryRebuildView"/>
    /// 仅在有变化时刷新 <see cref="Rows"/>。零 UnityEditor 依赖——这是两个 Console 前端之间的复用边界。
    /// </summary>
    public sealed class DebugxLogStore
    {
        private readonly DebugxLogCollector _collector = new DebugxLogCollector();
        private readonly LogCollapser _collapser = new LogCollapser();
        private readonly List<DebugxLogEntry> _visibleScratch = new List<DebugxLogEntry>();
        private readonly List<CollapsedRow> _rows = new List<CollapsedRow>();

        private LogCollapser.Mode _collapseMode = LogCollapser.Mode.Off;
        private int _lastRebuiltBufferVersion = -1;
        private bool _viewDirty = true;
        private SearchError _rebuiltSearchError;

        /// <summary>The ring buffer of all captured entries. 全部已捕获条目的环形缓冲。</summary>
        public LogRingBuffer Buffer { get; }

        /// <summary>Per-severity / per-member counts over the buffer. 缓冲上的按级别/按成员计数。</summary>
        public LogStatistics Statistics { get; } = new LogStatistics();

        /// <summary>
        /// Entries that pass the Debugx-only, member, net tag and search filters, whatever the level switches say: what a
        /// level's count button shows.
        /// 通过只看 Debugx、成员、网络标签与搜索过滤的条数，不受级别开关影响：级别计数按钮上显示的数。
        /// </summary>
        internal SeverityCounts Matched { get; private set; }

        /// <summary>Entries the Debugx-only, member and net tag filters hide. 被只看 Debugx、成员、网络标签过滤藏起的条数。</summary>
        internal SeverityCounts Hidden { get; private set; }

        /// <summary>Whether the buffer holds a log with a network tag. 缓冲里是否有带网络标签的日志。</summary>
        internal bool HasNetTag { get; private set; }

        /// <summary>The active filter. Change its criteria via <see cref="SetFilterCriteria"/>. 当前过滤器。用 <see cref="SetFilterCriteria"/> 修改条件。</summary>
        public LogFilter Filter { get; } = new LogFilter();

        /// <summary>The current display rows (filtered then collapsed). 当前显示行（先过滤后折叠）。</summary>
        public IReadOnlyList<CollapsedRow> Rows => _rows;

        /// <summary>The underlying collector (for lifecycle / backpressure inspection). 底层采集器（用于生命周期/背压检查）。</summary>
        public DebugxLogCollector Collector => _collector;

        /// <summary>Total entries dropped by backpressure (for a "N dropped" hint). 因背压丢弃的条目总数（用于“已丢弃 N 条”提示）。</summary>
        public long DroppedByBackpressure => _collector.DroppedByBackpressure;

        /// <summary>Buffer capacity. Changing it marks the view dirty. 缓冲容量。修改会标记视图为脏。</summary>
        public int Capacity
        {
            get => Buffer.Capacity;
            set { Buffer.Capacity = value; _viewDirty = true; }
        }

        /// <summary>Collapse mode. Changing it marks the view dirty. 折叠模式。修改会标记视图为脏。</summary>
        public LogCollapser.Mode CollapseMode
        {
            get => _collapseMode;
            set { if (_collapseMode != value) { _collapseMode = value; _viewDirty = true; } }
        }

        public DebugxLogStore(int capacity)
        {
            Buffer = new LogRingBuffer(capacity);
            _collector.EntryProduced += OnEntryProduced;
        }

        /// <summary>Subscribe to the log channels. 订阅日志通道。</summary>
        public void Start() => _collector.Start();

        /// <summary>Unsubscribe from the log channels. 退订日志通道。</summary>
        public void Stop() => _collector.Stop();

        /// <summary>
        /// Ingest captured logs on the main thread. Call once per tick before reading <see cref="Rows"/>.
        /// 在主线程摄入已捕获日志。每帧读取 <see cref="Rows"/> 前调用一次。
        /// </summary>
        public void Pump() => _collector.Pump();

        /// <summary>Clear all buffered entries (does not stop capture). 清空全部缓冲条目（不停止采集）。</summary>
        public void Clear() => Buffer.Clear();

        /// <summary>Set the active filter criteria and mark the view dirty. 设置过滤条件并标记视图为脏。</summary>
        public void SetFilterCriteria(LogFilterCriteria criteria)
        {
            Filter.SetCriteria(criteria);
            _viewDirty = true;
        }

        /// <summary>
        /// Explicitly mark the view dirty (e.g. after mutating the current criteria object in place).
        /// 显式标记视图为脏（例如就地修改了当前条件对象后）。
        /// </summary>
        public void MarkViewDirty() => _viewDirty = true;

        /// <summary>
        /// Rebuild <see cref="Rows"/> and <see cref="Statistics"/> only if the buffer changed, the view was marked dirty, or
        /// the search regex was given up since (highlighting can find it too slow). Returns true if a rebuild happened. Cheap
        /// to call every tick.
        /// 仅当缓冲变化、视图被标脏，或此后放弃了搜索正则（高亮时也可能发现它太慢）时，重建 <see cref="Rows"/> 与
        /// <see cref="Statistics"/>。发生重建返回 true。每帧调用开销很低。
        /// </summary>
        public bool TryRebuildView()
        {
            if (!_viewDirty && Buffer.Version == _lastRebuiltBufferVersion && Filter.SearchError == _rebuiltSearchError)
                return false;

            _rebuiltSearchError = Walk(_visibleScratch);
            _collapser.Build(_visibleScratch, _collapseMode, _rows);
            _lastRebuiltBufferVersion = Buffer.Version;
            _viewDirty = false;
            return true;
        }

        /// <summary>
        /// Update <see cref="Statistics"/>, <see cref="Matched"/>, <see cref="Hidden"/> and <see cref="HasNetTag"/> but leave
        /// <see cref="Rows"/> as they are, for a list that is held still while logs keep coming.
        /// 只更新 <see cref="Statistics"/>、<see cref="Matched"/>、<see cref="Hidden"/> 与 <see cref="HasNetTag"/>，
        /// <see cref="Rows"/> 不动：用于日志还在进来、列表却要停住的时候。
        /// </summary>
        internal void Recount() => Walk(null);

        // One pass over the buffer: every count, and the visible entries when asked for. Returns the search error it ran under.
        // 把缓冲过一遍：数出全部计数，需要时收集可见条目。返回这一遍所按的搜索状态。
        private SearchError Walk(List<DebugxLogEntry> visible)
        {
            SearchError error;
            // Start over when the regex is given up midway, so every row follows the same rule.
            // 途中放弃正则时从头再来，使每一行都按同一规则。
            do
            {
                error = Filter.SearchError;
                visible?.Clear();
                Statistics.Reset();
                SeverityCounts matched = default, hidden = default;
                bool netTag = false;
                int n = Buffer.Count;
                for (int i = 0; i < n && Filter.SearchError == error; i++)
                {
                    DebugxLogEntry e = Buffer[i];
                    Statistics.Add(e);
                    if (e.NetTag != NetTag.None) netTag = true;
                    if (!Filter.PassesSourceFilters(e)) hidden.Add(e.LogType);
                    else if (Filter.PassesSearch(e))
                    {
                        matched.Add(e.LogType);
                        if (visible != null && Filter.PassesLevel(e)) visible.Add(e);
                    }
                }
                Matched = matched;
                Hidden = hidden;
                HasNetTag = netTag;
            } while (Filter.SearchError != error);
            return error;
        }

        // Runs on the main thread during Pump.
        // 在 Pump 期间于主线程运行。
        private void OnEntryProduced(DebugxLogEntry entry)
        {
            Buffer.Add(entry);
        }
    }
}

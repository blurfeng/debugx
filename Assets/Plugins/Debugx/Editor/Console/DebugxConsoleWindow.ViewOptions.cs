using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — view options (lines per row, the timestamp and frame columns), set in the
    /// "View" drop-down window (see the ViewPopup partial). This partial keeps their backing state and the
    /// helpers that consume it, so the main viewer stays focused. State persists via the shared LoadPrefs/SavePrefs.
    /// Debugx Console —— 视图选项（每行行数、时间戳与帧号列），现在“显示”下拉窗里设置（见 ViewPopup partial）。
    /// 本 partial 保留其状态字段与消费它们的辅助方法，让主查看器保持聚焦。状态经共享的 LoadPrefs/SavePrefs 持久化。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private bool _showTimestamp = true;
        private bool _showFrame;
        private int _rowLines = 1; // message lines a list row shows. 列表每行显示的消息行数。
        // The row to put back at that distance from the top once the new row height is laid out; negative when there is none.
        // 新行高布局完成后，要放回到距顶部该距离处的行；没有时为负。
        private float _pendingRow = -1f, _pendingRowTop;
        private bool _pendingTail; // the list was at its bottom. 列表原本贴底。

        private float RowHeight =>
            DebugxConsoleStyle.ListItemHeight + (_rowLines - 1) * DebugxConsoleStyle.ListExtraLineHeight;

        // InvariantCulture 固定 ':' 分隔符：否则部分系统区域的 TimeSeparator 会把时间戳显示成 12.34.56。
        // InvariantCulture pins the ':' separator; otherwise some locales' TimeSeparator renders it as 12.34.56.
        private static string TimestampText(DebugxLogEntry e) => ConsoleTextUtil.FormatTime(e.Timestamp);

        // "-" as in the log file. 与日志文件一样用 "-"。
        private static string FrameText(DebugxLogEntry e) =>
            e.FrameCount < 0 ? "-" : e.FrameCount.ToString(CultureInfo.InvariantCulture);

        // The rows keep their selection. A selected row in view stays in view; else the list stays where it was: at the bottom, or
        // on the same top row.
        // 行保留选中。看得见的选中行仍在视野里；否则列表停在原处：原本贴底就仍贴底，不然首个可见行不变。
        private void SetRowLines(int lines)
        {
            lines = Mathf.Clamp(lines, 1, DebugxConsoleStyle.ListMaxLines);
            if (lines == _rowLines) return;
            // Not while the last change is still being laid out. 上次改动尚未布局完时不重新取。
            if (_pendingRow < 0f && _listScroll != null)
            {
                float height = _listView.fixedItemHeight, top = _listScroll.scrollOffset.y;
                float selectedTop = _selectedIndex * height - top;
                bool selectedInView = _selectedIndex >= 0 && selectedTop > -height
                    && selectedTop < _listScroll.contentViewport.layout.height;
                _pendingRow = selectedInView ? _selectedIndex : top / height;
                _pendingRowTop = selectedInView ? selectedTop : 0f;
                _pendingTail = _stickToBottom;
                if (_pendingTail && !selectedInView) _pendingRow = -1f;
            }
            bool tail = _stickToBottom && _pendingRow < 0f;
            _rowLines = lines;
            SavePrefs();
            if (_listView == null) return;
            _listView.fixedItemHeight = RowHeight;
            _listView.Rebuild();
            _stickToBottom = tail;
        }

        private void PlacePendingRow()
        {
            float height = _listView.fixedItemHeight, view = _listScroll.contentViewport.layout.height;
            float bottom = Mathf.Max(0f, _rows.Count * height - view), rowTop = _pendingRow * height;
            // Still following new logs, and the row is in view down there. 仍在追新，且那一行在底部也看得见。
            bool tail = _pendingTail && rowTop >= bottom;
            float offset = tail ? bottom : rowTop - Mathf.Clamp(_pendingRowTop, 0f, Mathf.Max(0f, view - height));
            _pendingRow = -1f;
            _listScroll.scrollOffset = new Vector2(_listScroll.scrollOffset.x, offset);
            // Not left to the scroll event: a shorter list may have clamped the old offset to its bottom. A list that ends up there
            // follows new logs again. 不靠滚动事件判断：列表变矮时旧偏移可能被钳到底部。最后停在底部的列表恢复追新。
            _stickToBottom = offset >= bottom - 1f;
            if (_stickToBottom) UpdateNewLogs();
        }

        // Re-render the detail pane for the current primary selection (after a view option changes).
        // 视图选项变化后，按当前主选中项重绘详情面板。
        private void RefreshSelectedDetail()
        {
            if (_detailImgui == null) return;
            if (_selectedIndex >= 0 && _selectedIndex < _rows.Count)
                UpdateDetail(_rows[_selectedIndex].Entry);
            else
                UpdateDetail(null);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — shortcuts, the row menu and copying selected entries. Supports Ctrl/Cmd+C on the focused list (single or multiple
    /// selection) and a per-row right-click menu. Kept in a partial file. The list is
    /// switched to multi-selection in BuildListPane; the primary selection still drives the detail pane.
    /// Debugx Console —— 快捷键、行的右键菜单与复制选中条目。支持焦点在列表上时 Ctrl/Cmd+C（单选或多选）与逐行右键菜单。
    /// 拆到 partial 文件。列表在 BuildListPane 里切为多选；详情面板仍由主选中项驱动。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        // Keys that work anywhere in the window. The editor's own shortcuts on them (F8 paints terrain holes) only run for keys the
        // window leaves alone, so these are stopped even when there is nothing to do.
        // 在窗口里任何地方都有效的按键。编辑器自己的快捷键（F8 是地形的打洞）只在窗口没有处理按键时才触发，所以没事可做时也要截住。
        private void OnWindowKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.F8) SelectError(evt.shiftKey ? -1 : 1);
            else if (evt.keyCode == KeyCode.F && evt.actionKey && !evt.shiftKey && !evt.altKey) FocusSearch();
            // In the search box also when that is empty: the text field would put back what it held when it got the focus.
            // 在搜索框里时，空着也要处理：否则文本框会放回它得到焦点时的文字。
            else if (evt.keyCode == KeyCode.Escape && (!_criteria.Search.IsEmpty || _searchField.Contains(evt.target as VisualElement)))
            {
                _searchField.value = string.Empty;
#if !UNITY_2023_2_OR_NEWER // StopPropagation does this too from there on. 从这个版本起 StopPropagation 已包括它。
                evt.PreventDefault();
#endif
            }
            // Nothing but the window itself has the focus: as in the list. 焦点只在窗口本身时：与在列表里一样。
            else if (evt.target == rootVisualElement && evt.keyCode == KeyCode.C) { OnListKeyDown(evt); return; }
            else if (evt.target == rootVisualElement && (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter))
                OnItemsChosen(null);
            else return;
            evt.StopPropagation();
        }

        // Edit > Find, which macOS runs before the window gets the key. 编辑器菜单 Edit > Find；macOS 上菜单可能先于窗口收到按键。
        private void OnFindCommand<T>(CommandEventBase<T> evt) where T : CommandEventBase<T>, new()
        {
            if (evt.commandName != "Find") return;
            if (evt is ExecuteCommandEvent) FocusSearch();
            evt.StopPropagation();
        }

        private void FocusSearch()
        {
            var field = _searchField.Q<TextField>();
            field.Focus();
            field.SelectAll();
        }

        // The next error row in that direction from the selected one, around the ends. 从选中行起该方向上的下一条错误，到头绕回。
        private void SelectError(int step)
        {
            // Catch up first: a list that is held still ends before the newest log, and JumpTo counts everything up to that as seen.
            // 先跟上最新：停着不动的列表末尾不是最新的日志，而 JumpTo 会把到最新为止的都算成看过。
            if (_store.TryRebuildView()) RefreshView();
            int count = _rows.Count, from = _selectedIndex >= 0 ? _selectedIndex : step > 0 ? -1 : count;
            for (int k = 1; k <= count; k++)
            {
                int i = ((from + step * k) % count + count) % count;
                if (LogStatistics.SeverityOf(_rows[i].Entry.LogType) != LogSeverity.Error) continue;
                SelectRow(i);
                _listView.Focus();
                return;
            }
        }

        // Ctrl/Cmd+C copies the selected entries WITH their stack traces; adding Shift copies the message only.
        // Works for single or multiple selection.
        // Ctrl/Cmd+C 复制选中条目（含堆栈）；加 Shift 仅复制消息。单选或多选均可。
        private void OnListKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.C && (evt.ctrlKey || evt.commandKey))
            {
                CopyEntries(GetSelectedEntries(), withStack: !evt.shiftKey);
                evt.StopPropagation();
            }
        }

        private List<DebugxLogEntry> GetSelectedEntries()
        {
            var list = new List<DebugxLogEntry>();
            if (_listView == null) return list;
            var indices = new List<int>(_listView.selectedIndices);
            indices.Sort();
            foreach (int i in indices)
                if (i >= 0 && i < _rows.Count) list.Add(_rows[i].Entry);
            return list;
        }

        // Right-click on a row: act on the whole selection if the row is part of it, else just this row.
        // 行右键：若该行属于当前选择则作用于整个选择，否则仅该行。
        private void BuildRowContextMenu(ContextualMenuPopulateEvent evt, VisualElement row)
        {
            int index = row.userData is int i ? i : -1;
            List<DebugxLogEntry> targets = ResolveContextTargets(index);
            if (targets.Count == 0) return;

            if (index >= 0 && index < _rows.Count)
            {
                DebugxLogEntry e = _rows[index].Entry;
                bool hasSource = TryGetSource(e, out StackFrameInfo source);
                evt.menu.AppendAction(EditorText.OpenSource, _ => OpenSource(source.FilePath, source.Line), Enabled(hasSource));
                if (e.Category != LogEntryCategory.Compile) // the member filter leaves those alone. 成员过滤不管编译消息。
                {
                    evt.menu.AppendAction(MenuText(EditorText.OnlyShow.Format(MemberName(e))), _ => ShowOnlyMember(e.MemberKey));
                    evt.menu.AppendAction(MenuText(EditorText.Hide.Format(MemberName(e))), _ => SetMemberVisible(e.MemberKey, false));
                }
                evt.menu.AppendSeparator();
            }
            evt.menu.AppendAction(EditorText.CopyMessageAndStack, _ => CopyEntries(targets, withStack: true));
            evt.menu.AppendAction(EditorText.CopyMessage, _ => CopyEntries(targets, withStack: false));
            evt.menu.AppendAction(EditorText.CopyStack, _ => CopyStacks(targets),
                Enabled(targets.Exists(t => !string.IsNullOrEmpty(t.StackTrace))));
        }

        private static DropdownMenuAction.Status Enabled(bool on) =>
            on ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled;

        // Unity reads "/" in a menu item as a submenu, and " #1" and the like as a shortcut. Unity 把菜单项里的 “/” 当子菜单，把 “ #1” 之类当快捷键。
        private static string MenuText(string text) => text.Replace('/', '\u2215').Replace(' ', '\u00A0');

        private List<DebugxLogEntry> ResolveContextTargets(int rowIndex)
        {
            List<DebugxLogEntry> selected = GetSelectedEntries();
            if (rowIndex >= 0 && rowIndex < _rows.Count)
            {
                DebugxLogEntry rowEntry = _rows[rowIndex].Entry;
                if (selected.Contains(rowEntry)) return selected; // row is within the selection. 该行在选择内。
                return new List<DebugxLogEntry> { rowEntry };      // otherwise just this row. 否则仅该行。
            }
            return selected;
        }

        private static void CopyEntries(List<DebugxLogEntry> entries, bool withStack)
        {
            if (entries == null || entries.Count == 0) return;
            ConsoleTextUtil.Copy(ConsoleTextUtil.FormatEntriesForCopy(entries, withStack));
        }

        private static void CopyStacks(List<DebugxLogEntry> entries) => ConsoleTextUtil.Copy(string.Join("\n\n",
            entries.Where(e => !string.IsNullOrEmpty(e.StackTrace)).Select(e => StackTraceParser.StripHiddenFrames(e.StackTrace))));
    }
}

using System;
using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — the "View" drop-down window, and what the three drop-down windows share.
    /// Debugx Console —— “显示”下拉窗，以及三个下拉窗共用的部分。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private ConsolePopup _popup; // the drop-down window that is open, if any. 开着的下拉窗。

        private void ShowDropdown(VisualElement anchor, float width, Func<VisualElement> build)
        {
            var popup = new ConsolePopup(width, build);
            popup.Closed = () => { if (_popup == popup) _popup = null; };
            _popup = popup;
            UnityEditor.PopupWindow.Show(anchor.worldBound, popup);
        }

        private VisualElement BuildViewContent()
        {
            VisualElement root = PopupContent();
            AddViewOptions(root);
            return root;
        }

        private void AddViewOptions(VisualElement root)
        {
            Toggle Option(string name, string text, string tooltip, bool value, Action<bool> set)
            {
                var toggle = new Toggle { name = name, text = text, tooltip = tooltip, value = value };
                toggle.RegisterValueChangedCallback(evt => set(evt.newValue));
                root.Add(toggle);
                return toggle;
            }

            Option("show-time", EditorText.Time, EditorText.TimeTooltip, _showTimestamp, on =>
            {
                _showTimestamp = on;
                SavePrefs();
                _listView?.RefreshItems(); // re-bind rows to show/hide the column. 重绑行以显隐该列。
            });
            Option("show-frame", EditorText.FrameNumber, EditorText.FrameNumberTooltip, _showFrame, on =>
            {
                _showFrame = on;
                SavePrefs();
                _listView?.RefreshItems();
            });
            Option("member-tags", EditorText.MemberTags, EditorText.MemberTagsTooltip, _memberTags, on =>
            {
                _memberTags = on;
                SavePrefs();
                _listView?.RefreshItems();
                RefreshSelectedDetail();
            });
            Option("internal-calls", EditorText.InternalCalls, EditorText.InternalCallsTooltip, _showInternalCalls, on =>
            {
                _showInternalCalls = on;
                SavePrefs();
                RefreshSelectedDetail();
            });

            var lines = new SliderInt(EditorText.LinesPerRow, 1, DebugxConsoleStyle.ListMaxLines)
                { name = "row-lines", value = _rowLines, showInputField = true, tooltip = EditorText.LinesPerRowTooltip };
            lines.labelElement.style.minWidth = 0;
            lines.RegisterValueChangedCallback(evt => SetRowLines(evt.newValue));
            root.Add(lines);
        }

        // ---------- Shared by the drop-down windows 下拉窗共用 ----------

        private static VisualElement PopupContent()
        {
            var content = new VisualElement();
            content.style.paddingLeft = content.style.paddingRight = 6;
            content.style.paddingTop = content.style.paddingBottom = 4;
            content.style.flexShrink = 0;
            return content;
        }

        private static VisualElement PopupRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 20;
            return row;
        }

        private static Label Secondary(string text)
        {
            var label = new Label(text);
            label.style.color = DebugxConsoleStyle.SecondaryText;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private static Label Heading(string text)
        {
            var label = new Label(text);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginTop = 4;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private static Label Column(Label label, float width)
        {
            label.style.width = width;
            label.style.flexShrink = 0;
            label.style.unityTextAlign = TextAnchor.MiddleRight;
            return label;
        }

        private static VisualElement Separator()
        {
            var line = new VisualElement();
            line.style.height = 1;
            line.style.marginTop = line.style.marginBottom = 4;
            line.style.backgroundColor = DebugxConsoleStyle.Separator;
            return line;
        }

        // A row of buttons, one of them on. Used instead of a system menu, which could close the drop-down window it is in.
        // 一排按钮，其中一个是选中的。代替系统菜单：系统菜单可能让它所在的下拉窗关掉。
        private static VisualElement Choice(string name, string[] options, int selected, Action<int> choose)
        {
            var row = PopupRow();
            row.name = name;
            row.style.flexWrap = Wrap.Wrap;

            void Mark(int on)
            {
                for (int i = 0; i < row.childCount; i++)
                {
                    row[i].style.backgroundColor = i == on
                        ? DebugxConsoleStyle.SelectedBackground
                        : new StyleColor(StyleKeyword.Null);
                    row[i].style.color = i == on ? Color.white : new StyleColor(StyleKeyword.Null);
                }
            }

            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                row.Add(new Button(() => { Mark(index); choose(index); }) { name = name + "-" + i, text = options[i] });
            }
            Mark(selected);
            return row;
        }
    }
}

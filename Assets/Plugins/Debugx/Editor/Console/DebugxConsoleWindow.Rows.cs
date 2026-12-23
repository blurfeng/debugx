using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — what a list row shows besides its text: the member and net tags, "In stack" and the look of a selected
    /// row; and the "N new" button over the list.
    /// Debugx Console —— 列表行里文字以外的部分：成员与网络标签、“命中堆栈”、选中行的样子；以及列表上的“N 条新日志”按钮。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private const float TagHeight = 15f;
        private const float TagPadding = 5f; // each side of the name. 名字左右两侧。
        private const float TagNameMaxWidth = 110f;
        private const float RowPadding = 4f;

        private bool _memberTags = true; // off: rows show the original text. 关掉时行里显示原文。
        private float _frameColumn = DebugxConsoleStyle.FrameWidth;

        // ---------- Tags 标签 ----------

        private static bool HasMemberTag(DebugxLogEntry e) =>
            e.Category == LogEntryCategory.Member || e.Category == LogEntryCategory.Admin;

        // The name as shown; a signature may hold rich-text tags. 显示用的名字；签名里可能有富文本标签。
        private static string MemberName(DebugxLogEntry e)
        {
            if (e.Category == LogEntryCategory.Unregistered) return EditorText.Unregistered;
            if (!HasMemberTag(e)) return EditorText.Uncategorized;
            return string.IsNullOrEmpty(e.MemberSignature) ? "Member" : ConsoleTextUtil.StripRichText(e.MemberSignature);
        }

        private sealed class LogTags : VisualElement
        {
            public readonly Label Member = MakeTag("member-tag"), Net = MakeTag("net-tag");
            // What the member tag was last coloured for: rows are bound again at every refresh.
            // 成员标签上次按什么上色：每次刷新都会重新绑定各行。
            public (string Signature, string Color, bool Hit, bool ProSkin) Shown;

            // The tags of the entry that entry() gives at the time of a click. 标签属于点击那一刻 entry() 给出的条目。
            public LogTags(DebugxConsoleWindow window, Func<DebugxLogEntry> entry)
            {
                name = "tags";
                pickingMode = PickingMode.Ignore;
                style.flexDirection = FlexDirection.Row;
                style.flexShrink = 0;
                Member.style.maxWidth = TagNameMaxWidth + 2 * TagPadding;
                Member.RegisterCallback<PointerDownEvent>(evt => window.OnTagPointerDown(evt, entry()));
                Net.pickingMode = PickingMode.Ignore; // clicks go to the row. 点击落到行上。
                Add(Member);
                Add(Net);
            }
        }

        private static Label MakeTag(string name)
        {
            var tag = new Label { name = name, enableRichText = false, parseEscapeSequences = false };
            IStyle s = tag.style;
            s.height = TagHeight;
            s.flexShrink = 0;
            s.marginTop = s.marginBottom = s.marginLeft = 0;
            s.marginRight = TagPadding;
            s.paddingTop = s.paddingBottom = 0;
            s.paddingLeft = s.paddingRight = TagPadding - 1; // plus the border. 另加边框。
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.unityTextAlign = TextAnchor.MiddleLeft;
            s.whiteSpace = WhiteSpace.NoWrap;
            s.overflow = Overflow.Hidden;
            s.textOverflow = TextOverflow.Ellipsis;
            return tag;
        }

        private static void SetBorder(VisualElement el, Color color)
        {
            IStyle s = el.style;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = color;
        }

        // False when there is none to show. 没有可显示的标签时返回 false。
        private bool BindTags(LogTags tags, DebugxLogEntry e, bool searchHit)
        {
            Label member = tags.Member, net = tags.Net;
            bool hasMember = _memberTags && HasMemberTag(e), hasNet = _memberTags && e.NetTag != NetTag.None;
            SetVisible(tags, hasMember || hasNet);
            SetVisible(member, hasMember);
            SetVisible(net, hasNet);
            var shown = (e.MemberSignature, e.ColorHex, searchHit, EditorGUIUtility.isProSkin);
            if (hasMember && (member.text.Length == 0 || !shown.Equals(tags.Shown)))
            {
                tags.Shown = shown;
                if (!ColorUtility.TryParseHtmlString("#" + e.ColorHex, out Color color)) color = Color.gray;
                ConsoleColorUtil.MemberTag(color, EditorGUIUtility.isProSkin, out Color background, out Color text);
                member.text = member.tooltip = MemberName(e);
                member.style.backgroundColor = background;
                member.style.color = text;
                SetBorder(member, searchHit ? DebugxConsoleStyle.FilteringText : background);
            }
            if (hasNet)
            {
                bool server = e.NetTag == NetTag.Server;
                Color background = server ? DebugxConsoleStyle.ServerTag : DebugxConsoleStyle.ClientTag;
                net.text = server ? EditorText.NetServer : EditorText.NetClient;
                net.style.backgroundColor = background;
                net.style.color = server ? DebugxConsoleStyle.ServerTagText : DebugxConsoleStyle.ClientTagText;
                SetBorder(net, background);
            }
            return hasMember || hasNet;
        }

        // A plain left click shows only the tag's member. Stopped here, so the row isn't selected, doesn't highlight its object
        // and doesn't open its source on a double click. 普通左键单击只看该成员。事件到此为止，所以不会选中该行、不高亮物体，双击也不打开源码。
        private void OnTagPointerDown(PointerDownEvent evt, DebugxLogEntry e)
        {
            if (evt.button != 0 || evt.ctrlKey || evt.commandKey || evt.shiftKey) return;
            evt.StopPropagation();
            if (evt.clickCount == 1 && e != null) ShowOnlyMember(e.MemberKey);
        }

        private readonly List<int> _tagHits = new List<int>(), _tagHitLengths = new List<int>();

        // The search found the entry by its member's name, which the row's text doesn't show. 搜索命中的是成员名，而行里的文字不显示它。
        private bool FoundInTag(DebugxLogEntry e, RowText rt) => rt.Visible == null && _memberTags && HasMemberTag(e)
            && ConsoleListUtil.FindHits(MemberName(e), _store.Filter, _tagHits, _tagHitLengths) != null;

        // ---------- Columns 列 ----------

        // Wide enough for the longest number seen since the last Clear, so the rows stay aligned.
        // 放得下上次清空以来见过的最长帧号，使各行对齐。
        private float FrameColumnFor(string frame)
        {
            // shortcut: 8 px a digit covers the editor's fonts at size 12; measure the text if they get larger.
            // shortcut: 每位数字按 8 像素算，够编辑器 12 号字用；字号变大时改为实际测量。
            float width = frame.Length * 8 + 4;
            if (width > _frameColumn)
            {
                _frameColumn = width;
                _listView.schedule.Execute(() => _listView.RefreshItems()); // the rows bound before. 之前绑定的行。
            }
            return _frameColumn;
        }

        // ---------- Selected rows 选中的行 ----------

        private static readonly Regex s_colorTags = new Regex("</?color(?:=[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // A selected row is blue with white text, whether or not the list has the focus. 选中行是蓝底白字，不论列表有没有焦点。
        private void StyleRow(VisualElement row)
        {
            bool selected = row.userData is int i && _listView.selectedIndices.Contains(i);
            RowText rt = TextOf(row);
            rt.Icon.tintColor = !selected && rt.Icon.image == _iconLog ? LogIconTint : Color.white;

            // Skipped while nothing changed: rows are bound again at every refresh. 没有变化时跳过：每次刷新都会重新绑定各行。
            var style = (selected, EditorGUIUtility.isProSkin);
            if (rt.Styled == style) return;
            rt.Styled = style;
            rt.Selected = selected;
            row[TextIndex].MarkDirtyRepaint();
            row.style.backgroundColor = selected ? DebugxConsoleStyle.SelectedBackground : new StyleColor(StyleKeyword.Null);
            Color secondary = selected ? DebugxConsoleStyle.SelectedSecondaryText : DebugxConsoleStyle.SecondaryText;
            rt.InStack.style.color = secondary;
            SetBorder(rt.InStack, secondary);
            rt.Badge.style.color = selected ? Color.white : new StyleColor(StyleKeyword.Null);
        }

        private const int TextIndex = 1; // of the text among a row's children. 文字在行的子元素中的位置。
        private static RowText TextOf(VisualElement row) => (RowText)row[TextIndex].userData;

        private void StyleRows() => _listView.Query<Image>("icon").ForEach(icon => StyleRow(icon.parent));

        // ---------- Search hits in rich text 富文本里的搜索命中 ----------

        // rich[from..to] on its own, with the tags in effect there, for measuring: bold and size change the width. Colours don't
        // and are left out; the tags left open are closed, as IMGUI would show them as text.
        // 单独取出 rich[from..to]，带上在那里生效的标签，用来量宽度：粗体与字号会改变宽度。颜色不影响，略去；未闭合的标签补上闭合，
        // 否则 IMGUI 会把它们当文字显示。
        private static string RichPart(string rich, int from, int to)
        {
            var sb = new StringBuilder(to - from);
            List<string> open = null;
            for (int i = 0; i < to;)
            {
                int length = ConsoleTextUtil.RichTagLengthAt(rich, i);
                if (length == 0)
                {
                    if (i >= from) sb.Append(rich[i]);
                    i++;
                    continue;
                }

                bool closing = rich[i + 1] == '/';
                int name = closing ? i + 2 : i + 1, nameEnd = name;
                while (rich[nameEnd] != '=' && rich[nameEnd] != '>') nameEnd++;
                string tag = rich.Substring(name, nameEnd - name);
                if (!string.Equals(tag, "color", StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append(rich, i, length);
                    if (!closing) (open ?? (open = new List<string>())).Add(tag);
                    else if (open != null && open.Count > 0) open.RemoveAt(open.Count - 1);
                }
                i += length;
            }
            if (open != null)
                for (int k = open.Count - 1; k >= 0; k--)
                    if (open[k] != "quad") sb.Append("</").Append(open[k]).Append('>'); // <quad> has no closing tag. <quad> 没有闭合标签。
            return sb.ToString();
        }

        // ---------- New logs below 下方的新日志 ----------

        private Button _newLogsButton;
        private long _seenSequence; // the newest entry when the list was last at its bottom. 列表上次在底部时最新的一条。
        private int _shownNewLogs;

        private VisualElement BuildNewLogsButton()
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.position = Position.Absolute;
            row.style.left = 0;
            row.style.right = 0;
            row.style.bottom = 4;
            row.style.alignItems = Align.Center;
            _newLogsButton = new Button(() =>
            {
                _stickToBottom = true;
                ForceRefresh();
            }) { name = "new-logs" };
            SetVisible(_newLogsButton, false);
            _shownNewLogs = 0;
            row.Add(_newLogsButton);
            return row;
        }

        // Counted from the buffer, because the list may be held still while scrolled up. 从缓冲里数，因为上翻时列表可能停着不动。
        private void UpdateNewLogs()
        {
            if (_newLogsButton == null) return;
            LogRingBuffer buffer = _store.Buffer;
            int count = 0;
            if (_stickToBottom)
            {
                if (buffer.Count > 0) _seenSequence = buffer[buffer.Count - 1].SequenceId;
            }
            else
            {
                for (int i = buffer.Count - 1; i >= 0 && buffer[i].SequenceId > _seenSequence
                     && count <= ConsoleListUtil.CountOverflowThreshold; i--) // "999+" beyond that. 再多也只写 “999+”。
                    if (_store.Filter.IsVisible(buffer[i])) count++;
            }
            if (count == _shownNewLogs) return;
            _shownNewLogs = count;
            _newLogsButton.text = EditorText.NewLogs.Format(ConsoleListUtil.CountText(count));
            SetVisible(_newLogsButton, count > 0);
        }
    }
}

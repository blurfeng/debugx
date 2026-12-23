using System.Collections.Generic;
using System.Linq;
using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — the line above the detail text (time, frame, tags, source, Copy), and what the pane shows without a log.
    /// Debugx Console —— 详情正文上方的一行（时间、帧号、标签、源码、复制），以及没有日志时详情里显示的内容。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private const float DetailHeaderHeight = 22f;
        private const float DetailFrameMinWidth = 520f; // narrower than this, the frame number is left out. 再窄就不显示帧号。

        private VisualElement _detailHeader;
        private Image _detailIcon;
        private Label _detailTime, _detailFrame, _detailSource, _detailHint;
        private LogTags _detailTags;
        private Button _detailCopy;
        private StackFrameInfo _detailTarget;

        private VisualElement BuildDetailHeader()
        {
            _detailHeader = new VisualElement { name = "detail-header" };
            _detailHeader.style.flexDirection = FlexDirection.Row;
            _detailHeader.style.alignItems = Align.Center;
            _detailHeader.style.height = DetailHeaderHeight;
            _detailHeader.style.flexShrink = 0;
            _detailHeader.style.paddingLeft = RowPadding;
            _detailHeader.style.paddingRight = RowPadding;

            _detailIcon = new Image { scaleMode = ScaleMode.ScaleToFit };
            _detailIcon.style.width = _detailIcon.style.height = DebugxConsoleStyle.RowIconSize;
            _detailIcon.style.marginRight = DebugxConsoleStyle.RowIconMarginRight;
            _detailIcon.style.flexShrink = 0;
            _detailTime = new Label { name = "detail-time" };
            _detailTime.style.flexShrink = 0;
            _detailFrame = new Label { name = "detail-frame" };
            _detailFrame.style.flexShrink = 0;
            _detailTags = new LogTags(this, () => _detailEntry);
            _detailTags.style.marginLeft = TagPadding;

            _detailSource = new Label { name = "detail-source", enableRichText = false, parseEscapeSequences = false };
            _detailSource.style.flexShrink = 1;
            _detailSource.style.minWidth = 0;
            _detailSource.style.overflow = Overflow.Hidden;
            _detailSource.style.textOverflow = TextOverflow.Ellipsis;
            _detailSource.style.unityTextOverflowPosition = TextOverflowPosition.Start; // the file name is at the end. 文件名在末尾。
            _detailSource.RegisterCallback<ClickEvent>(_ => OpenSource(_detailTarget.FilePath, _detailTarget.Line));

            _detailCopy = new Button(() =>
            {
                CopyEntries(new List<DebugxLogEntry> { _detailEntry }, withStack: true);
                _detailCopy.text = EditorText.Copied;
                _detailCopy.schedule.Execute(() => _detailCopy.text = EditorText.Copy).StartingIn(1500);
            }) { name = "detail-copy" };
            _detailCopy.style.flexShrink = 0;
            _detailCopy.style.marginLeft = StyleKeyword.Auto;

            foreach (VisualElement el in new VisualElement[] { _detailIcon, _detailTime, _detailFrame, _detailTags, _detailSource, _detailCopy })
                _detailHeader.Add(el);
            _detailHeader.RegisterCallback<GeometryChangedEvent>(_ => ShowDetailFrame());
            return _detailHeader;
        }

        private VisualElement BuildDetailHint()
        {
            _detailHint = new Label { name = "detail-hint" };
            _detailHint.style.flexGrow = 1;
            _detailHint.style.flexShrink = 1;
            _detailHint.style.overflow = Overflow.Hidden;
            _detailHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _detailHint.style.whiteSpace = WhiteSpace.Normal;
            return _detailHint;
        }

        private void ShowDetailFrame() => SetVisible(_detailFrame,
            _detailEntry != null && _detailEntry.FrameCount >= 0 && !(_detailHeader.layout.width < DetailFrameMinWidth));

        private void UpdateDetailHeader()
        {
            if (_detailHeader == null) return; // not built yet. 界面还没建。
            DebugxLogEntry e = _detailEntry;
            SetVisible(_detailHeader, e != null);
            SetVisible(_detailImgui, e != null);
            SetVisible(_detailHint, e == null);
            _detailHint.text = EditorText.DetailHint;
            _detailHint.style.color = DebugxConsoleStyle.SecondaryText;
            if (e == null) return;

            _detailIcon.image = IconFor(e.LogType);
            _detailIcon.tintColor = _detailIcon.image == _iconLog ? LogIconTint : Color.white;
            _detailTime.text = TimestampText(e);
            _detailFrame.text = EditorText.FrameOf.Format(FrameText(e));
            _detailTime.style.color = _detailFrame.style.color = DebugxConsoleStyle.SecondaryText;
            ShowDetailFrame();
            BindTags(_detailTags, e, false);
            bool hasSource = TryGetSource(e, out _detailTarget);
            SetVisible(_detailSource, hasSource);
            if (hasSource) _detailSource.text = _detailTarget.FilePath + ":" + _detailTarget.Line;
            _detailSource.style.color = DebugxConsoleStyle.Link;
            _detailCopy.text = EditorText.Copy;
        }

        // ---------- Internal calls 内部调用 ----------

        private bool _showInternalCalls; // the view option. “显示”里的选项。
        private bool _internalCallsOpen; // opened for the current log only. 只对当前这条日志展开。
        private int _foldedCalls; // frames without a source file that can be folded away; 0 when there is no such line. 能收起的无源文件帧数；不出现那一行时为 0。

        // "Rethrow as X: message" is no call: it names the exception around the one shown. “Rethrow as X: 消息” 不是调用：它写的是外层的异常。
        private static bool IsInternalCall(StackFrameInfo frame) =>
            !frame.HasSource && !frame.RawLine.StartsWith("Rethrow as ", System.StringComparison.Ordinal);

        // The frames the detail pane shows. Those without a source file (the engine, Debugx) are folded away, unless no frame has
        // one, as in most logs of a build: nothing would be left.
        // 详情里显示的帧。没有源文件的（引擎、Debugx 内部）收起；一帧源文件都没有时不收（打包程序的日志多半如此），否则什么都不剩。
        private static List<StackFrameInfo> DetailFrames(string stackTrace, bool internalCalls, out int folded)
        {
            List<StackFrameInfo> frames = StackTraceParser.Parse(stackTrace);
            frames.RemoveAll(f => f.HideInCallstack); // forwarders never show. 转发帧从不显示。
            folded = frames.Any(f => f.HasSource) ? frames.Count(IsInternalCall) : 0;
            if (folded > 0 && !internalCalls) frames.RemoveAll(IsInternalCall);
            return frames;
        }

        private void ToggleInternalCalls()
        {
            GUIUtility.keyboardControl = 0; // text being selected in is drawn from its own copy, which would stay the old one. 正在选字的文本框画的是自己的副本，不会跟着更新。
            _internalCallsOpen = !_internalCallsOpen;
            RebuildDetailText();
            _detailImgui.MarkDirtyRepaint();
        }

        private static GUIStyle s_linkStyle;

        private void DrawInternalCallsLine()
        {
            if (_foldedCalls == 0 || _showInternalCalls) return;
            if (s_linkStyle == null) s_linkStyle = new GUIStyle(EditorStyles.label);
            foreach (GUIStyleState state in new[] { s_linkStyle.normal, s_linkStyle.hover, s_linkStyle.active, s_linkStyle.focused })
                state.textColor = DebugxConsoleStyle.Link;
            string text = _internalCallsOpen ? (string)EditorText.HideInternalCalls : EditorText.MoreInternalCalls.Format(_foldedCalls);
            if (GUILayout.Button(text, s_linkStyle, GUILayout.ExpandWidth(false))) ToggleInternalCalls();
        }
    }
}

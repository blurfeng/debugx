using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — the detail pane of the selected log: a header with its time, tags, Copy and Hide, whose empty part
    /// drags the pane's edge, then the message and the stack trace as text (source navigation needs UnityEditor).
    /// 运行时 Console —— 选中日志的详情：标题行写时间与标签，带复制与收起，按住空白处可拖动上边缘；下面是消息与文本形式的堆栈
    /// （源码跳转需要 UnityEditor）。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        private VisualElement _body, _detailPane, _detailHeader, _stackContainer;
        private ScrollView _detailScroll;
        private Label _detailTime, _detailMessage;
        private LogTags _detailTags;
        private DebugxLogEntry _detailEntry;
        private bool _hasDetail;
        private bool _internalCallsOpen; // for the current log only. 只对当前这条日志。
        private float _detailShare; // of the panel's height, once the user dragged the edge; 0 before. 用户拖过上边缘后占面板高度的比例；没拖过为 0。

        private VisualElement BuildDetailArea()
        {
            _detailPane = new VisualElement { name = "debugx-detail" };
            _detailPane.style.flexShrink = 0;
            _detailPane.style.borderTopColor = _detailPane.style.borderLeftColor = DebugxRuntimeConsoleStyle.BorderColor;
            _detailPane.Add(BuildDetailHeader());
            _detailPane.Add(BuildDetailPane());
            return _detailPane;
        }

        private VisualElement BuildDetailHeader()
        {
            _detailHeader = new VisualElement { name = "debugx-detail-header" };
            _detailHeader.style.flexDirection = FlexDirection.Row;
            _detailHeader.style.alignItems = Align.Center;
            _detailHeader.style.flexShrink = 0;
            _detailHeader.style.paddingLeft = 6;
            _detailHeader.style.backgroundColor = DebugxRuntimeConsoleStyle.ToolbarBg;

            _detailTime = new Label();
            _detailTime.style.color = DebugxRuntimeConsoleStyle.HintColor;
            _detailTime.style.marginRight = 6;
            _detailTime.style.flexShrink = 0;
            _detailHeader.Add(_detailTime);
            _detailHeader.Add(_detailTags = new LogTags(this, () => _detailEntry));
            _detailHeader.Add(new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1 } });

            Button copy = null;
            copy = MakeButton("Copy", () =>
            {
                CopyEntries(GetSelectedEntries(), withStack: true);
                Flash(copy, "Copied");
            }, "debugx-detail-copy");
            _detailHeader.Add(copy);
            _detailHeader.Add(MakeButton("Hide", ClearListSelection, "debugx-detail-hide"));

            float height = 0;
            _detailHeader.AddManipulator(new Dragger(
                () => height = _detailPane.layout.height,
                delta =>
                {
                    if (DetailAtTheSide) return;
                    _detailShare = ClampDetailHeight(height - delta.y) / _panelHeight;
                    ApplyDetailLayout();
                },
                SaveViewPrefs));
            return _detailHeader;
        }

        private VisualElement BuildDetailPane()
        {
            var scroll = _detailScroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.flexBasis = 0;
            scroll.style.backgroundColor = DebugxRuntimeConsoleStyle.DetailBg;
            // Gentler wheel step: UI Toolkit's default scrolls this small pane too far per notch. 更平缓的滚轮步长：UI Toolkit 默认每格把这块小面板滚太多。
            scroll.mouseWheelScrollSize = DebugxRuntimeConsoleStyle.DetailWheelScrollSize;

            _detailMessage = new Label { enableRichText = true, parseEscapeSequences = false };
            _detailMessage.style.whiteSpace = WhiteSpace.Normal;
            _detailMessage.style.color = DebugxRuntimeConsoleStyle.TextColor;
            _detailMessage.style.paddingLeft = _detailMessage.style.paddingRight = 6;
            _detailMessage.style.paddingTop = 4;

            _stackContainer = new VisualElement();
            _stackContainer.style.paddingLeft = _stackContainer.style.paddingRight = 6;
            _stackContainer.style.paddingTop = _stackContainer.style.paddingBottom = 4;

            scroll.Add(_detailMessage);
            scroll.Add(_stackContainer);
            return scroll;
        }

        private void UpdateDetail(DebugxLogEntry e)
        {
            if (_stackContainer == null) return;
            if (e != _detailEntry)
            {
                _internalCallsOpen = false;
                _detailScroll.scrollOffset = Vector2.zero;
            }
            _detailEntry = e;
            _hasDetail = e != null;
            _stackContainer.Clear();
            ApplyDetailLayout();
            if (e == null)
            {
                _detailMessage.text = string.Empty;
                return;
            }

            UpdateDetailHeader();
            _detailMessage.text = ApplySearchHighlight(ConsoleTextUtil.Truncate(
                ConsoleTextUtil.ShownText(e, true, true, true, ConsoleTextUtil.DetailTextMaxLength), ConsoleTextUtil.DetailTextMaxLength));

            List<StackFrameInfo> frames = StackTraceParser.Parse(e.StackTrace);
            frames.RemoveAll(f => f.HideInCallstack); // [HideInCallstack] forwarder frames are always dropped. [HideInCallstack] 转发帧始终剔除。
            // Frames without a source file (the engine, Debugx) are folded away, as in the Editor Console, unless no frame has one,
            // as in most logs of a build: nothing would be left.
            // 没有源文件的帧（引擎、Debugx 内部）收起，与 Editor 版一致；一帧源文件都没有时不收（打包程序的日志多半如此），否则什么都不剩。
            int folded = frames.Exists(f => f.HasSource) ? frames.FindAll(IsInternalCall).Count : 0;
            if (folded > 0 && !_internalCallsOpen) frames.RemoveAll(IsInternalCall);
            foreach (StackFrameInfo frame in frames)
            {
                Label line = MakeText(frame.RawLine);
                line.style.whiteSpace = WhiteSpace.Normal;
                line.style.paddingTop = 1;
                line.style.paddingBottom = 1;
                _stackContainer.Add(line);
            }
            if (folded == 0) return;

            Button more = MakeButton(_internalCallsOpen ? "Hide internal calls" : $"{folded} more internal calls", () =>
            {
                _internalCallsOpen = !_internalCallsOpen;
                UpdateDetail(_detailEntry);
            }, "debugx-internal-calls");
            more.style.backgroundColor = Color.clear;
            more.style.color = DebugxRuntimeConsoleStyle.LinkColor;
            more.style.alignSelf = Align.FlexStart;
            SetMargin(more, 0);
            more.style.paddingLeft = 3;
            _stackContainer.Add(more);
        }

        // "Rethrow as X: message" is no call: it names the exception around the one shown. “Rethrow as X: 消息” 不是调用：它写的是外层的异常。
        private static bool IsInternalCall(StackFrameInfo frame) =>
            !frame.HasSource && !frame.RawLine.StartsWith("Rethrow as ", StringComparison.Ordinal);

        private void UpdateDetailHeader()
        {
            if (_detailHeader == null || _detailEntry == null) return;
            string time = ConsoleTextUtil.FormatTime(_detailEntry.Timestamp);
            _detailTime.text = _wide && _detailEntry.FrameCount >= 0 ? $"{time}  frame {_detailEntry.FrameCount}" : time;
            _detailTags.Bind(_detailEntry, false);
        }

        // ---------- Where the pane goes 详情放在哪 ----------

        // A short panel (a phone in landscape) keeps its rows: the pane takes width instead of height.
        // 矮面板（手机横屏）要保住列表的行数：详情占宽度而不是高度。
        private bool DetailAtTheSide =>
            _panelHeight < DebugxRuntimeConsoleStyle.ShortPanelHeight && _panelWidth >= DebugxRuntimeConsoleStyle.TwoRowsWidth;

        // Leaves the list three rows. 给列表留三行。
        private float ClampDetailHeight(float height)
        {
            float most = _body.layout.height - 3 * DebugxRuntimeConsoleStyle.ListItemHeight;
            return Mathf.Max(DebugxRuntimeConsoleStyle.DetailMinHeight, Mathf.Min(height, most));
        }

        // Without a selected log there is no pane, and the list has all the room. 没有选中日志就没有详情，地方全给列表。
        private void ApplyDetailLayout()
        {
            if (_detailPane == null) return;
            Show(_detailPane, _hasDetail);
            if (!_hasDetail || !(_panelHeight > 0f) || !(_body.layout.height > 0f)) return;

            bool side = DetailAtTheSide;
            _body.style.flexDirection = side ? FlexDirection.Row : FlexDirection.Column;
            _detailPane.style.borderTopWidth = side ? 0 : 1;
            _detailPane.style.borderLeftWidth = side ? 1 : 0;
            if (side)
            {
                _detailPane.style.width = Length.Percent(DebugxRuntimeConsoleStyle.DetailWidthPercent);
                _detailPane.style.height = StyleKeyword.Auto;
                return;
            }
            float share = _detailShare > 0f ? _detailShare
                : _wide ? DebugxRuntimeConsoleStyle.DetailShareWide : DebugxRuntimeConsoleStyle.DetailShareNarrow;
            _detailPane.style.width = StyleKeyword.Auto;
            _detailPane.style.height = ClampDetailHeight(share * _panelHeight);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
// The Device classes, so the Editor's Device Simulator can stand in for a phone. 用 Device 下的类，编辑器的 Device Simulator 才能模拟手机。
using Screen = UnityEngine.Device.Screen;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — what makes it usable on small screens: the safe area, maximize / restore, the narrow toolbar and the
    /// short detail pane, the error count on the floating button and the "+N" button for logs that arrived below.
    /// 运行时 Console —— 小屏上可用所需的部分：安全区、最大化 ／ 还原、窄屏工具栏与矮面板的详情、悬浮按钮上的错误数，
    /// 以及下方新日志的 “+N” 按钮。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        private VisualElement _safeRoot; // holds the floating button and the panel. 悬浮按钮与面板的容器。
        private Rect _safeArea;
        private Vector2 _screenSize;

        private bool _maximized;
        private VisualElement _maximizeIconBack, _maximizeIconFront;

        private float _panelWidth, _cornerWidth;
        private bool _narrow, _short, _compact, _moreOpen, _hasDetail;
        private VisualElement _toolbarTitle, _countGroup, _detailPane, _detailDivider, _detailClose;
        private Button _moreButton;
        // What "More" holds on a narrow panel. 窄面板上收进 “More” 的控件。
        private readonly List<VisualElement> _extras = new List<VisualElement>();

        private Label _openErrorLabel;
        private int _newErrors, _shownErrors; // errors since the panel was last open. 面板关着期间的错误数。

        private Button _newBelowButton;
        private int _newBelow, _shownNewBelow;
        private long _seenSequence; // newest entry the list had while it was at the bottom. 列表在底部时已有的最新一条。

        private static void Show(VisualElement element, bool show)
        {
            if (element != null) element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------- Safe area 安全区 ----------

        private void UpdateSafeArea()
        {
            Rect safe = Screen.safeArea;
            var screen = new Vector2(Screen.width, Screen.height);
            if (safe == _safeArea && screen == _screenSize) return;

            _safeArea = safe;
            _screenSize = screen;
            ApplySafeArea(safe, screen);
        }

        // In percent of the screen, so the panel's scale needs no conversion. Screen.safeArea starts at the bottom left.
        // 按屏幕的百分比设置，不必换算面板缩放。Screen.safeArea 的原点在左下角。
        private void ApplySafeArea(Rect safe, Vector2 screen)
        {
            if (screen.x <= 0f || screen.y <= 0f) return;
            _safeRoot.style.left = Length.Percent(safe.xMin / screen.x * 100f);
            _safeRoot.style.right = Length.Percent((screen.x - safe.xMax) / screen.x * 100f);
            _safeRoot.style.top = Length.Percent((screen.y - safe.yMax) / screen.y * 100f);
            _safeRoot.style.bottom = Length.Percent(safe.yMin / screen.y * 100f);
        }

        // ---------- Maximize 最大化 ----------

        private Button BuildMaximizeButton()
        {
            var button = new Button(ToggleMaximized) { name = "debugx-maximize" };
            StyleToolbarButton(button);
            button.style.paddingLeft = 0;
            button.style.paddingRight = 0;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            MakeSquare(button);

            // Drawn with borders: the runtime default font may have no window glyphs.
            // 用边框画出来：运行时默认字体不一定有窗口符号。
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.style.width = 11;
            icon.style.height = 11;
            _maximizeIconBack = BuildWindowOutline();
            _maximizeIconBack.style.right = 0;
            _maximizeIconBack.style.top = 0;
            _maximizeIconFront = BuildWindowOutline();
            _maximizeIconFront.style.left = 0;
            _maximizeIconFront.style.bottom = 0;
            _maximizeIconFront.style.backgroundColor = DebugxRuntimeConsoleStyle.ButtonBg;
            icon.Add(_maximizeIconBack);
            icon.Add(_maximizeIconFront);
            button.Add(icon);
            return button;
        }

        private static VisualElement BuildWindowOutline()
        {
            var outline = new VisualElement { pickingMode = PickingMode.Ignore };
            outline.style.position = Position.Absolute;
            SetBorder(outline, DebugxRuntimeConsoleStyle.TextColor, 1);
            return outline;
        }

        private void ToggleMaximized()
        {
            _maximized = !_maximized;
            // Saved only on a click, so the platform's default holds until the user chooses.
            // 只在点击时保存，用户没选过之前一直按平台默认值。
            PrefSetBool(PrefPrefix + "Maximized", _maximized);
            ApplyMaximized();
        }

        // Maximized fills the safe area; restored is two thirds of it. 最大化占满安全区；还原占其 66%。
        private void ApplyMaximized()
        {
            float margin = _maximized ? 0f : 8f;
            _panelRoot.style.left = margin;
            _panelRoot.style.top = margin;
            _panelRoot.style.width = Length.Percent(_maximized ? 100f : 66f);
            _panelRoot.style.height = Length.Percent(_maximized ? 100f : 66f);

            // One window: maximize. Two overlapping ones: restore. 一个方框是“最大化”，两个叠着的是“还原”。
            float size = _maximized ? 8f : 11f;
            _maximizeIconFront.style.width = size;
            _maximizeIconFront.style.height = size;
            _maximizeIconBack.style.width = 8f;
            _maximizeIconBack.style.height = 8f;
            Show(_maximizeIconBack, _maximized);
        }

        // ---------- Narrow and short panels 窄面板与矮面板 ----------

        private void OnPanelGeometryChanged(GeometryChangedEvent evt)
        {
            Rect rect = evt.newRect;
            if (!(rect.width > 0f && rect.height > 0f)) return; // hidden. 隐藏中。

            // A popup placed for the old size may now be outside the panel. 按旧尺寸摆放的弹层可能已在面板外。
            SetMemberPopup(false);
            SetSourcePopup(false);

            _panelWidth = rect.width;
            _narrow = rect.width < DebugxRuntimeConsoleStyle.NarrowPanelWidth;
            _short = rect.height < DebugxRuntimeConsoleStyle.ShortPanelHeight;
            _compact = _narrow || _short;
            ApplyToolbarLayout();
            ApplyDetailVisibility();
        }

        private void ToggleMore()
        {
            _moreOpen = !_moreOpen;
            SetMemberPopup(false); // their buttons may be going away. 它们的按钮可能要收起了。
            SetSourcePopup(false);
            ApplyToolbarLayout();
        }

        private void ApplyToolbarLayout()
        {
            Show(_toolbarTitle, !_narrow);
            Show(_moreButton, _narrow);
            foreach (VisualElement element in _extras) Show(element, !_narrow || _moreOpen);

            // Maximize and Close (×) overlay the top-right corner; keep the toolbar out from under them.
            // 最大化与关闭（×）盖在右上角，工具栏不能钻到它们下面。
            float reserve = _cornerWidth + 4f;
            VisualElement bar = _countGroup.parent;
            bar.style.paddingRight = reserve;

            // Too narrow for the counts to share the first row (portrait phones): they take a row of their own, which may
            // run under the corner buttons' column. 窄到计数和常用按钮排不下一行（手机竖屏）时，计数单独一行，该行不必给右上角让位。
            bool ownRow = _narrow && _panelWidth < DebugxRuntimeConsoleStyle.CountsOwnRowWidth;
            _countGroup.style.width = ownRow ? _panelWidth - 10f : StyleKeyword.Auto; // a set width, so it can wrap inside. 定宽，组内才能换行。
            _countGroup.style.marginRight = ownRow ? 4f - reserve : 0f;
            // Only then: a wrapping group on a shared row can break apart while there is still room.
            // 只在这时换行：与别的控件同行时，可换行的组在还有空间时也可能被拆开。
            _countGroup.style.flexWrap = ownRow ? Wrap.Wrap : Wrap.NoWrap;

            // Narrow: the counts and "More" come before what it reveals. Wide: the counts are last.
            // 窄：计数与 “More” 在展开内容之前。宽：计数在最后。
            if (!_narrow) _countGroup.BringToFront();
            else if (ownRow) _countGroup.PlaceInFront(_moreButton);
            else _countGroup.PlaceBehind(_moreButton);
        }

        // On a small (short or narrow) panel the empty detail pane gives its height to the list, and a close button brings
        // that back: a full list has no empty area to tap.
        // 小面板（矮或窄）上没有选中时详情的高度让给列表；关闭按钮用来收回详情——列表满时没有空白处可点。
        private void ApplyDetailVisibility()
        {
            if (_detailPane == null) return;
            bool show = !_compact || _hasDetail;
            _detailPane.style.height = Length.Percent(_short
                ? DebugxRuntimeConsoleStyle.ShortDetailPaneHeightPercent
                : DebugxRuntimeConsoleStyle.DetailPaneHeightPercent);
            Show(_detailPane, show);
            Show(_detailDivider, show);
            Show(_detailClose, _compact && _hasDetail);
            _detailMessage.style.paddingRight = _compact ? 46 : 6; // keep the text out from under the close button. 文字避开关闭按钮。
            _detailMessage.style.paddingTop = _short ? 2 : 6; // every line counts when short. 矮面板上行行要紧。
            _stackContainer.style.paddingTop = _short ? 2 : 6;
        }

        // ---------- Error count and "+N" 错误数与 “+N” ----------

        // Runs for every captured log, including the ones from before the UI was built.
        // 每条采集到的日志都会经过这里，包括界面建好之前的。
        private void CountNewEntry(DebugxLogEntry e)
        {
            if (!_visible && LogStatistics.SeverityOf(e.LogType) == LogSeverity.Error) _newErrors++;
            if (!_stickToBottom && _store.Filter.IsVisible(e)) _newBelow++;
        }

        // The list is not rebuilt while scrolled up, so this counts from the buffer. 列表上翻时不重建，故从缓冲里数。
        private void RecountNewBelow()
        {
            _newBelow = 0;
            LogRingBuffer buffer = _store.Buffer;
            for (int i = 0; i < buffer.Count; i++)
                if (buffer[i].SequenceId > _seenSequence && _store.Filter.IsVisible(buffer[i])) _newBelow++;
        }

        private VisualElement BuildNewBelowButton()
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.position = Position.Absolute;
            row.style.left = 0;
            row.style.right = 0;
            row.style.bottom = 4;
            row.style.alignItems = Align.Center;

            _newBelowButton = new Button(() =>
            {
                _stickToBottom = true;
                ForceRefresh();
            }) { name = "debugx-new-below" };
            StyleToolbarButton(_newBelowButton);
            _newBelowButton.style.paddingLeft = 14;
            _newBelowButton.style.paddingRight = 14;
            SetBorder(_newBelowButton, DebugxRuntimeConsoleStyle.TextColor, 1);
            Show(_newBelowButton, false);
            _shownNewBelow = 0;
            row.Add(_newBelowButton);
            return row;
        }

        // Once a frame; writes only when a number changes, so a log flood costs no more than a quiet frame.
        // 每帧一次；数字变化时才写，日志刷屏时的开销与平时一样。
        private void UpdateBadges()
        {
            if (_newErrors != _shownErrors)
            {
                _shownErrors = _newErrors;
                _openErrorLabel.text = ConsoleListUtil.CountText(_newErrors);
                Show(_openErrorLabel, _newErrors > 0);
                _openButton.style.backgroundColor = _newErrors > 0
                    ? DebugxRuntimeConsoleStyle.OpenButtonErrorBg
                    : DebugxRuntimeConsoleStyle.OpenButtonBg;
            }

            int below = !_stickToBottom && ListCanScroll() ? _newBelow : 0;
            if (below != _shownNewBelow)
            {
                _shownNewBelow = below;
                _newBelowButton.text = "+" + ConsoleListUtil.CountText(below);
                Show(_newBelowButton, below > 0);
            }
        }
    }
}

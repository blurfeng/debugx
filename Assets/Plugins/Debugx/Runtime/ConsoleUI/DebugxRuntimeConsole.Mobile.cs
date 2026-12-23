using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
// The Device classes, so the Editor's Device Simulator can stand in for a phone. 用 Device 下的类，编辑器的 Device Simulator 才能模拟手机。
using Screen = UnityEngine.Device.Screen;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — how the panel fits its screen: the safe area, maximize / restore, moving and resizing it on a desktop,
    /// the toolbar's rows, the error count on the floating button and the "+N" button for logs that arrived below.
    /// 运行时 Console —— 面板怎么适应屏幕：安全区、最大化 ／ 还原、桌面上的移动与缩放、工具栏怎么分行、悬浮按钮上的错误数，
    /// 以及下方新日志的 “+N” 按钮。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        private VisualElement _safeRoot; // holds the floating button and the panel. 悬浮按钮与面板的容器。
        private Rect _safeArea;
        private Vector2 _screenSize;

        private bool _maximized;
        private VisualElement _maximizeIconBack, _maximizeIconFront, _resizeCorner;
        // Where the user put the panel, as shares of the safe area; width 0 until they move or resize it.
        // 用户把面板放在哪，按占安全区的比例；移动或缩放之前宽度为 0。
        private Rect _placed;

        private float _panelWidth, _panelHeight;
        private bool _wide;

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

        private static bool OnPhone => UnityEngine.Device.Application.isMobilePlatform;

        private Button BuildMaximizeButton()
        {
            Button button = MakeButton(null, ToggleMaximized, "debugx-maximize");
            button.style.paddingLeft = button.style.paddingRight = 0;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;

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

        private void ApplyMaximized()
        {
            ApplyPlacement();
            Show(_handle, !_maximized && !OnPhone);
            Show(_resizeCorner, !_maximized && !OnPhone);
            _panelRoot.EnableInClassList("debugx-resizable", !_maximized && !OnPhone);

            // One window: maximize. Two overlapping ones: restore. 一个方框是“最大化”，两个叠着的是“还原”。
            float size = _maximized ? 8f : 11f;
            _maximizeIconFront.style.width = size;
            _maximizeIconFront.style.height = size;
            _maximizeIconBack.style.width = 8f;
            _maximizeIconBack.style.height = 8f;
            Show(_maximizeIconBack, _maximized);
        }

        // ---------- Moving and resizing 移动与缩放 ----------

        // Maximized fills the safe area. Restored is two thirds of it, or what the user made it: at least MinPanelWidth x
        // MinPanelHeight as far as it fits, and always inside, so the handle stays in reach after the resolution changed.
        // 最大化占满安全区。还原占其 66%，或用户调成的大小：放得下时不小于 MinPanelWidth × MinPanelHeight，而且始终在安全区里，
        // 分辨率变了之后把手仍够得着。
        private Rect PanelRect()
        {
            float w = _safeRoot.layout.width, h = _safeRoot.layout.height;
            if (_maximized) return new Rect(0, 0, w, h);
            Rect share = _placed.width > 0f ? _placed : new Rect(8f / w, 8f / h, 0.66f, 0.66f);
            float width = Mathf.Min(w, Mathf.Max(DebugxRuntimeConsoleStyle.MinPanelWidth, share.width * w));
            float height = Mathf.Min(h, Mathf.Max(DebugxRuntimeConsoleStyle.MinPanelHeight, share.height * h));
            return new Rect(Mathf.Clamp(share.x * w, 0f, w - width), Mathf.Clamp(share.y * h, 0f, h - height), width, height);
        }

        private void ApplyPlacement()
        {
            if (_panelRoot == null || !(_safeRoot.layout.width > 0f && _safeRoot.layout.height > 0f)) return; // comes back with the first layout. 首次布局后会再来。
            Rect rect = PanelRect();
            _panelRoot.style.left = rect.x;
            _panelRoot.style.top = rect.y;
            _panelRoot.style.width = rect.width;
            _panelRoot.style.height = rect.height;
        }

        private void PlacePanel(float x, float y, float width, float height)
        {
            float w = _safeRoot.layout.width, h = _safeRoot.layout.height;
            _placed = new Rect(x / w, y / h, Mathf.Max(1f, width) / w, height / h); // a width of 0 or less means "not placed". 宽度不大于 0 表示“没有摆放过”。
            Rect rect = PanelRect(); // kept inside, and what is saved is where it is. 收回安全区内，保存的就是实际的位置。
            _placed = new Rect(rect.x / w, rect.y / h, rect.width / w, rect.height / h);
            ApplyPlacement();
        }

        private VisualElement BuildMoveHandle()
        {
            _handle = new VisualElement { name = "debugx-handle" };
            _handle.style.flexDirection = FlexDirection.Row;
            _handle.style.alignItems = Align.Center;
            _handle.style.alignSelf = Align.Stretch;
            _handle.style.flexShrink = 0;
            _handle.style.paddingLeft = _handle.style.paddingRight = 6;

            var grip = new VisualElement { pickingMode = PickingMode.Ignore };
            grip.style.width = 9;
            grip.style.height = 8;
            grip.style.justifyContent = Justify.SpaceBetween;
            for (int i = 0; i < 3; i++)
                grip.Add(new VisualElement { pickingMode = PickingMode.Ignore, style = { height = 1, backgroundColor = DebugxRuntimeConsoleStyle.HintColor } });
            _handle.Add(grip);

            Label text = MakeText("Debugx");
            text.pickingMode = PickingMode.Ignore;
            text.style.color = DebugxRuntimeConsoleStyle.HintColor;
            text.style.marginLeft = 5;
            _handle.Add(_handleText = text);

            Rect from = default;
            _handle.AddManipulator(new Dragger(() => from = PanelRect(),
                delta => PlacePanel(from.x + delta.x, from.y + delta.y, from.width, from.height), SaveViewPrefs));
            return _handle;
        }

        private VisualElement BuildResizeCorner()
        {
            _resizeCorner = new VisualElement { name = "debugx-resize" };
            _resizeCorner.style.position = Position.Absolute;
            _resizeCorner.style.right = _resizeCorner.style.bottom = 0;
            _resizeCorner.style.width = _resizeCorner.style.height = 16;
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.style.position = Position.Absolute;
            mark.style.right = mark.style.bottom = 3;
            mark.style.width = mark.style.height = 8;
            mark.style.borderRightWidth = mark.style.borderBottomWidth = 2;
            mark.style.borderRightColor = mark.style.borderBottomColor = DebugxRuntimeConsoleStyle.HintColor;
            _resizeCorner.Add(mark);

            Rect from = default;
            _resizeCorner.AddManipulator(new Dragger(() => from = PanelRect(), delta => PlacePanel(from.x, from.y,
                Mathf.Min(from.width + delta.x, _safeRoot.layout.width - from.x),
                Mathf.Min(from.height + delta.y, _safeRoot.layout.height - from.y)), SaveViewPrefs));
            return _resizeCorner;
        }

        // Follows a pointer from press to release. The pointer is captured, so leaving the element or the panel doesn't end it.
        // 从按下到松开一直跟着指针。指针被捕获，移出元素或面板也不会中断。
        private sealed class Dragger : PointerManipulator
        {
            private readonly Action _start, _end;
            private readonly Action<Vector2> _move; // the distance from where it was pressed. 离按下处的距离。
            private int _pointer = -1;
            private Vector2 _from;

            public Dragger(Action start, Action<Vector2> move, Action end)
            {
                _start = start;
                _move = move;
                _end = end;
            }

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(OnDown);
                target.RegisterCallback<PointerMoveEvent>(OnMove);
                target.RegisterCallback<PointerUpEvent>(OnUp);
                target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(OnDown);
                target.UnregisterCallback<PointerMoveEvent>(OnMove);
                target.UnregisterCallback<PointerUpEvent>(OnUp);
                target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            }

            private void OnDown(PointerDownEvent evt)
            {
                if (!evt.isPrimary || evt.button > 0) return;
                End(); // the release of the last one was never heard of. 上一次的松开没有收到。
                _pointer = evt.pointerId;
                _from = evt.position;
                _start();
                target.CapturePointer(_pointer);
                evt.StopPropagation();
            }

            private void OnMove(PointerMoveEvent evt)
            {
                if (evt.pointerId == _pointer) _move((Vector2)evt.position - _from);
            }

            private void OnUp(PointerUpEvent evt)
            {
                if (evt.pointerId != _pointer) return;
                target.ReleasePointer(_pointer);
                End();
            }

            private void OnCaptureOut(PointerCaptureOutEvent evt)
            {
                if (evt.pointerId == _pointer) End();
            }

            private void End()
            {
                if (_pointer < 0) return;
                _pointer = -1;
                _end();
            }
        }

        // ---------- Layout 布局 ----------

        private void OnPanelGeometryChanged(GeometryChangedEvent evt)
        {
            Rect rect = evt.newRect;
            if (!(rect.width > 0f && rect.height > 0f)) return; // hidden. 隐藏中。
            if (rect.width == _panelWidth && rect.height == _panelHeight) return; // only moved. 只是移动了。

            // A popup placed for the old size may now be outside the panel. 按旧尺寸摆放的弹层可能已在面板外。
            ClosePopup();

            bool time = TimeColumn;
            _panelWidth = rect.width;
            _panelHeight = rect.height;
            _wide = rect.width >= DebugxRuntimeConsoleStyle.WidePanelWidth;
            _buttonHeight = OnPhone || !_wide ? DebugxRuntimeConsoleStyle.TouchButtonHeight : DebugxRuntimeConsoleStyle.ButtonHeight;
            foreach (VisualElement button in _panelRoot.Query(className: ButtonClass).ToList()) button.style.height = _buttonHeight;
            _searchField.style.height = _maximizeButton.style.width = _closeButton.style.width = _buttonHeight;

            ApplyToolbarLayout();
            UpdateButtonStates();
            UpdateDetailHeader();
            ApplyDetailLayout();
            if (time == TimeColumn) return;
            _rowLook++;
            _listView.RefreshItems();
        }

        // One row, or two when it is narrow; the search box gives way first, then gets a row of its own. Depends on the
        // controls' own widths only, never on where they are, so it settles.
        // 一行，窄的时候两行；先由搜索框让出宽度，再让它单独占一行。只看各控件自己的宽度，不看它们现在在哪，所以不会来回变。
        private void ApplyToolbarLayout()
        {
            if (!(_panelWidth > 0f) || _clearButton.text != ClearText) return; // "Hold to clear" is wider, for a moment. “Hold to clear” 只是暂时变宽。
            Show(_handleText, _wide);
            Show(_collapseButton, _wide);
            Show(_regexButton, _wide);
            Show(_caseButton, _wide);
            Show(_stackButton, _wide);

            VisualElement clear = _clearButton.parent;
            var search = new VisualElement[] { _searchField, _regexButton, _caseButton, _stackButton };
            var rest = new[] { _handle, clear, _collapseButton, _memberButton, _countGroup, _moreButton, _maximizeButton, _closeButton };
            float available = _panelWidth - 4f; // borders and padding. 边框与内边距。
            bool narrow = _panelWidth < DebugxRuntimeConsoleStyle.TwoRowsWidth;
            bool twoRows = narrow || WidthOf(rest) > available;
            _moreButton.text = narrow ? "\u2022\u2022\u2022" : "More"; // •••. Not by twoRows, which its width decides. 不能看 twoRows，它的宽度会影响 twoRows。

            float beside = WidthOf(search.Skip(1)) + WidthOf(twoRows ? new[] { clear, _memberButton, _moreButton } : rest);
            bool searchRow = available - beside - 4f < DebugxRuntimeConsoleStyle.SearchMinWidth;
            Show(_toolbarBreak, twoRows);
            Show(_searchBreak, searchRow);
            Show(_spacer, twoRows || searchRow);

            var order = new List<VisualElement>();
            if (twoRows) order.AddRange(new[] { _handle, _countGroup, _spacer, _maximizeButton, _closeButton, _toolbarBreak, clear, _collapseButton });
            else order.AddRange(new[] { _handle, clear, _collapseButton });
            if (!searchRow) order.AddRange(search);
            order.AddRange(twoRows ? new VisualElement[] { _memberButton, _moreButton }
                : new[] { _memberButton, _countGroup, _moreButton, _spacer, _maximizeButton, _closeButton, _toolbarBreak });
            order.Add(_searchBreak);
            if (searchRow) order.AddRange(search);
            Arrange(order);
        }

        // Moves the others around the search box, never the box itself: that would take its focus and close the soft keyboard.
        // 挪动别的控件，不动搜索框自己：动它会丢掉焦点、收起软键盘。
        private void Arrange(List<VisualElement> order)
        {
            for (int i = 0; i < order.Count; i++)
            {
                if (order[i] == _searchField)
                    while (_toolbar[i] != _searchField) _toolbar[i].BringToFront();
                else if (_toolbar[i] != order[i]) _toolbar.Insert(i, order[i]);
            }
        }

        private static float WidthOf(IEnumerable<VisualElement> elements)
        {
            float width = 0f;
            foreach (VisualElement e in elements)
                if (e.style.display != DisplayStyle.None && e.layout.width > 0f)
                    width += e.layout.width + e.resolvedStyle.marginLeft + e.resolvedStyle.marginRight;
            return width;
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
            StyleButton(_newBelowButton);
            _newBelowButton.style.paddingLeft = 14;
            _newBelowButton.style.paddingRight = 14;
            _newBelowButton.style.backgroundColor = DebugxRuntimeConsoleStyle.ActiveButtonBg;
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

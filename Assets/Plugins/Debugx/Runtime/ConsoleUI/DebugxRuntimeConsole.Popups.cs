using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — the popup under the toolbar. There is one, which shows Members, More or Settings; a transparent layer
    /// under it covers the whole screen, so that a press outside only closes it: neither the Console nor the game gets that press.
    /// 运行时 Console —— 工具栏下面的弹层。只有一个，显示 Members、More 或 Settings；它下面有一层铺满屏幕的透明遮罩，点外面的那一下只用来
    /// 关掉它，Console 与游戏都收不到。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        private enum PopupKind { None, Members, More, Settings }

        private const float PopupWidth = 280f;
        private const float MinPopupHeight = 200f;

        private PopupKind _popupKind;
        private VisualElement _popupScrim, _popup;
        private Label _popupTitle;
        private ScrollView _popupContent;

        private void BuildPopup(VisualElement root)
        {
            _popupKind = PopupKind.None;

            // Closes on release, not on press: a finger's release would otherwise reach the row underneath.
            // 松开时才关，不是按下时：否则手指松开的那一下会落到下面的行上。
            _popupScrim = new VisualElement { name = "debugx-popup-scrim" };
            Stretch(_popupScrim);
            _popupScrim.AddManipulator(new Clickable(ClosePopup));
            Show(_popupScrim, false);
            root.Add(_popupScrim);

            _popup = new VisualElement { name = "debugx-popup" };
            _popup.style.position = Position.Absolute;
            _popup.style.backgroundColor = DebugxRuntimeConsoleStyle.PopupBg;
            _popup.style.overflow = Overflow.Hidden;
            SetBorder(_popup, DebugxRuntimeConsoleStyle.PopupBorder, 1);
            Show(_popup, false);

            VisualElement header = MakePopupRow();
            _popupTitle = MakeText(null);
            _popupTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _popupTitle.style.flexGrow = 1;
            header.Add(_popupTitle);
            header.Add(MakeButton("Done", ClosePopup, "debugx-popup-done"));
            _popup.Add(header);

            _popupContent = new ScrollView(ScrollViewMode.Vertical);
            _popupContent.style.flexShrink = 1;
            _popup.Add(_popupContent);
            root.Add(_popup);
        }

        private void ClosePopup() => OpenPopup(PopupKind.None);

        private void ToggleMore() => OpenPopup(_popupKind == PopupKind.None ? PopupKind.More : PopupKind.None);

        // PopupKind.None closes it. PopupKind.None 表示关掉。
        private void OpenPopup(PopupKind kind)
        {
            if (_popup == null || kind == _popupKind) return;
            _popupKind = kind;
            Show(_popupScrim, kind != PopupKind.None);
            Show(_popup, kind != PopupKind.None);
            _popupContent.Clear();
            if (kind == PopupKind.None) return;

            foreach (VisualElement button in _popup.Query(className: ButtonClass).ToList()) button.style.height = _buttonHeight;
            _popupContent.scrollOffset = Vector2.zero;
            switch (kind)
            {
                case PopupKind.Members: _popupTitle.text = "Show members"; FillMembers(_popupContent.contentContainer); break;
                case PopupKind.More: _popupTitle.text = "More"; FillMore(_popupContent.contentContainer); break;
                default: _popupTitle.text = "Printing & settings"; FillSettings(_popupContent.contentContainer); break;
            }
            PlacePopup(kind == PopupKind.Members ? _memberButton : _moreButton);
        }

        // Under the toolbar, below its button, within the panel's sides. On a very short panel it may reach below the panel, but
        // never out of the safe area.
        // 放在工具栏下面、按钮的下方，不超出面板左右两边。面板很矮时可以伸到面板下方，但不会超出安全区。
        private void PlacePopup(VisualElement button)
        {
            Rect panel = _panelRoot.worldBound, safe = _safeRoot.worldBound;
            if (float.IsNaN(panel.x) || panel.width <= 0f) return; // layout not resolved yet. 布局尚未解析。

            float width = panel.width < DebugxRuntimeConsoleStyle.TwoRowsWidth ? panel.width - 8f : PopupWidth;
            float bottom = Mathf.Min(safe.yMax, Mathf.Max(panel.yMax, _toolbar.worldBound.yMax + MinPopupHeight)) - 4f;
            float top = Mathf.Min(_toolbar.worldBound.yMax, Mathf.Max(safe.yMin, bottom - MinPopupHeight));
            Vector2 origin = _uiRoot.worldBound.position;
            _popup.style.left = Mathf.Clamp(button.worldBound.x, panel.x + 4f, panel.xMax - width - 4f) - origin.x;
            _popup.style.top = top - origin.y;
            _popup.style.width = width;
            _popup.style.maxHeight = bottom - top;
        }

        private static VisualElement MakePopupRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            row.style.minHeight = DebugxRuntimeConsoleStyle.PopupRowHeight;
            row.style.paddingLeft = 8;
            row.style.paddingRight = 2;
            return row;
        }

        private static Label MakePopupTitle(string text)
        {
            Label title = MakeText(text);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginTop = 6;
            title.style.paddingLeft = 8;
            return title;
        }

        private static Label MakeNote(string text)
        {
            Label note = MakeText(text);
            note.style.color = DebugxRuntimeConsoleStyle.HintColor;
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.paddingLeft = note.style.paddingRight = 8;
            note.style.paddingBottom = 4;
            return note;
        }

        // ---------- More ----------

        private void FillMore(VisualElement list)
        {
            // On a wide panel these are in the toolbar. 宽面板上这几项在工具栏里。
            if (!_wide) list.Add(MakeCheck("Collapse", _store.CollapseMode != LogCollapser.Mode.Off, SetCollapse));
            list.Add(MakeCheck("Show time", _showTimestamp, on =>
            {
                _showTimestamp = on;
                _rowLook++;
                _listView.RefreshItems();
            }));

            VisualElement network = MakePopupRow();
            Label title = MakeText("Network");
            title.style.flexGrow = 1;
            network.Add(title);
            var modes = new[] { NetTagFilterMode.All, NetTagFilterMode.Server, NetTagFilterMode.Client };
            foreach (NetTagFilterMode mode in modes)
            {
                Button button = MakeButton(mode.ToString(), null, "debugx-net-" + mode);
                button.clicked += () =>
                {
                    SetNetTag(mode);
                    foreach (NetTagFilterMode m in modes) SetActive(network.Q<Button>("debugx-net-" + m), m == mode);
                };
                SetActive(button, mode == _criteria.NetTagMode);
                network.Add(button);
            }
            list.Add(network);

            if (!_wide)
            {
                list.Add(MakePopupTitle("Search"));
                list.Add(MakeCheck("Regular expression", _criteria.Search.UseRegex, on => SetSearchOption(() => _criteria.Search.UseRegex = on)));
                list.Add(MakeCheck("Match case", _criteria.Search.CaseSensitive, on => SetSearchOption(() => _criteria.Search.CaseSensitive = on)));
                list.Add(MakeCheck("Search stack traces", _criteria.Search.SearchStackTrace, on => SetSearchOption(() => _criteria.Search.SearchStackTrace = on)));
            }

            VisualElement last = MakePopupRow();
            last.style.justifyContent = Justify.SpaceBetween;
            last.style.paddingLeft = 6;
            Button copy = null;
            copy = MakeButton($"Copy latest {CopyAllMaxRows}", () => CopyLatest(copy), "debugx-copy-latest");
            last.Add(copy);
            last.Add(MakeButton("Settings\u2026", () => OpenPopup(PopupKind.Settings), "debugx-settings"));
            list.Add(last);
        }
    }
}

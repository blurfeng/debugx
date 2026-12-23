using DebugxLog.Tools;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — the runtime SOURCE switches (B8). Unlike the display filters (type / member / Debugx-only /
    /// search), these change the DLL's live logging state (<c>Debugx.enableLog</c> / <c>enableLogMember</c> /
    /// <c>logThisKeyMemberOnly</c> / per-member <c>SetMemberEnable</c> and <c>SetMemberMinLevel</c>) — i.e. whether logs are ACTUALLY produced and
    /// written to file, not merely what the viewer shows. Kept in a separate popup with its own title so users don't
    /// confuse "filtered out of the view" with "not printed at all" (§6-B8). Members are listed from the configured
    /// member set (all of them), not just the ones seen in the buffer. Always usable — the runtime Console is always
    /// in Play, so there is no "edit mode disabled" state like the Editor Console has.
    /// 运行时 Console —— 运行时源头开关（B8）。不同于显示过滤（类型/成员/仅Debugx/搜索），这些改的是 DLL 的实时日志状态
    /// （<c>Debugx.enableLog</c> / <c>enableLogMember</c> / <c>logThisKeyMemberOnly</c> / 逐成员 <c>SetMemberEnable</c> 与 <c>SetMemberMinLevel</c>）——
    /// 即日志是否“真的产生并写文件”，而非查看器显示什么。放在带独立标题的单独弹层里，避免用户混淆“被过滤出视图”与“根本没打印”
    /// （§6-B8）。成员来自配置成员全集（全部），而非仅缓冲里出现过的。始终可用——运行时 Console 永远在 Play，故没有 Editor 版
    /// 那种“编辑期置灰”的状态。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        private Button _sourceButton;
        private VisualElement _sourcePopup;
        private VisualElement _sourceListContainer;
        private bool _sourcePopupOpen;

        private const float SourcePopupWidth = 260f;

        private Button BuildSourceButton()
        {
            _sourceButton = new Button(ToggleSourcePopup) { text = "Settings" };
            StyleToolbarButton(_sourceButton);
            return _sourceButton;
        }

        private VisualElement BuildSourcePopup()
        {
            var popup = new VisualElement();
            popup.style.position = Position.Absolute;
            popup.style.left = 8; // fallback; repositioned under the Source button on open. 兜底值；打开时定位到 Source 按钮下方。
            popup.style.top = 48;
            popup.style.width = SourcePopupWidth;
            popup.style.maxHeight = Length.Percent(75);
            popup.style.backgroundColor = DebugxRuntimeConsoleStyle.ToolbarBg;
            popup.style.flexDirection = FlexDirection.Column;
            popup.style.display = DisplayStyle.None;
            SetBorder(popup, DebugxRuntimeConsoleStyle.BorderColor, 1);

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.paddingLeft = 4;
            header.style.paddingRight = 4;
            header.style.paddingTop = 2;
            header.style.paddingBottom = 2;
            header.style.flexShrink = 0; // the list gives way in a short popup. 弹层矮时由列表让出高度。

            var titleLabel = new Label("Printing & settings");
            titleLabel.style.color = DebugxRuntimeConsoleStyle.TextColor;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.flexGrow = 1;
            Button close = BuildCloseButton(() => SetSourcePopup(false));
            header.Add(titleLabel);
            header.Add(close);
            popup.Add(header);

            // Make the semantic distinction explicit (§6-B8): the switches below change real printing, not the view filter
            // (the sections at the bottom are the exception: Buffer is a view/storage setting, Log Files only shows a path).
            // 明示语义区分（§6-B8）：下面的开关改的是真实打印，不是视图过滤（底部两项例外：Buffer 是视图/存储设置，Log Files 只显示路径）。
            var note = new Label("Switches and levels below change real printing, not the view: what they drop isn't in the log file either.");
            note.style.color = DebugxRuntimeConsoleStyle.TimestampColor;
            note.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.paddingLeft = 4;
            note.style.paddingBottom = 2;
            popup.Add(note);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            _sourceListContainer = new VisualElement();
            scroll.Add(_sourceListContainer);
            popup.Add(scroll);

            _sourcePopup = popup;
            return popup;
        }

        private void ToggleSourcePopup() => SetSourcePopup(!_sourcePopupOpen);

        private void SetSourcePopup(bool open)
        {
            _sourcePopupOpen = open;
            if (open)
            {
                SetMemberPopup(false); // only one popup at a time. 同时只开一个弹层。
                RebuildSourceList();
                PositionPopupUnderButton(_sourcePopup, _sourceButton, SourcePopupWidth);
            }
            if (_sourcePopup != null)
                _sourcePopup.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Rebuild from live Debugx state each open so it reflects current values. Reads/writes DLL runtime fields.
        // 每次打开都从 Debugx 实时状态重建，反映当前值。读写 DLL 运行时字段。
        private void RebuildSourceList()
        {
            _sourceListContainer.Clear();

            _sourceListContainer.Add(BuildSourceToggle("Print logs", Debugx.enableLog, v => Debugx.enableLog = v));
            _sourceListContainer.Add(BuildSourceToggle("Print member logs", Debugx.enableLogMember, v => Debugx.enableLogMember = v));

            // logThisKeyMemberOnly: 0 = off; otherwise only that member key prints. 0=关闭；否则仅打印该 key 成员。
            var onlyRow = new VisualElement();
            onlyRow.style.flexDirection = FlexDirection.Row;
            onlyRow.style.alignItems = Align.Center;
            onlyRow.style.marginLeft = 4;
            onlyRow.style.marginTop = 2;
            onlyRow.style.marginBottom = 2;

            var onlyLabel = new Label("Print only (0=off)");
            onlyLabel.style.color = DebugxRuntimeConsoleStyle.TextColor;
            onlyLabel.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            onlyLabel.style.marginRight = 6;

            // Compact fixed width instead of flexGrow: the field only holds a small member key, so a narrow box fits the
            // 260px popup and no longer stretches across the whole row.
            // 用紧凑定宽替代 flexGrow：这里只填一个不大的成员 key，窄框即可贴合 260px 弹层，不再撑满整行。
            // isDelayed: applied on Enter / focus loss, so typing "12" doesn't pass through key 1 and mute everyone else.
            // isDelayed：按回车/失焦才生效，避免输入 "12" 时途经 key 1 而让其他成员的日志被屏蔽。
            var onlyField = new IntegerField { value = Debugx.logThisKeyMemberOnly, isDelayed = true };
            onlyField.style.width = 64;
            onlyField.RegisterValueChangedCallback(evt => Debugx.logThisKeyMemberOnly = evt.newValue);

            onlyRow.Add(onlyLabel);
            onlyRow.Add(onlyField);
            _sourceListContainer.Add(onlyRow);

            // Per-member switches — the full configured member set (so members that have not logged yet can be toggled).
            // 逐成员开关——配置成员全集（故尚未打印过的成员也能开关）。
            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            if (settings != null && settings.members != null && settings.members.Length > 0)
            {
                var membersTitle = new Label("Print from");
                membersTitle.style.color = DebugxRuntimeConsoleStyle.TextColor;
                membersTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                membersTitle.style.marginTop = 4;
                membersTitle.style.marginLeft = 4;
                _sourceListContainer.Add(membersTitle);

                foreach (DebugxMemberInfo m in settings.members)
                {
                    if (m == null) continue;
                    int key = m.key;
                    string sig = string.IsNullOrEmpty(m.signature) ? "Member" : m.signature;
                    VisualElement row = BuildSourceToggle($"[{key}] {sig}", Debugx.MemberIsEnable(key),
                        v => Debugx.SetMemberEnable(key, v));
                    AddMinLevelButton(row, key);
                    _sourceListContainer.Add(row);
                }
            }

            // Buffer capacity — a VIEW/storage setting (unlike the switches above, this does not change real printing):
            // the runtime Console's ring-buffer size. Editing it live-resizes the active buffer immediately (shrinking
            // drops the oldest overflow) AND persists the size via DebugxStaticData so it is reused on the next Play.
            // 环形缓冲容量——一个视图/存储设置（区别于上面的开关，它不改变真实打印）：运行时 Console 的环形缓冲大小。编辑时
            // 即时改变当前缓冲大小（缩小则丢弃最旧的溢出条目），并通过 DebugxStaticData 持久化，使其在下次 Play 沿用。
            var bufferTitle = new Label("Buffer");
            bufferTitle.style.color = DebugxRuntimeConsoleStyle.TextColor;
            bufferTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            bufferTitle.style.marginTop = 4;
            bufferTitle.style.marginLeft = 4;
            _sourceListContainer.Add(bufferTitle);

            var capRow = new VisualElement();
            capRow.style.flexDirection = FlexDirection.Row;
            capRow.style.alignItems = Align.Center;
            capRow.style.marginLeft = 4;
            capRow.style.marginTop = 2;
            capRow.style.marginBottom = 2;

            var capLabel = new Label("Logs to keep");
            capLabel.style.color = DebugxRuntimeConsoleStyle.TextColor;
            capLabel.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            capLabel.style.marginRight = 6;

            int currentCap = _store != null ? _store.Capacity : DebugxStaticData.RuntimeConsoleBufferCapacity;
            // isDelayed: applied on Enter / focus loss — otherwise typing "8000" over "4000" first sets the capacity to 8
            // and permanently drops all but 8 entries. isDelayed：按回车/失焦才生效——否则把 "4000" 改成 "8000" 时，
            // 第一个键就把容量设为 8，永久丢掉除 8 条以外的全部日志。
            var capField = new IntegerField { value = currentCap, isDelayed = true };
            capField.style.width = 64;
            capField.RegisterValueChangedCallback(evt =>
            {
                int c = Mathf.Max(1, evt.newValue);
                if (_store != null) _store.Capacity = c; // live-resize the active buffer. 即时改变当前缓冲大小。
                DebugxStaticData.RuntimeConsoleBufferCapacity = c; // persist for next Play. 持久化，供下次 Play 使用。
            });

            capRow.Add(capLabel);
            capRow.Add(capField);
            _sourceListContainer.Add(capRow);

            AddLogFilesSection();
        }

        // The member's minimum level at the right end of its row; a press goes to the next one. A long name is cut off rather
        // than pushing the button out of a narrow popup.
        // 成员行右端的最低级别，点一下换到下一级。名字太长时截断名字，不把按钮挤出窄弹层。
        private static void AddMinLevelButton(VisualElement row, int key)
        {
            row[0].style.flexShrink = 0; // the checkbox. 勾选框。
            VisualElement label = row[1];
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.whiteSpace = WhiteSpace.NoWrap;

            var button = new Button { name = "min-level-" + key, text = MinLevelText(Debugx.MemberMinLevel(key)) };
            button.clicked += () =>
            {
                Debugx.SetMemberMinLevel(key, (DebugxLogLevel)(((int)Debugx.MemberMinLevel(key) + 1) % 3));
                button.text = MinLevelText(Debugx.MemberMinLevel(key));
            };
            StyleToolbarButton(button);
            button.style.width = 54;
            button.style.flexShrink = 0;
            row.Add(button);
        }

        // "+" = and above. "+" 表示及以上。
        private static string MinLevelText(DebugxLogLevel level) =>
            level == DebugxLogLevel.Log ? "Log+" : level == DebugxLogLevel.Warning ? "Warn+" : "Error";

        // Where the log files are, with a button that copies the path. The path is shown only while a file is being written:
        // LogOutput.DirectoryPath has a value even when file output is off.
        // 日志文件所在目录，带复制路径的按钮。只在正在写文件时显示路径：没有开启文件输出时 LogOutput.DirectoryPath 也有值。
        private void AddLogFilesSection()
        {
            bool recording = LogOutput.IsRecording;
            string directory = LogOutput.DirectoryPath;

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.marginTop = 4;
            titleRow.style.marginLeft = 4;

            var title = new Label("Log files");
            title.style.color = DebugxRuntimeConsoleStyle.TextColor;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.flexGrow = 1;
            titleRow.Add(title);

            if (recording)
            {
                var copy = new Button(() => GUIUtility.systemCopyBuffer = directory) { name = "log-files-copy", text = "Copy path" };
                StyleToolbarButton(copy);
                titleRow.Add(copy);
            }
            _sourceListContainer.Add(titleRow);

            var path = new Label(recording ? directory : "Not writing a log file.")
                { name = "log-files-path", enableRichText = false, parseEscapeSequences = false };
            path.style.color = DebugxRuntimeConsoleStyle.TimestampColor;
            path.style.fontSize = DebugxRuntimeConsoleStyle.FontSizeSmall;
            path.style.whiteSpace = WhiteSpace.Normal;
            path.style.marginLeft = 4;
            path.style.marginBottom = 2;
            _sourceListContainer.Add(path);
        }

        // A tight [checkbox][label] row reflecting + writing a bool (reuses the toolbar's BuildCheckToggle layout).
        // 一个紧贴的 [勾选框][文字] 行，反映并写入一个 bool（复用工具栏 BuildCheckToggle 布局）。
        private VisualElement BuildSourceToggle(string text, bool value, System.Action<bool> onChange)
        {
            VisualElement group = BuildCheckToggle(text, out Toggle toggle, evt => onChange(evt.newValue));
            toggle.SetValueWithoutNotify(value);
            return group;
        }
    }
}

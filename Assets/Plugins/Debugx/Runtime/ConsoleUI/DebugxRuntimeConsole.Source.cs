using System;
using System.Linq;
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
        // Rebuilt from live Debugx state each time the popup opens, so it reflects current values. Reads/writes DLL runtime fields.
        // 每次打开弹层都从 Debugx 实时状态重建，反映当前值。读写 DLL 运行时字段。
        private void FillSettings(VisualElement list)
        {
            // Make the semantic distinction explicit: the switches below change real printing, not the view filter ("Logs to keep"
            // and "Log files" at the bottom are the exception).
            // 明示语义区分：下面的开关改的是真实打印，不是视图过滤（底部的 “Logs to keep” 与 “Log files” 例外）。
            list.Add(MakeNote("Switches and levels below change real printing, not the view: what they drop isn't in the log file either."));
            list.Add(MakeCheck("Print logs", Debugx.enableLog, on => Debugx.enableLog = on));
            list.Add(MakeCheck("Print member logs", Debugx.enableLogMember, on => Debugx.enableLogMember = on));

            // The full configured member set, so members that have not logged yet can be switched too.
            // 配置成员全集，尚未打印过的成员也能开关。
            DebugxMemberInfo[] members = (DebugxProjectSettings.Instance.members ?? Array.Empty<DebugxMemberInfo>()).Where(m => m != null).ToArray();
            AddPrintOnly(list, members);
            if (members.Length > 0) list.Add(MakePopupTitle("Print from"));
            foreach (DebugxMemberInfo m in members)
            {
                int key = m.key;
                VisualElement row = MakePopupRow();
                row.style.paddingLeft = 0;
                row.Add(MakeCheck(MemberName(m), Debugx.MemberIsEnable(key), on => Debugx.SetMemberEnable(key, on), MemberColor(m.color)));
                row.Add(BuildMinLevelButton(key));
                list.Add(row);
            }

            // Buffer capacity — a storage setting: editing it live-resizes the active buffer (shrinking drops the oldest overflow)
            // and persists the size via DebugxStaticData so it is reused on the next Play.
            // 缓冲容量——存储设置：编辑时即时改变当前缓冲大小（缩小则丢弃最旧的溢出条目），并通过 DebugxStaticData 持久化，下次 Play 沿用。
            list.Add(MakePopupTitle("Logs to keep"));
            VisualElement capacity = MakePopupRow();
            // isDelayed: applied on Enter / focus loss — otherwise typing "8000" over "4000" first sets the capacity to 8
            // and permanently drops all but 8 entries. isDelayed：按回车/失焦才生效——否则把 "4000" 改成 "8000" 时，
            // 第一个键就把容量设为 8，永久丢掉除 8 条以外的全部日志。
            var field = new IntegerField { name = "debugx-capacity", value = _store != null ? _store.Capacity : DebugxStaticData.RuntimeConsoleBufferCapacity, isDelayed = true };
            SetMargin(field, 0);
            field.style.width = 76;
            field.style.height = _buttonHeight;
            field.RegisterValueChangedCallback(evt =>
            {
                int c = Mathf.Max(1, evt.newValue);
                if (_store != null) _store.Capacity = c; // live-resize the active buffer. 即时改变当前缓冲大小。
                DebugxStaticData.RuntimeConsoleBufferCapacity = c; // persist for next Play. 持久化，供下次 Play 使用。
            });
            capacity.Add(field);
            Label hint = MakeNote("Press Enter to apply");
            hint.style.paddingBottom = 0;
            hint.style.flexShrink = 1;
            capacity.Add(hint);
            list.Add(capacity);

            AddLogFilesSection(list);
        }

        // Print only one member: a button with the current choice that opens the list of choices under it.
        // 只打印一个成员：按钮上写着当前的选择，点开后在下面列出各个选项。
        private void AddPrintOnly(VisualElement list, DebugxMemberInfo[] members)
        {
            string NameOf(int key)
            {
                if (key == 0) return "All members";
                DebugxMemberInfo member = Array.Find(members, m => m.key == key);
                return member != null ? MemberName(member) : "Key " + key;
            }

            VisualElement row = MakePopupRow();
            Label label = MakeText("Print only");
            label.style.flexGrow = 1;
            row.Add(label);

            var choices = new VisualElement { name = "print-only-list" };
            choices.style.paddingLeft = 16;
            Show(choices, false);
            Button current = MakeButton(NameOf(Debugx.logThisKeyMemberOnly), () => Show(choices, choices.resolvedStyle.display == DisplayStyle.None), "print-only");
            current.enableRichText = false;
            current.style.flexShrink = 1;
            current.style.overflow = Overflow.Hidden;
            current.style.textOverflow = TextOverflow.Ellipsis;
            row.Add(current);
            list.Add(row);

            foreach (int key in members.Select(m => m.key).Prepend(0))
            {
                Button choice = MakeButton(NameOf(key), () =>
                {
                    Debugx.logThisKeyMemberOnly = key;
                    current.text = NameOf(key);
                    Show(choices, false);
                }, "print-only-" + key);
                choice.enableRichText = false;
                choice.style.unityTextAlign = TextAnchor.MiddleLeft;
                choices.Add(choice);
            }
            list.Add(choices);
        }

        // The member's lowest level as the three severity icons: the bright ones print. A press goes to the next level.
        // 成员的最低级别，用三个级别图标表示：亮着的才打印。点一下换到下一级。
        private Button BuildMinLevelButton(int key)
        {
            Button button = MakeButton(null, null, "min-level-" + key);
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            button.style.width = 3 * 18 + 10;
            for (int i = 0; i < 3; i++)
            {
                VisualElement icon = _useIconRows
                    ? (VisualElement)MakeIcon(i == 0 ? _iconLog : i == 1 ? _iconWarn : _iconError, 14, 0)
                    : MakeText("LWE".Substring(i, 1));
                icon.pickingMode = PickingMode.Ignore;
                icon.style.marginLeft = icon.style.marginRight = 2;
                button.Add(icon);
            }

            void ShowLevel()
            {
                for (int i = 0; i < 3; i++) button[i].style.opacity = i >= (int)Debugx.MemberMinLevel(key) ? 1f : 0.2f;
            }
            button.clicked += () =>
            {
                Debugx.SetMemberMinLevel(key, (DebugxLogLevel)(((int)Debugx.MemberMinLevel(key) + 1) % 3));
                ShowLevel();
            };
            ShowLevel();
            return button;
        }

        // Where the log files are, with a button that copies the path. The path is shown only while a file is being written:
        // LogOutput.DirectoryPath has a value even when file output is off.
        // 日志文件所在目录，带复制路径的按钮。只在正在写文件时显示路径：没有开启文件输出时 LogOutput.DirectoryPath 也有值。
        private void AddLogFilesSection(VisualElement list)
        {
            bool recording = LogOutput.IsRecording;
            string directory = LogOutput.DirectoryPath;

            VisualElement titleRow = MakePopupRow();
            Label title = MakeText("Log files");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.flexGrow = 1;
            titleRow.Add(title);
            if (recording)
            {
                Button copy = null;
                copy = MakeButton("Copy path", () =>
                {
                    GUIUtility.systemCopyBuffer = directory;
                    Flash(copy, "Copied");
                }, "log-files-copy");
                titleRow.Add(copy);
            }
            list.Add(titleRow);

            Label path = MakeNote(recording ? directory : "Not writing a log file.");
            path.name = "log-files-path";
            list.Add(path);
        }
    }
}

using System;
using System.Linq;
using DebugxLog.Editor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Item = DebugxLog.Console.Editor.ConsoleToolbarLayout.Item;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — the drop-down window of the gear button.
    /// Debugx Console —— 齿轮按钮的下拉窗。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private VisualElement BuildSettingsContent()
        {
            VisualElement root = PopupContent();
            AddWhatTheToolbarHasNoRoomFor(root);
            if (Application.isPlaying) AddRuntimeSwitches(root);

            AddCapacity(root);
            Toggle Option(string name, string text, string tooltip, bool value, Action<bool> set)
            {
                var toggle = new Toggle { name = name, text = text, tooltip = tooltip, value = value };
                toggle.RegisterValueChangedCallback(evt => set(evt.newValue));
                root.Add(toggle);
                return toggle;
            }
            // Redirects any focus of Unity's Console (e.g. clicking the status-bar log) here. 把原生 Console 的任何聚焦转到本窗口。
            Option("replace-native", EditorText.ReplaceNativeConsole, EditorText.ReplaceNativeConsoleTooltip,
                NativeConsoleRedirect.Enabled, on => NativeConsoleRedirect.Enabled = on);
            Option("in-game-console", EditorText.InGameConsole, EditorText.InGameConsoleTooltip,
                DebugxStaticData.RuntimeConsoleEnabled, on => DebugxStaticData.RuntimeConsoleEnabled = on);

            // Shared with the settings pages. 与两个设置页共用。
            var language = PopupRow();
            language.tooltip = EditorText.LanguageTooltip;
            var languageName = new Label(EditorText.Language);
            languageName.style.marginRight = 6;
            language.Add(languageName);
            language.Add(Choice("language", new string[]
                    { EditorText.LanguageSystem, EditorText.LanguageChinese, EditorText.LanguageEnglish },
                (int)DebugxEditorLanguage.Setting, i => DebugxEditorLanguage.Setting = (DebugxLanguage)i));
            language.style.flexWrap = Wrap.Wrap;
            root.Add(language);

            root.Add(Separator());
            root.Add(Heading(EditorText.TestLogs));
            Option("awake-test", EditorText.AwakeTestLog, null, DebugxStaticData.EnableAwakeTestLog,
                on => DebugxStaticData.EnableAwakeTestLog = on);
            Option("start-test", EditorText.StartTestLog, null, DebugxStaticData.EnableStartTestLog,
                on => DebugxStaticData.EnableStartTestLog = on);
            Option("update-test", EditorText.UpdateTestLog, null, DebugxStaticData.EnableUpdateTestLog,
                on => DebugxStaticData.EnableUpdateTestLog = on);

            root.Add(Separator());
            var opens = PopupRow();
            opens.style.flexWrap = Wrap.Wrap;
            opens.Add(new Button(OpenLogFolder)
                { name = "open-log-folder", text = EditorText.OpenLogFolder, tooltip = DebugxManager.EditorLogDirectory });
            opens.Add(new Button(DebugxProjectSettingsProvider.Open)
                { name = "configure-members", text = EditorText.ConfigureMembers });
            opens.Add(new Button(DebugxPreferencesProvider.Open) { name = "my-settings", text = EditorText.MySettings });
            root.Add(opens);
            return root;
        }

        private void AddWhatTheToolbarHasNoRoomFor(VisualElement root)
        {
            bool net = InGear(Item.Net) && NetShown;
            if (!net && !InGear(Item.Collapse) && !InGear(Item.ErrorPause) && !InGear(Item.View)) return;

            // The toolbar's own toggles do the work, so both stay in step. 仍由工具栏上的开关干活，两边保持一致。
            void Mirror(Item item, ToolbarToggle original)
            {
                if (!InGear(item)) return;
                var toggle = new Toggle { name = item.ToString(), text = original.text, value = original.value };
                toggle.tooltip = original.tooltip;
                toggle.SetEnabled(original.enabledSelf);
                toggle.RegisterValueChangedCallback(evt => original.value = evt.newValue);
                root.Add(toggle);
            }
            Mirror(Item.Collapse, _collapseToggle);
            Mirror(Item.ErrorPause, _errorPauseToggle);
            if (net)
                root.Add(Choice("net-choice", new string[] { EditorText.NetAll, EditorText.NetServer, EditorText.NetClient },
                    (int)_criteria.NetTagMode, i =>
                    {
                        _criteria.NetTagMode = (NetTagFilterMode)i;
                        UpdateNetButtonText();
                        OnCriteriaChanged();
                        UpdateGear();
                    }));
            if (InGear(Item.View))
            {
                root.Add(Heading(EditorText.View));
                AddViewOptions(root);
            }
            root.Add(Separator());
        }

        // Switches of the running game: they change what gets printed, not what is shown.
        // 运行中游戏的开关：改的是打不打印，不是显不显示。
        private void AddRuntimeSwitches(VisualElement root)
        {
            var group = new VisualElement { name = "runtime-switches" };
            group.Add(Heading(EditorText.RuntimeSwitches));

            var printLogs = new Toggle { name = "print-logs", text = EditorText.PrintLogs, value = Debugx.enableLog };
            printLogs.tooltip = "Debugx.enableLog";
            printLogs.RegisterValueChangedCallback(evt => { Debugx.enableLog = evt.newValue; UpdatePrintNotice(); });
            group.Add(printLogs);

            var printMembers = new Toggle
                { name = "print-member-logs", text = EditorText.PrintMemberLogs, value = Debugx.enableLogMember };
            printMembers.tooltip = "Debugx.enableLogMember";
            printMembers.RegisterValueChangedCallback(evt => { Debugx.enableLogMember = evt.newValue; UpdatePrintNotice(); });
            group.Add(printMembers);

            var only = PopupRow();
            only.tooltip = "Debugx.logThisKeyMemberOnly";
            var onlyName = new Label(EditorText.PrintOnly);
            onlyName.style.marginRight = 6;
            only.Add(onlyName);
            var list = new VisualElement { name = "print-only-list" };
            list.style.display = DisplayStyle.None;
            var current = new Button(() => SetVisible(list, list.style.display == DisplayStyle.None)) { name = "print-only" };
            void Show() => current.text = (OnlyMemberName() ?? (string)EditorText.Off) + " ▼";
            void Add(int key, string name)
            {
                list.Add(new Button(() =>
                {
                    Debugx.logThisKeyMemberOnly = key;
                    SetVisible(list, false);
                    Show();
                    UpdatePrintNotice();
                }) { name = "print-only-" + key, text = name });
            }
            Add(0, EditorText.Off);
            foreach (DebugxMemberInfo m in DebugxProjectSettings.Instance.members?.Where(m => m != null && m.key != 0)
                         ?? Enumerable.Empty<DebugxMemberInfo>())
                Add(m.key, $"[{m.key}] {MemberName(m)}");
            Show();
            only.Add(current);
            group.Add(only);
            group.Add(list);
            group.Add(Separator());
            root.Add(group);
        }

        // Fewer logs than are held now would drop the oldest for good, so that takes a second click.
        // 改得比现有条数少会永久丢掉最旧的日志，所以要再点一下。
        private void AddCapacity(VisualElement root)
        {
            var field = new IntegerField(EditorText.LogsToKeep)
                { name = "logs-to-keep", value = _store.Capacity, isDelayed = true, tooltip = EditorText.LogsToKeepTooltip };
            field.labelElement.style.minWidth = 0;
            field.Q(TextField.textInputUssName).style.minWidth = 70;

            var warning = PopupRow();
            warning.name = "shrink-warning";
            warning.style.display = DisplayStyle.None;
            warning.style.backgroundColor = DebugxConsoleStyle.WarningNotice;
            warning.style.flexWrap = Wrap.Wrap;
            var text = new Label();
            text.style.color = DebugxConsoleStyle.WarningNoticeText;
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.flexGrow = 1;
            warning.Add(text);

            int wanted = 0;
            void Settle()
            {
                SetVisible(warning, false);
                field.SetValueWithoutNotify(_store.Capacity);
            }
            warning.Add(new Button(() => { SetCapacity(wanted); Settle(); }) { name = "shrink", text = EditorText.Shrink });
            warning.Add(new Button(Settle) { name = "shrink-cancel", text = EditorText.Cancel });
            field.RegisterValueChangedCallback(evt =>
            {
                wanted = Mathf.Max(1, evt.newValue);
                int lost = _store.Buffer.Count - wanted;
                if (lost > 0)
                {
                    text.text = EditorText.LogsWillBeLost.Format(lost);
                    SetVisible(warning, true);
                }
                else
                {
                    SetCapacity(wanted);
                    Settle();
                }
            });
            root.Add(field);
            root.Add(warning);
        }

        private void SetCapacity(int capacity)
        {
            BufferCapacityPref = capacity;
            _store.Capacity = BufferCapacityPref;
            _shownDropped = -1; // the dropped line names the capacity. 丢弃提示里写着容量。
            ForceRefresh();
        }
    }
}

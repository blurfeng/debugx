using System;
using System.Collections.Generic;
using System.Linq;
using DebugxLog.Console.Editor;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Editor
{
    /// <summary>
    /// The switches and log file options that both settings pages have: the project's values or the user's own, and their rows.
    /// 两个设置页都有的开关与日志文件选项：项目的值或用户自己的值，以及怎么画出来。
    /// </summary>
    internal sealed class DebugxSwitches
    {
        internal enum Row { PrintLogs, PrintMemberLogs, AllowUnregistered, OnlyKey, LogFiles, StackTraces, NonDebugx }

        internal bool PrintLogs, PrintMemberLogs, AllowUnregistered, LogFiles, StackLogs, StackWarnings, StackErrors, NonDebugx;
        internal int OnlyKey;

        internal static IEnumerable<string> Keywords => EditorText.Keywords(
            EditorText.PrintLogs, EditorText.TipEnableLog, EditorText.PrintMemberLogs, EditorText.TipEnableLogMember,
            EditorText.AllowUnregistered, EditorText.TipAllowUnregistered, EditorText.PrintOnlyOneMember,
            EditorText.TipPrintOnlyOneMember, EditorText.LogFiles, EditorText.WriteLogFiles, EditorText.TipWriteLogFiles,
            EditorText.StackTraces, EditorText.TipStackTraces, EditorText.RecordNonDebugx, EditorText.TipRecordNonDebugx);

        internal static DebugxSwitches Of(DebugxProjectSettingsAsset asset) => new DebugxSwitches
        {
            PrintLogs = asset.enableLogDefault,
            PrintMemberLogs = asset.enableLogMemberDefault,
            AllowUnregistered = asset.allowUnregisteredMember,
            OnlyKey = asset.logThisKeyMemberOnlyDefault,
            LogFiles = asset.logOutput,
            StackLogs = asset.enableLogStackTrace,
            StackWarnings = asset.enableWarningStackTrace,
            StackErrors = asset.enableErrorStackTrace,
            NonDebugx = asset.recordAllNonDebugxLogs,
        };

        internal void SaveTo(DebugxProjectSettingsAsset asset)
        {
            asset.enableLogDefault = PrintLogs;
            asset.enableLogMemberDefault = PrintMemberLogs;
            asset.allowUnregisteredMember = AllowUnregistered;
            asset.logThisKeyMemberOnlyDefault = OnlyKey;
            asset.logOutput = LogFiles;
            asset.enableLogStackTrace = StackLogs;
            asset.enableWarningStackTrace = StackWarnings;
            asset.enableErrorStackTrace = StackErrors;
            asset.recordAllNonDebugxLogs = NonDebugx;
        }

        /// <summary>The user's own (Preferences). 用户自己的（Preferences）。</summary>
        internal static DebugxSwitches Mine() => new DebugxSwitches
        {
            PrintLogs = DebugxStaticData.EnableLogDefaultPrefs,
            PrintMemberLogs = DebugxStaticData.EnableLogMemberDefaultPrefs,
            AllowUnregistered = DebugxStaticData.AllowUnregisteredMember,
            OnlyKey = DebugxStaticData.LogThisKeyMemberOnlyDefaultPrefs,
            LogFiles = DebugxStaticData.LogOutputPrefs,
            StackLogs = DebugxStaticData.EnableLogStackTracePrefs,
            StackWarnings = DebugxStaticData.EnableWarningStackTracePrefs,
            StackErrors = DebugxStaticData.EnableErrorStackTracePrefs,
            NonDebugx = DebugxStaticData.RecordAllNonDebugxLogsPrefs,
        };

        internal void SaveAsMine() // writes only what changed. 只写变了的。
        {
            DebugxStaticData.EnableLogDefaultPrefs = PrintLogs;
            DebugxStaticData.EnableLogMemberDefaultPrefs = PrintMemberLogs;
            DebugxStaticData.AllowUnregisteredMember = AllowUnregistered;
            DebugxStaticData.LogThisKeyMemberOnlyDefaultPrefs = OnlyKey;
            DebugxStaticData.LogOutputPrefs = LogFiles;
            DebugxStaticData.EnableLogStackTracePrefs = StackLogs;
            DebugxStaticData.EnableWarningStackTracePrefs = StackWarnings;
            DebugxStaticData.EnableErrorStackTracePrefs = StackErrors;
            DebugxStaticData.RecordAllNonDebugxLogsPrefs = NonDebugx;
        }

        internal static DebugxSwitches BuiltIn() => new DebugxSwitches
        {
            PrintLogs = DebugxStaticData.EnableLogDefaultSet,
            PrintMemberLogs = DebugxStaticData.EnableLogMemberDefaultSet,
            AllowUnregistered = DebugxStaticData.AllowUnregisteredMemberSet,
            OnlyKey = DebugxStaticData.LogThisKeyMemberOnlyDefaultSet,
            LogFiles = DebugxStaticData.LogOutputSet,
            StackLogs = DebugxStaticData.EnableLogStackTraceSet,
            StackWarnings = DebugxStaticData.EnableWarningStackTraceSet,
            StackErrors = DebugxStaticData.EnableErrorStackTraceSet,
            NonDebugx = DebugxStaticData.RecordAllNonDebugxLogsSet,
        };

        private object Value(Row row)
        {
            switch (row)
            {
                case Row.PrintLogs: return PrintLogs;
                case Row.PrintMemberLogs: return PrintMemberLogs;
                case Row.AllowUnregistered: return AllowUnregistered;
                case Row.OnlyKey: return OnlyKey;
                case Row.LogFiles: return LogFiles;
                case Row.StackTraces: return (StackLogs, StackWarnings, StackErrors);
                default: return NonDebugx;
            }
        }

        internal bool Differs(Row row, DebugxSwitches other) => !Value(row).Equals(other.Value(row));

        internal int CountDifferences(DebugxSwitches other) =>
            Enum.GetValues(typeof(Row)).Cast<Row>().Count(row => Differs(row, other));

        internal void Take(Row row, DebugxSwitches from)
        {
            switch (row)
            {
                case Row.PrintLogs: PrintLogs = from.PrintLogs; break;
                case Row.PrintMemberLogs: PrintMemberLogs = from.PrintMemberLogs; break;
                case Row.AllowUnregistered: AllowUnregistered = from.AllowUnregistered; break;
                case Row.OnlyKey: OnlyKey = from.OnlyKey; break;
                case Row.LogFiles: LogFiles = from.LogFiles; break;
                case Row.StackTraces:
                    (StackLogs, StackWarnings, StackErrors) = (from.StackLogs, from.StackWarnings, from.StackErrors);
                    break;
                default: NonDebugx = from.NonDebugx; break;
            }
        }

        private string Describe(Row row, DebugxMembers members)
        {
            if (row == Row.OnlyKey) return OnlyKey == 0 ? EditorText.Off : members.NameOf(OnlyKey);
            if (row != Row.StackTraces) return (bool)Value(row) ? EditorText.ValueOn : EditorText.ValueOff;
            string[] on = new (bool On, string Name)[]
                {
                    (StackLogs, EditorText.StackTraceLogs), (StackWarnings, EditorText.StackTraceWarnings),
                    (StackErrors, EditorText.StackTraceErrors),
                }.Where(t => t.On).Select(t => t.Name).ToArray();
            return on.Length == 0 ? EditorText.ValueNone : string.Join(EditorText.ListSeparator, on);
        }

        // ---------- Drawing 绘制 ----------

        // Room for the three check boxes of the stack traces, the widest control. 三个堆栈勾选框的宽度，它是最宽的控件。
        private const float ControlWidth = 230f;

        /// <summary>
        /// Draws both groups; changes set GUI.changed. With <paramref name="project"/> (Preferences) the rows that differ from
        /// it are marked and can be reverted. <paramref name="width"/> is the page's.
        /// 画出两组选项，改动会设 GUI.changed。给了 <paramref name="project"/>（Preferences）时，与它不同的行会标出来，可以还原。
        /// <paramref name="width"/> 是页面的宽度。
        /// </summary>
        internal void Draw(DebugxMembers members, float width, DebugxSwitches project = null)
        {
            void Line(Row row, UiText name, UiText tooltip, Action<Rect> control) =>
                DrawRow(row, new GUIContent(name, tooltip), control, members, width, project);

            GUILayoutEx.Heading(EditorText.SwitchesAtStartup);
            Line(Row.PrintLogs, EditorText.PrintLogs, EditorText.TipEnableLog, r => PrintLogs = EditorGUI.Toggle(r, PrintLogs));
            Line(Row.PrintMemberLogs, EditorText.PrintMemberLogs, EditorText.TipEnableLogMember,
                r => PrintMemberLogs = EditorGUI.Toggle(r, PrintMemberLogs));
            Line(Row.AllowUnregistered, EditorText.AllowUnregistered, EditorText.TipAllowUnregistered,
                r => AllowUnregistered = EditorGUI.Toggle(r, AllowUnregistered));
            Line(Row.OnlyKey, EditorText.PrintOnlyOneMember, EditorText.TipPrintOnlyOneMember,
                r => OnlyKey = members.Popup(r, OnlyKey, true));

            GUILayoutEx.Heading(EditorText.LogFiles);
            Line(Row.LogFiles, EditorText.WriteLogFiles, EditorText.TipWriteLogFiles, r => LogFiles = EditorGUI.Toggle(r, LogFiles));
            bool enabled = GUI.enabled;
            void OnlyWithLogFiles(Action draw)
            {
                GUI.enabled = enabled && LogFiles;
                draw();
                GUI.enabled = enabled; // the row's Revert stays usable. 该行的“还原”照样能点。
            }
            Line(Row.StackTraces, EditorText.StackTraces, EditorText.TipStackTraces, r => OnlyWithLogFiles(() =>
            {
                bool Box(string name, bool on)
                {
                    var content = new GUIContent(name);
                    r.width = EditorStyles.toggle.CalcSize(content).x + 4f;
                    on = GUI.Toggle(r, on, content);
                    r.x += r.width + 8f;
                    return on;
                }
                StackLogs = Box(EditorText.StackTraceLogs, StackLogs);
                StackWarnings = Box(EditorText.StackTraceWarnings, StackWarnings);
                StackErrors = Box(EditorText.StackTraceErrors, StackErrors);
            }));
            Line(Row.NonDebugx, EditorText.RecordNonDebugx, EditorText.TipRecordNonDebugx,
                r => OnlyWithLogFiles(() => NonDebugx = EditorGUI.Toggle(r, NonDebugx)));
        }

        private void DrawRow(Row row, GUIContent label, Action<Rect> control, DebugxMembers members, float width, DebugxSwitches project)
        {
            const float buttonWidth = 60f, gap = 6f;
            Rect line = EditorGUILayout.GetControlRect();
            bool differs = project != null && Differs(row, project);
            if (project != null) line.xMin += gap; // room for the mark. 给竖条留位置。
            var mark = new Rect(line.x - gap, line.y, 3f, line.height);

            float labelWidth = Mathf.Max(Mathf.Min(line.width - 100f, DebugxStaticDataEditor.LabelWidth), 0f);
            var name = new Rect(line.x, line.y, labelWidth, line.height);
            EditorGUI.HandlePrefixLabel(line, name, label, 0, differs ? EditorStyles.boldLabel : EditorStyles.label);
            var field = new Rect(line.x + labelWidth, line.y, Mathf.Min(ControlWidth, line.width - labelWidth), line.height);
            if (row == Row.StackTraces && width < DebugxStaticDataEditor.LabelWidth + ControlWidth)
            {
                field = EditorGUILayout.GetControlRect(); // no room behind the name. 名字后面放不下。
                field.xMin += gap * 3f;
                mark.yMax = field.yMax;
            }
            control(field);
            if (!differs) return;

            // The project's value and the button go behind the control, or below it on a narrow page.
            // 项目的值与按钮放在控件后面；页面窄时放到下一行。
            var rest = new Rect(field.xMax + gap, line.y, line.xMax - field.xMax - gap, line.height);
            if (width < DebugxStaticDataEditor.LabelWidth + ControlWidth + 210f)
            {
                rest = EditorGUILayout.GetControlRect();
                rest.xMin += gap;
                mark.yMax = rest.yMax;
            }
            EditorGUI.DrawRect(mark, DebugxConsoleStyle.FilteringText);
            string value = EditorText.ProjectValue.Format(project.Describe(row, members));
            GUI.Label(new Rect(rest.x, rest.y, rest.width - buttonWidth - gap, rest.height), new GUIContent(value, value),
                GUIStyleEx.RowTextSecondary);
            if (GUI.Button(new Rect(rest.xMax - buttonWidth, rest.y, buttonWidth, rest.height),
                    new GUIContent(EditorText.Revert, EditorText.RevertSwitchTooltip))) Take(row, project);
        }
    }
}

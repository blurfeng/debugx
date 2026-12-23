using System.Collections.Generic;
using System.Linq;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Columns = DebugxLog.Editor.GUILayoutEx.MemberColumns;

namespace DebugxLog.Editor
{
    static class DebugxPreferencesProvider
    {
        private const string PagePath = "Preferences/Debugx";

        private static SettingsProvider _settingsProvider;
        private static DebugxProjectSettingsAsset SettingsAsset => DebugxProjectSettingsAsset.Instance;
        private static DebugxMembers Members => DebugxMembers.Of(SettingsAsset);
        private static Dictionary<int, bool> MemberEnableDefaultDic => DebugxStaticData.MemberEnableDefaultDicPrefs;
        private static Dictionary<int, DebugxLogLevel> MemberMinLevelDefaultDic => DebugxStaticData.MemberMinLevelDefaultDicPrefs;
        private static GUILayoutEx.PageWidth _width;

        internal static void Open() => SettingsService.OpenUserPreferences(PagePath);

        [SettingsProvider]
        public static SettingsProvider DebugxPreferencesProviderCreate()
        {
            if (_settingsProvider == null)
            {
                _settingsProvider = new SettingsProvider(PagePath, SettingsScope.User)
                {
                    label = "Debugx",
                    activateHandler = Enable,
                    titleBarGuiHandler = DrawTitleBar,
                    guiHandler = Draw,
                    keywords = EditorText.Keywords(
                        EditorText.Interface, EditorText.Language, EditorText.Members, EditorText.WhichMembersPrint, EditorText.Name,
                        EditorText.Key, EditorText.Print, EditorText.TipPrint, EditorText.LowestLevel, EditorText.TipLowestLevel)
                        .Concat(DebugxSwitches.Keywords),
                };
            }

            return _settingsProvider;
        }

        private static void Enable(string searchContext, VisualElement rootElement)
        {
            DebugxProjectSettingsAssetEditor.CheckDebugxProjectSettingsAsset();
        }

        private static void DrawTitleBar()
        {
            if (SettingsAsset == null) return;

            int differences = CountDifferences();
            GUILayout.Label(differences == 0 ? EditorText.SameAsProject
                    : (_width.Value < 420f ? EditorText.DifferentShort : EditorText.DifferentFromProject).Format(differences),
                GUIStyleEx.RowTextSecondary, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
            if (differences == 0 || !GUILayout.Button(EditorText.RevertAll, GUILayout.ExpandWidth(false))) return;
            // A dialog in the middle of a layout group breaks the group. 在布局组中间弹对话框会打乱布局。
            GUILayoutEx.NextTick(() =>
            {
                if (EditorUtility.DisplayDialog(EditorText.RevertAll, EditorText.RevertAllConfirm, EditorText.Ok, EditorText.Cancel)) RevertAll();
                _settingsProvider.Repaint();
            });
        }

        private static void Draw(string searchContext)
        {
            if (SettingsAsset == null) return;

            _width.Measure(_settingsProvider);
            GUILayoutEx.DebugxDefineMissingWarning();
            GUILayoutEx.PageNote(EditorText.PreferencesNote, _width.Value < 480f, EditorText.OpenProjectSettings, DebugxProjectSettingsProvider.Open);

            GUILayoutEx.Heading(EditorText.Interface);
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Min(DebugxStaticDataEditor.LabelWidth, _width.Value * 0.5f);
            DebugxEditorLanguage.Setting = (DebugxLanguage)EditorGUILayout.Popup(
                new GUIContent(EditorText.Language, EditorText.LanguageTooltip), (int)DebugxEditorLanguage.Setting,
                new[]
                {
                    new GUIContent(EditorText.LanguageSystem), new GUIContent(EditorText.LanguageChinese),
                    new GUIContent(EditorText.LanguageEnglish),
                });
            EditorGUIUtility.labelWidth = labelWidth;

            DrawMembers();

            DebugxSwitches mine = DebugxSwitches.Mine();
            EditorGUI.BeginChangeCheck();
            mine.Draw(Members, _width.Value, DebugxSwitches.Of(SettingsAsset));
            if (EditorGUI.EndChangeCheck())
            {
                mine.SaveAsMine();
                Apply();
            }

            EditorGUILayout.Space(16f);
        }

        // ---------- Members 成员 ----------

        // The user's own value if there is one, else the project's. Not the runtime switch, which differs during Play.
        // 用户自己设过就用它，否则用项目的。不是运行时开关：Play 期间两者可能不同。
        private static bool Prints(in DebugxMemberInfoAsset member) =>
            MemberEnableDefaultDic.TryGetValue(member.key, out bool own) ? own : member.enableDefault;

        private static DebugxLogLevel LowestLevel(in DebugxMemberInfoAsset member) =>
            MemberMinLevelDefaultDic.TryGetValue(member.key, out DebugxLogLevel own) ? own : member.minLevelDefault;

        private static bool Differs(in DebugxMemberInfoAsset member) =>
            Prints(member) != member.enableDefault || LowestLevel(member) != member.minLevelDefault;

        // Compared with the asset: DebugxProjectSettings.Instance holds the user's own values in the editor.
        // 和资源比较：DebugxProjectSettings.Instance 在编辑器里装的是用户自己的值。
        private static int CountDifferences() =>
            DebugxSwitches.Mine().CountDifferences(DebugxSwitches.Of(SettingsAsset)) + Members.All.Count(m => Differs(m));

        private static void DrawMembers()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(3f); // where the other headings start. 与其他标题对齐。
            GUILayout.Label(EditorText.WhichMembersPrint, GUIStyleEx.TitleStyle2, GUILayout.Height(20f), GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            DebugxMemberInfoAsset[] all = Members.All;
            EditorGUI.BeginDisabledGroup(all.Length == 0);
            if (GUILayout.Button(EditorText.EnableAll, GUILayout.ExpandWidth(false))) SetPrintAll(true);
            if (GUILayout.Button(EditorText.DisableAll, GUILayout.ExpandWidth(false))) SetPrintAll(false);
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            Rect header = GUILayoutUtility.GetRect(0f, Columns.RowHeight, GUILayout.ExpandWidth(true));
            Columns titles = ColumnsOf(header);
            void Title(Rect cell, UiText text, UiText tooltip) => GUI.Label(cell, new GUIContent(text, tooltip), GUIStyleEx.RowTextSecondary);
            Title(titles.Name, EditorText.Name, EditorText.TipName);
            Title(titles.Key, EditorText.Key, EditorText.TipKey);
            Title(titles.Print, EditorText.Print, EditorText.TipPrint);
            Title(titles.Level, EditorText.LowestLevel, EditorText.TipLowestLevel);
            EditorGUI.DrawRect(new Rect(header.x, header.yMax - 1f, header.width, 1f), DebugxConsoleStyle.Separator);
            for (int i = 0; i < all.Length; i++)
            {
                // The project's values go behind the name, or below it when there is no room. The name's column on the page:
                // everything else in the row takes 340.
                // 项目的值写在名称后面，放不下时写到下一行。名称列的宽度：这一行其余部分共占 340。
                string project = Differs(all[i]) ? ProjectValue(all[i]) : null;
                float needed = project == null ? 0f : GUIStyleEx.RowTextBold.CalcSize(new GUIContent(DebugxMembers.NameOf(all[i]))).x + 8f
                    + GUIStyleEx.RowTextSecondary.CalcSize(new GUIContent(project)).x;
                bool below = needed > _width.Value - 340f;
                Rect row = GUILayoutUtility.GetRect(0f, Columns.RowHeight * (below ? 2f : 1f), GUILayout.ExpandWidth(true));
                if (i % 2 == 1) EditorGUI.DrawRect(row, new Color(0.5f, 0.5f, 0.5f, 0.1f));
                DrawMember(row, all[i], project, below);
            }
            if (all.Length == 0) GUILayout.Label(EditorText.NoMembers, GUIStyleEx.RowTextSecondary);
            EditorGUILayout.EndVertical();
            GUILayout.Label(EditorText.MinLevelNote, GUIStyleEx.Hint);
        }

        private static Columns ColumnsOf(Rect row)
        {
            row.xMin += 8f; // the mark. 竖条的位置。
            return new Columns(row, 10f, 60f);
        }

        // project: null when nothing differs. project：没有不同时为 null。
        private static void DrawMember(Rect row, in DebugxMemberInfoAsset member, string project, bool below)
        {
            Columns columns = ColumnsOf(new Rect(row.x, row.y, row.width, Columns.RowHeight));
            bool prints = Prints(member), differs = project != null;
            DebugxLogLevel level = LowestLevel(member);
            Rect swatch = Columns.Middle(columns.Color, 10f);
            EditorGUI.DrawRect(swatch, ConsoleColorUtil.MemberSwatch(member.color, EditorGUIUtility.isProSkin));

            string name = DebugxMembers.NameOf(member);
            GUIStyle style = differs ? GUIStyleEx.RowTextBold : GUIStyleEx.RowText;
            GUI.Label(columns.Name, new GUIContent(name, name), style);
            GUI.Label(columns.Key, member.key.ToString(), GUIStyleEx.RowTextSecondary);
            if (differs)
            {
                EditorGUI.DrawRect(new Rect(row.x, row.y + 1f, 3f, row.height - 2f), DebugxConsoleStyle.FilteringText);
                Rect note = columns.Name;
                if (below) note = new Rect(note.x, note.yMax, row.xMax - note.x, note.height);
                else note.xMin += style.CalcSize(new GUIContent(name)).x + 8f;
                GUI.Label(note, new GUIContent(project, project), GUIStyleEx.RowTextSecondary);
                if (GUI.Button(Columns.Middle(columns.Revert, 18f),
                        new GUIContent(EditorText.Revert, project + "\n" + EditorText.RevertMemberTooltip))) RevertMember(member.key);
            }
            else GUIUtility.GetControlID(FocusType.Passive); // the controls below keep their IDs. 让下面的控件 ID 不变。

            bool newPrints = Columns.Toggle(columns.Print, prints);
            if (newPrints != prints) SetPrint(member.key, newPrints);
            DebugxLogLevel newLevel = Columns.LevelPopup(columns.Level, level);
            if (newLevel != level) SetLevel(member.key, newLevel);
        }

        // Only what differs. 只写不同的部分。
        private static string ProjectValue(in DebugxMemberInfoAsset member)
        {
            var values = new List<string>();
            if (Prints(member) != member.enableDefault) values.Add(member.enableDefault ? EditorText.Prints : EditorText.PrintsNot);
            if (LowestLevel(member) != member.minLevelDefault)
                values.Add(DebugxStaticDataEditor.LevelNames[Mathf.Clamp((int)member.minLevelDefault, 0, 2)].text);
            return EditorText.ProjectValue.Format(string.Join(EditorText.ListSeparator, values));
        }

        // ---------- Changes 修改 ----------

        private static void SetPrint(int key, bool prints)
        {
            MemberEnableDefaultDic[key] = prints;
            DebugxStaticData.SaveMemberEnableDefaultDicPrefs();
            Apply();
        }

        private static void SetPrintAll(bool prints)
        {
            foreach (DebugxMemberInfoAsset member in Members.All) MemberEnableDefaultDic[member.key] = prints;
            DebugxStaticData.SaveMemberEnableDefaultDicPrefs();
            Apply();
        }

        private static void SetLevel(int key, DebugxLogLevel level)
        {
            MemberMinLevelDefaultDic[key] = level;
            DebugxStaticData.SaveMemberMinLevelDefaultDicPrefs();
            Apply();
        }

        // The members follow the project again; the switches (RevertAll) only take over its values.
        // 成员重新跟着项目走；开关（RevertAll）只是改成项目的值。
        private static void RevertMember(int key)
        {
            if (MemberEnableDefaultDic.Remove(key)) DebugxStaticData.SaveMemberEnableDefaultDicPrefs();
            if (MemberMinLevelDefaultDic.Remove(key)) DebugxStaticData.SaveMemberMinLevelDefaultDicPrefs();
            Apply();
        }

        private static void RevertAll()
        {
            DebugxSwitches.Of(SettingsAsset).SaveAsMine();
            DebugxStaticData.ResetPreferencesMembers();
            Apply();
        }

        private static void Apply()
        {
            // In ApplyTo, it checks if running in the Editor to use user preferences instead of DebugxProjectSettingsAsset configuration.
            // ApplyTo中会判断如果在Editor就使用用户偏好设置，而不是使用DebugxProjectSettingsAsset配置。
            if (SettingsAsset != null)
                SettingsAsset.ApplyTo(DebugxProjectSettings.Instance);
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Editor
{
    static class DebugxPreferencesProvider
    {
        private const string PagePath = "Preferences/Debugx";

        private static SettingsProvider _settingsProvider;
        private static DebugxProjectSettings Settings => DebugxProjectSettings.Instance;
        private static DebugxProjectSettingsAsset SettingsAsset => DebugxProjectSettingsAsset.Instance;
        private static Dictionary<int, bool> MemberEnableDefaultDic => DebugxStaticData.MemberEnableDefaultDicPrefs;
        private static Dictionary<int, DebugxLogLevel> MemberMinLevelDefaultDic => DebugxStaticData.MemberMinLevelDefaultDicPrefs;
        private static FadeArea _faMemberEnableSetting;
        private static bool _isInitGUI;
        private static ReorderableList _membersList;

        internal static void Open() => SettingsService.OpenUserPreferences(PagePath);

        [SettingsProvider]
        public static SettingsProvider DebugxPreferencesProviderCreate()
        {
            if (_settingsProvider == null)
            {
                _isInitGUI = false;

                _settingsProvider = new SettingsProvider(PagePath, SettingsScope.User)
                {
                    label = "Debugx",
                    activateHandler = Enable,
                    guiHandler = Draw,
                    deactivateHandler = Disable,
                };
            }

            return _settingsProvider;
        }

        private static void Enable(string searchContext, VisualElement rootElement)
        {
            DebugxProjectSettingsAssetEditor.CheckDebugxProjectSettingsAsset();
        }

        private static void Disable()
        {
        }

        private static void Draw(string searchContext)
        {
            if (SettingsAsset == null) return;

            if (!_isInitGUI)
            {
                _isInitGUI = true;

                _faMemberEnableSetting = new FadeArea(_settingsProvider, DebugxStaticData.FaMemberEnableSettingOpen);
                _membersList = new ReorderableList(Settings.members, typeof(DebugxMemberInfo), false, true, false, false)
                {
                    drawHeaderCallback = DrawMembersHeader,
                    drawElementCallback = DrawMembersElement,
                    elementHeight = 20f,
                };
            }
            else if (_membersList != null && !ReferenceEquals(_membersList.list, Settings.members))
            {
                // Settings.members 在 ApplyTo 时会被替换为新数组，重新指向以避免列表显示陈旧数据/数量不一致。
                // Settings.members is replaced with a new array on ApplyTo; resync so the list doesn't show stale data.
                _membersList.list = Settings.members;
            }

            GUILayoutEx.DebugxDefineMissingWarning();

            EditorGUILayout.HelpBox(EditorText.PreferencesNote, MessageType.Info);
            GUILayoutEx.OpenButtons(EditorText.OpenProjectSettings, DebugxProjectSettingsProvider.Open);

            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = DebugxStaticDataEditor.LabelWidth;

            EditorGUI.BeginDisabledGroup(!DebugxStaticData.CanResetPreferences);
            if (GUILayout.Button(EditorText.ResetToDefault))
            {
                if (EditorUtility.DisplayDialog(EditorText.ResetToDefault, EditorText.ResetToDefaultConfirm,
                        EditorText.Ok, EditorText.Cancel))
                {
                    ResetPreferences();
                    Apply();
                }
            }

            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.Interface, GUIStyleEx.TitleStyle2);
            DebugxEditorLanguage.Setting = (DebugxLanguage)EditorGUILayout.Popup(
                new GUIContent(EditorText.Language, EditorText.LanguageTooltip), (int)DebugxEditorLanguage.Setting,
                new[]
                {
                    new GUIContent(EditorText.LanguageSystem), new GUIContent(EditorText.LanguageChinese),
                    new GUIContent(EditorText.LanguageEnglish),
                });

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.SwitchesAtStartup, GUIStyleEx.TitleStyle2);

            EditorGUI.BeginChangeCheck();

            DebugxStaticData.EnableLogDefaultPrefs = GUILayoutEx.Toggle(EditorText.PrintLogs,
                EditorText.TipEnableLog, DebugxStaticData.EnableLogDefaultPrefs);
            DebugxStaticData.EnableLogMemberDefaultPrefs = GUILayoutEx.Toggle(EditorText.PrintMemberLogs,
                EditorText.TipEnableLogMember, DebugxStaticData.EnableLogMemberDefaultPrefs);
            DebugxStaticData.AllowUnregisteredMember = GUILayoutEx.Toggle(EditorText.AllowUnregistered,
                EditorText.TipAllowUnregistered, DebugxStaticData.AllowUnregisteredMember);
            DebugxStaticData.LogThisKeyMemberOnlyDefaultPrefs = GUILayoutEx.IntField(EditorText.PrintOnlyOneMember,
                EditorText.TipPrintOnlyOneMember,
                DebugxStaticData.LogThisKeyMemberOnlyDefaultPrefs);

            EditorGUILayout.Space();

            _faMemberEnableSetting.Begin();
            _faMemberEnableSetting.Header(EditorText.WhichMembersPrint);
            DebugxStaticData.FaMemberEnableSettingOpen = _faMemberEnableSetting.BeginFade();
            if (DebugxStaticData.FaMemberEnableSettingOpen)
            {
                if (Settings.members != null && Settings.members.Length > 0)
                {
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button(EditorText.EnableAll)) SetMemberEnableDefaultDicAll(true);
                    if (GUILayout.Button(EditorText.DisableAll)) SetMemberEnableDefaultDicAll(false);
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.HelpBox(EditorText.MinLevelNote, MessageType.None);

                    _membersList.DoLayoutList();
                }
                else
                    EditorGUILayout.LabelField(EditorText.NoMembers);
            }

            _faMemberEnableSetting.End();


            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.LogFiles, GUIStyleEx.TitleStyle2);
            DebugxStaticData.LogOutputPrefs = GUILayoutEx.Toggle(EditorText.WriteLogFiles, EditorText.TipWriteLogFiles,
                DebugxStaticData.LogOutputPrefs);
            EditorGUI.BeginDisabledGroup(!DebugxStaticData.LogOutputPrefs);
            DebugxStaticData.EnableLogStackTracePrefs = GUILayoutEx.Toggle(EditorText.StackTraceLogs,
                EditorText.TipStackTraceLogs, DebugxStaticData.EnableLogStackTracePrefs);
            DebugxStaticData.EnableWarningStackTracePrefs = GUILayoutEx.Toggle(EditorText.StackTraceWarnings,
                EditorText.TipStackTraceWarnings, DebugxStaticData.EnableWarningStackTracePrefs);
            DebugxStaticData.EnableErrorStackTracePrefs = GUILayoutEx.Toggle(EditorText.StackTraceErrors,
                EditorText.TipStackTraceErrors, DebugxStaticData.EnableErrorStackTracePrefs);
            DebugxStaticData.RecordAllNonDebugxLogsPrefs = GUILayoutEx.Toggle(EditorText.RecordNonDebugx,
                EditorText.TipRecordNonDebugx, DebugxStaticData.RecordAllNonDebugxLogsPrefs);
            EditorGUI.EndDisabledGroup();

            // Still call the save method of DebugxProjectSettingsAsset, which will prioritize using Prefs when in UNITY_EDITOR.
            // 还是调用DebugxProjectSettingsAsset的保存，里面会判断在UNITY_EDITOR时优先使用Prefs。
            if (EditorGUI.EndChangeCheck())
            {
                DebugxStaticData.CanResetPreferences = true;
                Apply();
            }

            EditorGUIUtility.labelWidth = labelWidth;
            EditorGUILayout.Space(16f);
        }

        /// <summary>
        /// Reset user settings.
        /// 重置用户设置。
        /// </summary>
        private static void ResetPreferences()
        {
            if (!DebugxStaticData.CanResetPreferences) return;
            DebugxStaticData.ResetPreferences();
            DebugxStaticData.CanResetPreferences = false;
        }

        private static void DrawMembersHeader(Rect rect)
        {
            var buttonRect = rect;
            buttonRect.x += rect.width - 140f;
            buttonRect.width = 140f;
            buttonRect.y += 1f;
            buttonRect.height -= 2f;

            var titleRect = rect;
            titleRect.width -= buttonRect.width;
            GUI.Label(titleRect, new GUIContent(EditorText.MemberColumn, EditorText.MemberColumnTooltip));

            EditorGUI.BeginDisabledGroup(!DebugxStaticData.CanResetPreferencesMembers);
            if (GUI.Button(buttonRect, new GUIContent(EditorText.ResetMembers, EditorText.ResetMembersTooltip)))
            {
                // Remove focus. 移除焦点。
                GUI.FocusControl("");
                DebugxStaticData.ResetPreferencesMembers();
                DebugxStaticData.CanResetPreferencesMembers = false;
                Apply();
            }

            EditorGUI.EndDisabledGroup();
        }

        private static void DrawMembersElement(Rect rect, int index, bool isActive, bool isFocused)
        {
            if (index >= Settings.members.Length) return;

            const float idWidth = 90f;
            const float levelWidth = 120f;
            const float enableWidth = 30f;
            const float interval = 5f;

            var info = Settings.members[index];
            // This list edits the default, so a member without one falls back to its configured default, not to the runtime
            // switch (which differs during Play).
            // 此列表编辑的是默认值，没有记录的成员回退到其配置的默认值，而非运行时开关（Play 期间两者可能不同）。
            bool enable = MemberEnableDefaultDic.ContainsKey(info.key)
                ? MemberEnableDefaultDic[info.key]
                : info.enableDefault;

            Rect idRect = rect;
            idRect.width = idWidth;
            GUI.Label(idRect, $"[{info.key}]");

            Rect signatureRect = rect;
            signatureRect.x += idWidth + interval;
            signatureRect.width = rect.width - idWidth - interval - levelWidth - interval - enableWidth - interval;
            GUI.Label(signatureRect, $"{(string.IsNullOrEmpty(info.signature) ? "Member" : info.signature)}");

            Rect levelRect = rect;
            levelRect.x = signatureRect.xMax + interval;
            levelRect.y += 2f; // popups are drawn at the top of their rect, labels and toggles in the middle. 下拉框画在区域顶部，文字与勾选框居中。
            levelRect.width = levelWidth;

            DebugxLogLevel level = MemberMinLevelDefaultDic.TryGetValue(info.key, out DebugxLogLevel own) ? own : info.minLevelDefault;
            var newLevel = (DebugxLogLevel)EditorGUI.IntPopup(levelRect, (int)level,
                DebugxStaticDataEditor.LevelNames, DebugxStaticDataEditor.LevelValues);
            if (newLevel != level)
            {
                MemberMinLevelDefaultDic[info.key] = newLevel;

                DebugxStaticData.SaveMemberMinLevelDefaultDicPrefs();
                DebugxStaticData.CanResetPreferencesMembers = true;
                Apply();
            }

            Rect enableRect = rect;
            enableRect.x = levelRect.xMax + interval;
            enableRect.width = enableWidth;

            bool newEnable = EditorGUI.Toggle(enableRect, enable);
            if (newEnable != enable)
            {
                SetMemberEnableDefaultDic(info.key, newEnable);

                DebugxStaticData.SaveMemberEnableDefaultDicPrefs();
                DebugxStaticData.CanResetPreferencesMembers = true;
                Apply();
            }
        }

        private static void SetMemberEnableDefaultDic(int key, bool enable)
        {
            MemberEnableDefaultDic[key] = enable;
        }

        private static void SetMemberEnableDefaultDicAll(bool enable)
        {
            for (int i = 0; i < Settings.members.Length; i++)
            {
                SetMemberEnableDefaultDic(Settings.members[i].key, enable);
            }

            DebugxStaticData.SaveMemberEnableDefaultDicPrefs();
            DebugxStaticData.CanResetPreferencesMembers = true;
            // 与单项开关路径一致：批量修改后也需 Apply()，否则运行时成员开关不会生效。
            // Match the per-item path: batch changes must Apply() too, otherwise runtime member switches won't take effect.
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
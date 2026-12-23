using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Editor
{
    static class DebugxProjectSettingsProvider
    {
        private const string PagePath = "Project/Debugx";

        private static SettingsProvider _settingsProvider;
        private static DebugxProjectSettingsAsset SettingsAsset => DebugxProjectSettingsAsset.Instance;
        private static readonly List<FadeArea> _memberInfosFadeAreaPool = new();
        private static FadeArea _faMemberConfigSetting;
        private static bool _isInitGUI;
        private static bool _assetIsDirty;

        // Unsaved changes. The static flag is lost on a domain reload (e.g. saving a script); the asset's own dirty flag is not.
        // 是否有未保存的修改。静态标记会在域重载（如保存脚本）后丢失，资源自身的脏标记不会。
        private static bool HasUnsavedChanges => _assetIsDirty || (SettingsAsset && EditorUtility.IsDirty(SettingsAsset));

        private const float ButtonWidth1 = 100f;
        private const float ButtonWidth2 = 150f;
        private const float ButtonWidth3 = 200f;

        internal static void Open() => SettingsService.OpenProjectSettings(PagePath);

        [SettingsProvider]
        public static SettingsProvider DebugxProjectSettingsProviderCreate()
        {
            if (_settingsProvider == null)
            {
                _isInitGUI = false;

                _settingsProvider = new SettingsProvider(PagePath, SettingsScope.Project)
                {
                    label = "Debugx",
                    activateHandler = Enable,
                    guiHandler = Draw,
                    deactivateHandler = Disable,
                };
            }

            return _settingsProvider;
        }

        // Registered once (not per page open): an undo can happen after the settings page is closed.
        // 只注册一次（不随页面打开）：撤销可能在设置页关闭之后发生。
        [InitializeOnLoadMethod]
        private static void RegisterUndo() => Undo.undoRedoPerformed += OnUndoRedo;

        // Undo/redo only restores the asset in memory; save it, re-apply it and regenerate DebugxLogger like any other edit.
        // 撤销/重做只在内存中还原资源；像其他修改一样保存、重新应用并重新生成 DebugxLogger。
        private static void OnUndoRedo()
        {
            if (SettingsAsset && EditorUtility.IsDirty(SettingsAsset)) SaveCheck();
        }

        private static void Enable(string searchContext, VisualElement rootElement)
        {
            DebugxProjectSettingsAssetEditor.CheckDebugxProjectSettingsAsset();

            DebugxStaticDataEditor.OnAutoSaveChange -= OnAutoSaveChange; // activated twice: still one subscription. 重复激活时仍只订阅一次。
            DebugxStaticDataEditor.OnAutoSaveChange += OnAutoSaveChange;
        }

        private static void Disable()
        {
            Apply();

            DebugxStaticDataEditor.OnAutoSaveChange -= OnAutoSaveChange;
        }

        private static void Draw(string searchContext)
        {
            if (SettingsAsset == null) return;

            if (!_isInitGUI)
            {
                // Some initialization involving GUI classes must be called within OnGUI.
                // 一些初始化内容调用到GUI类，必须在OnGUI内调用。
                _isInitGUI = true;
                ResetWindowData();
            }

            GUILayoutEx.DebugxDefineMissingWarning();

            EditorGUILayout.HelpBox(EditorText.ProjectSettingsNote, MessageType.Info);
            GUILayoutEx.OpenButtons(EditorText.MySettings, DebugxPreferencesProvider.Open);

            EditorGUILayout.BeginHorizontal();

            DebugxStaticDataEditor.AutoSave = GUILayoutEx.Toggle(
                EditorText.AutoSave, EditorText.AutoSaveTooltip, DebugxStaticDataEditor.AutoSave);
            EditorGUI.BeginDisabledGroup(!HasUnsavedChanges);
            if (GUILayout.Button(EditorText.Save, GUILayout.Width(ButtonWidth1)))
                Apply();
            EditorGUI.EndDisabledGroup();

            GUILayout.FlexibleSpace(); // Push the Save button to the left side. // 将保存按钮推到左侧。

            if (GUILayout.Button(EditorText.ResetSwitches, GUILayout.Width(ButtonWidth3))
                && ConfirmDialog(EditorText.ResetSwitches, EditorText.ResetSwitchesConfirm))
            {
                Undo.RecordObject(SettingsAsset, "ResetToDefault");
                ResetProjectSettings();
                SaveCheck();
            }

            EditorGUILayout.EndHorizontal();

            // Only below the top row, whose checkbox sits next to its label. 只用于首行以下；首行的勾选框挨着自己的文字。
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = DebugxStaticDataEditor.LabelWidth;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.ConfigAsset, GUIStyleEx.TitleStyle3);
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.ObjectField("", SettingsAsset, typeof(DebugxProjectSettingsAsset), false);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space();

            // Confirm whether any parameters have been modified.
            // 确认是否修改任何参数。
            BeginChangeCheck();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.SwitchesAtStartup, GUIStyleEx.TitleStyle2);

            SettingsAsset.enableLogDefault = ToggleUndo(
                EditorText.PrintLogs, EditorText.TipEnableLog, SettingsAsset.enableLogDefault);
            SettingsAsset.enableLogMemberDefault = ToggleUndo(
                EditorText.PrintMemberLogs, EditorText.TipEnableLogMember, SettingsAsset.enableLogMemberDefault);
            SettingsAsset.allowUnregisteredMember = ToggleUndo(
                EditorText.AllowUnregistered, EditorText.TipAllowUnregistered, SettingsAsset.allowUnregisteredMember);
            SettingsAsset.logThisKeyMemberOnlyDefault = IntFieldUndo(
                EditorText.PrintOnlyOneMember, EditorText.TipPrintOnlyOneMember, SettingsAsset.logThisKeyMemberOnlyDefault);

            // Member configuration modification.
            // 成员配置修改。
            DrawMemberConfigSetting();

            EndChangeCheck(); // the rules are saved by DrawMemberRules itself. 规则由 DrawMemberRules 自己保存。
            DrawMemberRules();
            BeginChangeCheck();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.LogFiles, GUIStyleEx.TitleStyle2);
            SettingsAsset.logOutput =
                ToggleUndo(EditorText.WriteLogFiles, EditorText.TipWriteLogFiles, SettingsAsset.logOutput);
            EditorGUI.BeginDisabledGroup(!SettingsAsset.logOutput);
            SettingsAsset.enableLogStackTrace = ToggleUndo(EditorText.StackTraceLogs,
                EditorText.TipStackTraceLogs, SettingsAsset.enableLogStackTrace);
            SettingsAsset.enableWarningStackTrace = ToggleUndo(EditorText.StackTraceWarnings,
                EditorText.TipStackTraceWarnings, SettingsAsset.enableWarningStackTrace);
            SettingsAsset.enableErrorStackTrace = ToggleUndo(EditorText.StackTraceErrors,
                EditorText.TipStackTraceErrors, SettingsAsset.enableErrorStackTrace);
            SettingsAsset.recordAllNonDebugxLogs = ToggleUndo(EditorText.RecordNonDebugx,
                EditorText.TipRecordNonDebugx, SettingsAsset.recordAllNonDebugxLogs);
            EditorGUI.EndDisabledGroup();

            EndChangeCheck();

            EditorGUIUtility.labelWidth = labelWidth;
            EditorGUILayout.Space(16f);
        }

        private static void DrawMemberConfigSetting()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.Members, GUIStyleEx.TitleStyle2);

            string duplicateKeys = DebugxProjectSettingsAssetEditor.DescribeDuplicateMemberKeys(SettingsAsset);
            if (duplicateKeys != null)
            {
                EditorGUILayout.HelpBox(EditorText.DuplicateKeys.Format(duplicateKeys), MessageType.Error);
            }

            _faMemberConfigSetting.Begin();
            _faMemberConfigSetting.Header(EditorText.MemberList);

            DebugxStaticDataEditor.FaMemberConfigSettingOpen = _faMemberConfigSetting.BeginFade();
            if (DebugxStaticDataEditor.FaMemberConfigSettingOpen)
            {
                EditorGUILayout.BeginHorizontal();
                EndChangeCheck(); // 将生成代码按钮操作排除在外。 // Exclude the generate code button operation.
                if (GUILayout.Button(new GUIContent(EditorText.RegenerateLogger, EditorText.RegenerateLoggerTooltip),
                        EditorStyles.miniButtonLeft, GUILayout.Width(ButtonWidth3)))
                {
                    // 保存成功时也会重新生成代码。没成功保存时主动调用生成代码。
                    // Code will be regenerated when saved successfully. If saving fails, code generation is called proactively.
                    if (!Apply())
                    {
                        DebugxLoggerCodeGenerator.GenerateDebugxLoggerClass();
                        AssetDatabase.Refresh();
                    }
                }
                BeginChangeCheck();
                
                GUILayout.FlexibleSpace();
                
                if (GUILayout.Button(new GUIContent(EditorText.ResetMemberSwitches, EditorText.ResetMemberSwitchesTooltip),
                        GUILayout.Width(ButtonWidth3)))
                {
                    if (ConfirmDialog(EditorText.ResetMemberSwitches, EditorText.ResetMemberSwitchesConfirm))
                    {
                        Undo.RecordObject(SettingsAsset, "ResetMembersPartConfig");
                        ResetProjectSettingsMembers();
                    }
                }

                if (GUILayout.Button(new GUIContent(EditorText.AdaptColors, EditorText.AdaptColorsTooltip),
                        GUILayout.Width(ButtonWidth3)))
                {
                    if (ConfirmDialog(EditorText.AdaptColors, EditorText.AdaptColorsConfirm))
                    {
                        Undo.RecordObject(SettingsAsset, "AdaptColorByEditorSkin");

                        ColorDispenser.AdaptColorByEditorSkin();
                    }
                }

                EditorGUILayout.EndHorizontal();
                EditorGUILayout.HelpBox(EditorText.MinLevelNote, MessageType.None);

                // Default members.
                // 默认成员。
                if (SettingsAsset.defaultMemberAssets != null)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(EditorText.PresetMembers, GUIStyleEx.TitleStyle3);
                    if (GUILayout.Button(new GUIContent(EditorText.RestorePresets, EditorText.RestorePresetsTooltip),
                            GUILayout.Width(ButtonWidth3)))
                    {
                        if (ConfirmDialog(EditorText.RestorePresets, EditorText.RestorePresetsConfirm))
                        {
                            Undo.RecordObject(SettingsAsset, "ResetDefaultMembers");
                            SettingsAsset.ResetMembers(true, false);
                        }
                    }

                    EditorGUILayout.EndHorizontal();

                    for (int i = 0; i < SettingsAsset.defaultMemberAssets.Length; i++)
                    {
                        DebugxMemberInfoAsset mInfo = SettingsAsset.defaultMemberAssets[i];

                        if (i >= _memberInfosFadeAreaPool.Count)
                        {
                            // Undo operation may cause memberInfosFadeAreaPool count to be incorrect.
                            // Undo回退可能导致memberInfosFadeAreaPool数量不正确。
                            ResetWindowData();
                            break;
                        }

                        var faTemp = _memberInfosFadeAreaPool[i];
                        faTemp.Begin();
                        faTemp.Header(string.IsNullOrEmpty(mInfo.signature)
                            ? $"Member {mInfo.key}"
                            : mInfo.signature);
                        bool fadeAreaOpenCached = DebugxMemberInfoAssetEditor.SetFadeAreaOpenCached(SettingsAsset.defaultMemberAssets[i].key,faTemp.BeginFade());
                        if (fadeAreaOpenCached)
                            DrawMemberInfo(ref SettingsAsset.defaultMemberAssets[i], true, true);
                        faTemp.End();
                    }
                }

                // Custom members.
                // 自定义成员。
                EditorGUILayout.Space();
                EditorGUILayout.BeginHorizontal();
                
                EditorGUILayout.LabelField(EditorText.CustomMembers, GUIStyleEx.TitleStyle3);
                
                if (GUILayout.Button(EditorText.AddMember, GUILayout.Width(ButtonWidth3)))
                {
                    Undo.RecordObject(SettingsAsset, "AddMember");

                    // Create new member. // 创建新成员。
                    AutoGetMemberKey(out int newKey);
                    DebugxMemberInfoAsset mInfo = new DebugxMemberInfoAsset(newKey);

                    // Add to the end of the array. // 添加到数组末尾。
                    List<DebugxMemberInfoAsset> memberInfos = SettingsAsset.customMemberAssets != null
                        ? new List<DebugxMemberInfoAsset>(SettingsAsset.customMemberAssets)
                        : new List<DebugxMemberInfoAsset>();
                    memberInfos.Add(mInfo);
                    SettingsAsset.customMemberAssets = memberInfos.ToArray();

                    OnAddMemberInfo(mInfo);
                }
                
                GUILayout.FlexibleSpace();
                
                if (GUILayout.Button(new GUIContent(EditorText.ReassignColors, EditorText.ReassignColorsTooltip),
                        GUILayout.Width(ButtonWidth3)))
                {
                    if (ConfirmDialog(EditorText.ReassignColors, EditorText.ReassignColorsConfirm))
                    {
                        Undo.RecordObject(SettingsAsset, "AutomaticallyReassignColors");
                        ColorDispenser.AutomaticallyReassignColors();
                    }
                }

                EditorGUILayout.EndHorizontal();

                if (SettingsAsset && SettingsAsset.customMemberAssets != null)
                {
                    int removeIndex = -1;

                    for (int i = 0; i < SettingsAsset.customMemberAssets.Length; i++)
                    {
                        int index = i + SettingsAsset.DefaultMemberAssetsLength;
                        if (index >= _memberInfosFadeAreaPool.Count)
                        {
                            // Undoing the operation may result in incorrect memberInfosFadeAreaPool quantity.
                            // Undo回退可能导致memberInfosFadeAreaPool数量不正确。
                            ResetWindowData();
                            break;
                        }

                        var faTemp = _memberInfosFadeAreaPool[index];
                        DebugxMemberInfoAsset mInfo = SettingsAsset.customMemberAssets[i];

                        faTemp.Begin();
                        GUILayout.BeginHorizontal();
                        faTemp.Header(string.IsNullOrEmpty(mInfo.signature) ? $"Member {mInfo.key}" : mInfo.signature, 320);
                        GUILayout.FlexibleSpace(); // Push the button to the right side. // 将按钮推到右侧。
                        string memberName = string.IsNullOrEmpty(mInfo.signature) ? $"Member {mInfo.key}" : mInfo.signature;
                        if (GUILayoutEx.ButtonRed(EditorText.DeleteMember, GUILayout.Width(ButtonWidth1))
                            && ConfirmDialog(EditorText.DeleteMember, EditorText.DeleteMemberConfirm.Format(memberName)))
                        {
                            removeIndex = i;
                        }

                        GUILayout.EndHorizontal();

                        bool mInfoFadeAreaOpenCached = DebugxMemberInfoAssetEditor.SetFadeAreaOpenCached(mInfo.key, faTemp.BeginFade());
                        if (mInfoFadeAreaOpenCached)
                        {
                            DrawMemberInfo(ref mInfo);
                        }

                        // refresh data. // 更新数据。
                        if (SettingsAsset.customMemberAssets != null && i < SettingsAsset.customMemberAssets.Length)
                        {
                            //The switch status of FadeArea can be changed directly without the need for confirmation and saving.
                            // FadeArea的开关状态直接改变不需要保存确认。
                            DebugxMemberInfoAssetEditor.SetFadeAreaOpenCached(
                                SettingsAsset.customMemberAssets[i].key,
                                mInfoFadeAreaOpenCached);
                        }
                        
                        SettingsAsset.customMemberAssets[i] = mInfo;

                        faTemp.End();
                    }

                    // Remove. // 移除。
                    if (removeIndex >= 0)
                    {
                        Undo.RecordObject(SettingsAsset, "DeleteMember");
                        OnRemoveMemberInfo(removeIndex, SettingsAsset.customMemberAssets[removeIndex]);
                        List<DebugxMemberInfoAsset> mInfos = new(SettingsAsset.customMemberAssets);
                        mInfos.RemoveAt(removeIndex);
                        SettingsAsset.customMemberAssets = mInfos.ToArray();
                    }
                }
            }

            _faMemberConfigSetting.End();
        }

        #region Member Rules

        private static ReorderableList _memberRules;
        private static GUIContent[] _ruleMemberNames;
        private static int[] _ruleMemberKeys;

        private static void DrawMemberRules()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(EditorText.MemberRules, GUIStyleEx.TitleStyle2);
            EditorGUILayout.HelpBox(EditorText.MemberRulesNote, MessageType.Info);

            if (_memberRules == null || _memberRules.serializedProperty.serializedObject.targetObject != SettingsAsset)
            {
                var serialized = new SerializedObject(SettingsAsset);
                _memberRules = new ReorderableList(serialized, serialized.FindProperty(nameof(SettingsAsset.memberRules)))
                {
                    drawHeaderCallback = DrawMemberRuleHeader,
                    drawElementCallback = DrawMemberRule,
                    onAddCallback = AddMemberRule,
                };
            }

            CollectRuleMembers();
            SerializedObject rules = _memberRules.serializedProperty.serializedObject;
            rules.Update();
            _memberRules.DoLayoutList();
            bool changed = rules.ApplyModifiedProperties(); // records the undo too. 同时记录撤销。

            for (int i = 0; i < _memberRules.serializedProperty.arraySize; i++)
            {
                if (RuleWorks(_memberRules.serializedProperty.GetArrayElementAtIndex(i))) continue;
                EditorGUILayout.HelpBox(EditorText.RulesWithoutEffect, MessageType.Warning);
                break;
            }

            if (changed) SaveCheck();
        }

        private static void CollectRuleMembers()
        {
            var names = new List<GUIContent>();
            var keys = new List<int>();
            void Add(DebugxMemberInfoAsset[] members)
            {
                if (members == null) return;
                foreach (DebugxMemberInfoAsset m in members)
                {
                    names.Add(new GUIContent($"[{m.key}] {(string.IsNullOrEmpty(m.signature) ? "Member" : m.signature)}"));
                    keys.Add(m.key);
                }
            }

            Add(SettingsAsset.defaultMemberAssets);
            Add(SettingsAsset.customMemberAssets);
            _ruleMemberNames = names.ToArray();
            _ruleMemberKeys = keys.ToArray();
        }

        private static bool RuleWorks(SerializedProperty rule)
        {
            string match = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.match)).stringValue;
            bool textStart = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.type)).intValue == (int)DebugxMemberRuleType.TextStart;
            return !(textStart ? string.IsNullOrEmpty(match) : string.IsNullOrWhiteSpace(match))
                && System.Array.IndexOf(_ruleMemberKeys, rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.memberKey)).intValue) >= 0;
        }

        private static (Rect Type, Rect Match, Rect Member) RuleColumns(Rect rect)
        {
            const float typeWidth = 120f, memberWidth = 150f, gap = 4f;
            rect.height = EditorGUIUtility.singleLineHeight;
            return (new Rect(rect.x, rect.y, typeWidth, rect.height),
                new Rect(rect.x + typeWidth + gap, rect.y, rect.width - typeWidth - memberWidth - gap * 2, rect.height),
                new Rect(rect.xMax - memberWidth, rect.y, memberWidth, rect.height));
        }

        private static void DrawMemberRuleHeader(Rect rect)
        {
            rect.xMin += ReorderableList.Defaults.dragHandleWidth - ReorderableList.Defaults.padding;
            (Rect type, Rect match, Rect member) = RuleColumns(rect);
            EditorGUI.LabelField(type, EditorText.RuleType);
            EditorGUI.LabelField(match, EditorText.RuleMatch);
            EditorGUI.LabelField(member, EditorText.RuleMember);
        }

        private static readonly int[] RuleTypes =
        {
            (int)DebugxMemberRuleType.TextStart, (int)DebugxMemberRuleType.Namespace, (int)DebugxMemberRuleType.Assembly,
        };

        private static void DrawMemberRule(Rect rect, int index, bool isActive, bool isFocused)
        {
            SerializedProperty rule = _memberRules.serializedProperty.GetArrayElementAtIndex(index);
            SerializedProperty key = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.memberKey));
            rect.y += 2f;
            (Rect type, Rect match, Rect member) = RuleColumns(rect);

            GUIContent[] names = _ruleMemberNames;
            int[] keys = _ruleMemberKeys;
            if (System.Array.IndexOf(keys, key.intValue) < 0)
            {
                ArrayUtility.Add(ref names, new GUIContent(EditorText.RuleDeletedMember.Format(key.intValue)));
                ArrayUtility.Add(ref keys, key.intValue);
            }

            bool works = RuleWorks(rule);
            if (!works) GUIUtilityEx.PushTintBg(Color.red);
            var typeNames = new[]
            {
                new GUIContent(EditorText.RuleTextStart), new GUIContent(EditorText.RuleNamespace), new GUIContent(EditorText.RuleAssembly),
            };
            EditorGUI.IntPopup(type, rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.type)), typeNames, RuleTypes, GUIContent.none);
            // Delayed: with Auto Save on, every change writes the asset. 延迟提交：开着自动保存时，每次改动都会写资源。
            EditorGUI.DelayedTextField(match, rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.match)), GUIContent.none);
            EditorGUI.IntPopup(member, key, names, keys, GUIContent.none);
            if (!works) GUIUtilityEx.PopTintBg();
        }

        private static void AddMemberRule(ReorderableList list)
        {
            int index = list.serializedProperty.arraySize++;
            list.index = index;
            SerializedProperty rule = list.serializedProperty.GetArrayElementAtIndex(index); // starts as a copy of the last one. 初始是上一条的副本。
            rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.match)).stringValue = string.Empty;
            if (index == 0 && _ruleMemberKeys.Length > 0)
                rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.memberKey)).intValue = _ruleMemberKeys[_ruleMemberKeys.Length - 1];
        }

        #endregion

        private static void DrawMemberInfo(ref DebugxMemberInfoAsset mInfo, bool lockSignature = false, bool lockKey = false)
        {
            mInfo.enableDefault = ToggleUndo(EditorText.Print, EditorText.TipPrint, mInfo.enableDefault);

            var minLevelNew = (DebugxLogLevel)EditorGUILayout.IntPopup(
                new GUIContent(EditorText.LowestLevel, EditorText.TipLowestLevel + "\n" + EditorText.MinLevelNote),
                (int)mInfo.minLevelDefault, DebugxStaticDataEditor.LevelNames, DebugxStaticDataEditor.LevelValues);
            if (minLevelNew != mInfo.minLevelDefault)
            {
                Undo.RecordObject(SettingsAsset, "DebugxSettingsProvider Min Level Set");
                mInfo.minLevelDefault = minLevelNew;
            }

            //signature. //签名。
            EditorGUI.BeginDisabledGroup(lockSignature);
            string signatureNew = EditorGUILayout.DelayedTextField(
                new GUIContent(EditorText.Name, EditorText.TipName),
                mInfo.signature);
            if (signatureNew != mInfo.signature)
            {
                //Confirm if it is a duplicate. // 确认是否重复。
                CheckMemberSignatureRepetition(ref signatureNew, mInfo.signature);
                mInfo.signature = signatureNew;

                Undo.RecordObject(SettingsAsset, "DebugxSettingsProvider Text Set");
            }

            EditorGUI.EndDisabledGroup();
            mInfo.logSignature = ToggleUndo(EditorText.WriteName, EditorText.TipWriteName, mInfo.logSignature);

            // Print key. // 打印密钥。
            EditorGUI.BeginDisabledGroup(lockKey);
            int changeKey = EditorGUILayout.DelayedIntField(new GUIContent(EditorText.Key, EditorText.TipKey), mInfo.key);
            if (changeKey != mInfo.key)
            {
                if (changeKey <= 0) changeKey = 1;

                bool setKey = true;

                // An invalid or duplicated key is replaced by a newly issued one (see AutoGetMemberKey).
                // Key 非法或重复时，改用新发放的 key（见 AutoGetMemberKey）。
                if (!DebugxProjectSettings.KeyValid(changeKey) || CheckMemberKeyRepetition(changeKey, mInfo.key))
                {
                    if (!AutoGetMemberKey(out changeKey, mInfo.key))
                    {
                        setKey = false;
                    }
                }

                if (setKey)
                {
                    Undo.RecordObject(SettingsAsset, "Member Key Change");
                    MoveMemberRules(SettingsAsset.memberRules, mInfo.key, changeKey);
                    mInfo.key = changeKey;
                }
            }

            EditorGUI.EndDisabledGroup();

            mInfo.header = TextFieldUndo(EditorText.HeaderText, EditorText.TipHeaderText, mInfo.header);

            EditorGUILayout.BeginHorizontal();
            mInfo.color = ColorFieldUndo(EditorText.MemberColor, EditorText.TipMemberColor, mInfo.color);
            if (GUILayout.Button(new GUIContent(EditorText.AdaptColor, EditorText.AdaptColorTooltip),
                    GUILayout.Width(ButtonWidth1)))
            {
                Undo.RecordObject(SettingsAsset, "AdaptColor Single");
                mInfo.color = ColorDispenser.GetMemberColorByEditorSkin(mInfo.color);
            }

            EditorGUILayout.EndHorizontal();
        }

        // A member whose key changes keeps its rules. 成员改了 key，归入它的规则跟着改。
        private static void MoveMemberRules(DebugxMemberRuleAsset[] rules, int oldKey, int newKey)
        {
            for (int i = 0; i < (rules?.Length ?? 0); i++)
                if (rules[i].memberKey == oldKey) rules[i].memberKey = newKey;
        }

        /// <summary>
        /// Reset the window data.
        /// 重置窗口数据。
        /// </summary>
        private static void ResetWindowData()
        {
            // This method makes use of GUI.skin.button. The GUI class can only be called within the OnGUI function and cannot be called in OnEnable.
            // 此方法内调用到了GUI.skin.button，GUI类必须在OnGUI才能调用，不能在OnEnable。

            _faMemberConfigSetting = new FadeArea(_settingsProvider, DebugxStaticDataEditor.FaMemberConfigSettingOpen);

            _memberInfosFadeAreaPool.Clear();

            if (SettingsAsset.defaultMemberAssets != null)
            {
                for (int i = 0; i < SettingsAsset.defaultMemberAssets.Length; i++)
                {
                    OnAddMemberInfo(SettingsAsset.defaultMemberAssets[i]);
                }
            }

            if (SettingsAsset.customMemberAssets != null)
            {
                for (int i = 0; i < SettingsAsset.customMemberAssets.Length; i++)
                {
                    OnAddMemberInfo(SettingsAsset.customMemberAssets[i]);
                }
            }
        }

        /// <summary>
        /// When adding a member information.
        /// 当添加一个成员信息时。
        /// </summary>
        /// <param name="info"></param>
        private static void OnAddMemberInfo(DebugxMemberInfoAsset info)
        {
            _memberInfosFadeAreaPool.Add(new FadeArea(_settingsProvider, DebugxMemberInfoAssetEditor.GetFadeAreaOpenCached(info.key)));
        }

        /// <summary>
        /// When a member information is removed.
        /// 当移除一个成员信息时。
        /// </summary>
        /// <param name="index"></param>
        /// <param name="info"></param>
        private static void OnRemoveMemberInfo(int index, DebugxMemberInfoAsset info)
        {
            DebugxMemberInfoAssetEditor.DeleteFadeAreaOpenCached(info.key);
            // 池布局为 [默认成员..., 自定义成员...]，自定义索引需偏移默认成员数量；用 DefaultMemberAssetsLength 而非硬编码 2，与绘制循环保持一致。
            // Pool layout is [defaults..., customs...]; offset by the default count. Use DefaultMemberAssetsLength (not a hardcoded 2) to match the draw loop.
            _memberInfosFadeAreaPool.RemoveAt(index + SettingsAsset.DefaultMemberAssetsLength);
        }

        private static void ResetProjectSettings()
        {
            // if (!EditorConfig.canResetProjectSettings) return;

            SettingsAsset.enableLogDefault = DebugxStaticData.EnableLogDefaultSet;
            SettingsAsset.enableLogMemberDefault = DebugxStaticData.EnableLogMemberDefaultSet;
            SettingsAsset.allowUnregisteredMember = DebugxStaticData.AllowUnregisteredMemberSet;
            SettingsAsset.logThisKeyMemberOnlyDefault = DebugxStaticData.LogThisKeyMemberOnlyDefaultSet;

            SettingsAsset.logOutput = DebugxStaticData.LogOutputSet;
            SettingsAsset.enableLogStackTrace = DebugxStaticData.EnableLogStackTraceSet;
            SettingsAsset.enableWarningStackTrace = DebugxStaticData.EnableWarningStackTraceSet;
            SettingsAsset.enableErrorStackTrace = DebugxStaticData.EnableErrorStackTraceSet;
            SettingsAsset.recordAllNonDebugxLogs = DebugxStaticData.RecordAllNonDebugxLogsSet;

            ResetProjectSettingsMembers();

            // EditorConfig.canResetProjectSettings = false;
        }

        private static void ResetProjectSettingsMembers()
        {
            if (SettingsAsset.defaultMemberAssets != null)
            {
                for (int i = 0; i < SettingsAsset.defaultMemberAssets.Length; i++)
                {
                    SettingsAsset.defaultMemberAssets[i].ResetToDefaultPart();
                }
            }

            if (SettingsAsset.customMemberAssets != null)
            {
                for (int i = 0; i < SettingsAsset.customMemberAssets.Length; i++)
                {
                    SettingsAsset.customMemberAssets[i].ResetToDefaultPart();
                }
            }
        }
        
        private static void BeginChangeCheck()
        {
            EditorGUI.BeginChangeCheck();
        }
        
        private static void EndChangeCheck()
        {
            if (EditorGUI.EndChangeCheck())
            {
                SaveCheck();
            }
        }

        private static void SaveCheck()
        {
            _assetIsDirty = true;

            if (DebugxStaticDataEditor.AutoSave)
            {
                Apply();
            }
        }

        private static void OnAutoSaveChange(bool enable)
        {
            // When switching to automatic saving mode, a storage operation will be performed automatically.
            // 变为自动保存时，自动进行一次存储。
            if (enable)
            {
                Apply();
            }
        }

        private static bool Apply()
        {
            // 仅折叠/展开（_fadeAreaHeaderIsDirty）只改变 UI 折叠态（存于个人设置），不改 asset 数据，
            // 因此不应触发落盘 + ApplyTo + 重生成代码。只有 asset 数据真正变更（_assetIsDirty）时才做重活。
            // Fold/expand only changes UI state (stored in the per-user settings), not asset data, so it must not trigger
            // a disk write + ApplyTo + codegen. Only do the heavy work when asset data actually changed.
            bool assetChanged = HasUnsavedChanges;
            _assetIsDirty = false;

            if (!assetChanged) return false;

            if (SettingsAsset != null)
            {
                EditorUtility.SetDirty(SettingsAsset);
                AssetDatabase.SaveAssetIfDirty(SettingsAsset);
                SettingsAsset.ApplyTo(DebugxProjectSettings.Instance);

                // Generate DebugxLogger class with member-specific Log methods.
                // 生成包含成员专用 Log 方法的 Debugx 类。
                DebugxLoggerCodeGenerator.GenerateDebugxLoggerClass();
            }

            return true;
        }

        /// <summary>
        /// Confirmation dialog (OK / Cancel) in the interface language.
        /// 按界面语言显示的确认对话框（确定 / 取消）。
        /// </summary>
        private static bool ConfirmDialog(string title, string message) =>
            EditorUtility.DisplayDialog(title.TrimEnd('…'), message, EditorText.Ok, EditorText.Cancel);

        #region MemberInfo

        private static readonly Regex _regexEndingDigit = new Regex(@"\d+$");

        // Check if the key for member information is duplicated. If it is duplicated, return true.
        // 确认成员信息的Key是否重复，重复时返回true。
        private static bool CheckMemberKeyRepetition(int key, int withoutKey = 0)
        {
            if (SettingsAsset.CustomMemberAssetsLength == 0) return false;

            for (int i = 0; i < SettingsAsset.CustomMemberAssetsLength; i++)
            {
                var m = SettingsAsset.customMemberAssets[i];
                if (m.key == withoutKey) continue;
                if (m.key == key)
                    return true;
            }

            return false;
        }

        private static void CheckMemberSignatureRepetition(ref string signature, string withoutSignature = "")
        {
            if (string.IsNullOrEmpty(signature)) return;

            for (int i = 0; i < SettingsAsset.CustomMemberAssetsLength; i++)
            {
                var m = SettingsAsset.customMemberAssets[i];
                if (string.Equals(m.signature, withoutSignature)) continue;
                if (string.Equals(m.signature, signature))
                {
                    GetSignatureUnique(ref signature, withoutSignature);
                    return;
                }
            }

            for (int i = 0; i < SettingsAsset.DefaultMemberAssetsLength; i++)
            {
                var m = SettingsAsset.defaultMemberAssets[i];
                if (string.Equals(m.signature, withoutSignature)) continue;
                if (string.Equals(m.signature, signature))
                {
                    GetSignatureUnique(ref signature, withoutSignature);
                    return;
                }
            }
        }

        private static void GetSignatureUnique(ref string signature, string withoutSignature = "")
        {
            string signatureOri = signature;
            string signatureBase = signature;
            int num = 1;
            Match match = _regexEndingDigit.Match(signatureBase);
            if (match.Length != 0)
            {
                int.TryParse(match.Value, out num);
                signatureBase = _regexEndingDigit.Replace(signatureBase, "");
            }

            string signatureNew = $"{signatureBase}{num}";
            while (signatureOri.Equals(signatureNew))
            {
                num++;
                signatureNew = $"{signatureBase}{num}";
                if (num == int.MaxValue)
                {
                    signatureNew = "";
                    break;
                }
            }

            signature = signatureNew;
            CheckMemberSignatureRepetition(ref signature, withoutSignature);
        }

        /// <summary>
        /// Issue a new member key: one above the highest key ever issued or in use, never a freed one — otherwise a
        /// deleted member's leftover Debugx.Log(key) calls and teammates' per-key mutes would silently apply to the new member.
        /// 发放一个新的成员 Key：比曾发放过或正在使用的最大 key 大 1，绝不复用空出来的 key——否则已删除成员残留的
        /// Debugx.Log(key) 调用与队友按 key 的静音设置会悄悄落到新成员头上。
        /// </summary>
        /// <param name="key">The new key. 新 key。</param>
        /// <param name="withoutKey">A key to ignore (the member being edited). 忽略的 key（正在编辑的成员）。</param>
        /// <returns>False when no key is left. 没有可用 key 时返回 false。</returns>
        private static bool AutoGetMemberKey(out int key, int withoutKey = 0)
        {
            int highest = SettingsAsset.lastIssuedMemberKey;
            for (int i = 0; i < SettingsAsset.CustomMemberAssetsLength; i++)
            {
                int k = SettingsAsset.customMemberAssets[i].key;
                if (k != withoutKey && k > highest) highest = k;
            }

            key = 0;
            if (highest == int.MaxValue) return false;

            key = highest + 1;
            SettingsAsset.lastIssuedMemberKey = key;
            return true;
        }

        #endregion

        #region GUILayout for Undo

        private static bool ToggleUndo(string label, string tooltip, bool value)
        {
            return GUILayoutEx.ToggleUndo(label, tooltip, value, SettingsAsset, "DebugxSettingsProvider Toggle Set");
        }

        private static int IntFieldUndo(string label, string tooltip, int value)
        {
            return GUILayoutEx.IntFieldUndo(label, tooltip, value, SettingsAsset, "DebugxSettingsProvider Int Set");
        }

        private static string TextFieldUndo(string label, string tooltip, string value)
        {
            return GUILayoutEx.TextFieldUndo(label, tooltip, value, SettingsAsset, "DebugxSettingsProvider Text Set");
        }

        private static Color ColorFieldUndo(string label, string tooltip, Color value)
        {
            return GUILayoutEx.ColorFieldUndo(label, tooltip, value, SettingsAsset, "DebugxSettingsProvider Color Set");
        }

        #endregion
    }
}


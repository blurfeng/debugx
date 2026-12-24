using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DebugxLog.Console.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Editor
{
    static partial class DebugxProjectSettingsProvider
    {
        private const string PagePath = "Project/Debugx";

        private static SettingsProvider _settingsProvider;
        private static DebugxProjectSettingsAsset SettingsAsset => DebugxProjectSettingsAsset.Instance;
        private static bool _assetIsDirty;
        private static bool _assetReadOnly; // the last save was refused. 上一次保存没写进去。
        private static GUILayoutEx.PageWidth _width;

        // Unsaved changes. The static flag is lost on a domain reload (e.g. saving a script); the asset's own dirty flag is not.
        // 是否有未保存的修改。静态标记会在域重载（如保存脚本）后丢失，资源自身的脏标记不会。
        private static bool HasUnsavedChanges => _assetIsDirty || (SettingsAsset && EditorUtility.IsDirty(SettingsAsset));

        internal static void Open() => SettingsService.OpenProjectSettings(PagePath);

        [SettingsProvider]
        public static SettingsProvider DebugxProjectSettingsProviderCreate()
        {
            if (_settingsProvider == null)
            {
                _settingsProvider = new SettingsProvider(PagePath, SettingsScope.Project)
                {
                    label = "Debugx",
                    activateHandler = Enable,
                    titleBarGuiHandler = DrawTitleBar,
                    guiHandler = Draw,
                    deactivateHandler = Disable,
                    keywords = EditorText.Keywords(
                        EditorText.Members, EditorText.AddMember, EditorText.Name, EditorText.TipName, EditorText.Key,
                        EditorText.Print, EditorText.TipPrint, EditorText.LowestLevel, EditorText.TipLowestLevel,
                        EditorText.MemberColor, EditorText.WriteName, EditorText.TipWriteName, EditorText.HeaderText,
                        EditorText.TipHeaderText, EditorText.MemberRules, EditorText.TipRules, EditorText.RuleTextStart,
                        EditorText.RuleNamespace, EditorText.RuleAssembly, EditorText.AutoSave, EditorText.ReassignColors,
                        EditorText.AdaptColors, EditorText.RegenerateLogger).Concat(DebugxSwitches.Keywords),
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
            DebugxMembers.Changed();
            if (SettingsAsset && EditorUtility.IsDirty(SettingsAsset)) SaveCheck();
        }

        private static void Enable(string searchContext, VisualElement rootElement)
        {
            DebugxProjectSettingsAssetEditor.CheckDebugxProjectSettingsAsset();
            // A domain reload drops the reason, but not the unsaved changes. 域重载会丢掉原因，没保存的改动却还在。
            string path = AssetDatabase.GetAssetPath(SettingsAsset);
            _assetReadOnly = HasUnsavedChanges && File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;

            DebugxStaticDataEditor.OnAutoSaveChange -= OnAutoSaveChange; // activated twice: still one subscription. 重复激活时仍只订阅一次。
            DebugxStaticDataEditor.OnAutoSaveChange += OnAutoSaveChange;
        }

        private static void Disable()
        {
            Apply();
            // The page with the notice is gone, and the changes are only in memory. 写着提示的页面关了，而改动只在内存里。
            if (_assetReadOnly && HasUnsavedChanges)
                Debug.LogWarning("[Debugx] " + EditorText.AssetReadOnly.Format(AssetDatabase.GetAssetPath(SettingsAsset)));

            DebugxStaticDataEditor.OnAutoSaveChange -= OnAutoSaveChange;
        }

        // Then "Unsaved changes" goes on the page, or it would push the Reset menu out of the bar.
        // 这时“有改动没保存”写到页面上，否则会把“重置”菜单挤出标题栏。
        private static bool TitleBarIsNarrow => _width.Value < 420f;

        // Doesn't scroll with the page. 不随页面滚动。
        private static void DrawTitleBar()
        {
            if (SettingsAsset == null) return;

            var content = new GUIContent(EditorText.AutoSave, EditorText.AutoSaveTooltip);
            Rect rect = GUILayoutUtility.GetRect(EditorStyles.toggle.CalcSize(content).x + 4f, 20f, GUILayout.ExpandWidth(false));
            bool autoSave = GUI.Toggle(GUILayoutEx.MemberColumns.Middle(rect, 16f), DebugxStaticDataEditor.AutoSave, content);
            if (autoSave != DebugxStaticDataEditor.AutoSave) AfterCommit(() => DebugxStaticDataEditor.AutoSave = autoSave);

            bool unsaved = HasUnsavedChanges;
            // Always a label, if an empty one: the page measures its width after this, so it may differ between two passes.
            // 总要画这个标签，哪怕是空的：页面在这之后才量宽度，两次绘制之间宽度可能不同。
            GUILayout.Label(unsaved && !TitleBarIsNarrow ? EditorText.Unsaved : "", GUIStyleEx.RowTextSecondary, GUILayout.ExpandWidth(false), GUILayout.Height(20f));

            // Also with a name or key still being typed, which only counts as a change once it is committed.
            // 名称或 Key 还在输入时也能点：输入完成前它还不算改动。
            EditorGUI.BeginDisabledGroup(!unsaved && !EditorGUIUtility.editingTextField);
            if (GUILayout.Button(EditorText.Save, GUILayout.ExpandWidth(false))) AfterCommit(() => Apply());
            EditorGUI.EndDisabledGroup();

            MenuButton(EditorText.Reset, ResetItems);
        }

        private static void MenuButton(string text, Func<DebugxSettingsMenu.Item[]> items)
        {
            var content = new GUIContent(text);
            Rect rect = GUILayoutUtility.GetRect(content, EditorStyles.popup, GUILayout.ExpandWidth(false));
            if (EditorGUI.DropdownButton(rect, content, FocusType.Passive, EditorStyles.popup)) DebugxSettingsMenu.Show(rect, items());
        }

        private static DebugxSettingsMenu.Item[] ResetItems() => new[]
        {
            Ask(EditorText.ResetSwitches, EditorText.ResetSwitchesNote, EditorText.ResetSwitchesConfirm, ResetProjectSettings),
            Ask(EditorText.ResetMemberSwitches, EditorText.ResetMemberSwitchesNote, EditorText.ResetMemberSwitchesConfirm,
                ResetProjectSettingsMembers),
            Ask(EditorText.RestorePresets, EditorText.RestorePresetsNote, EditorText.RestorePresetsConfirm,
                () => SettingsAsset.ResetMembers(true, false)),
        };

        private static DebugxSettingsMenu.Item[] MoreItems() => new[]
        {
            Ask(EditorText.ReassignColors, EditorText.ReassignColorsNote, EditorText.ReassignColorsConfirm,
                ColorDispenser.AutomaticallyReassignColors),
            Ask(EditorText.AdaptColors, EditorText.AdaptColorsNote, EditorText.AdaptColorsConfirm,
                () => ColorDispenser.AdaptColorByEditorSkin()),
            new DebugxSettingsMenu.Item(EditorText.RegenerateLogger, EditorText.RegenerateLoggerNote, () =>
            {
                // Code will be regenerated when saved successfully. If saving fails, code generation is called proactively.
                // 保存成功时也会重新生成代码。没成功保存时主动调用生成代码。
                if (Apply()) return;
                DebugxLoggerCodeGenerator.GenerateDebugxLoggerClass();
                AssetDatabase.Refresh();
            }),
        };

        // A menu item that asks first, then edits the asset. 先确认、再改资源的菜单项。
        private static DebugxSettingsMenu.Item Ask(string name, string note, string confirm, Action edit) =>
            new DebugxSettingsMenu.Item(name, note, () =>
            {
                if (ConfirmDialog(name, confirm)) Edit(name.TrimEnd('…'), edit);
            });

        private static void Draw(string searchContext)
        {
            if (SettingsAsset == null) return;

            _width.Measure(_settingsProvider);
            if (TitleBarIsNarrow && HasUnsavedChanges) GUILayout.Label(EditorText.Unsaved, GUIStyleEx.Hint);
            GUILayoutEx.DebugxDefineMissingWarning();
            GUILayoutEx.PageNote(EditorText.ProjectSettingsNote, _width.Value < 480f, EditorText.MySettings, DebugxPreferencesProvider.Open);
            if (_assetReadOnly && HasUnsavedChanges)
                EditorGUILayout.HelpBox(EditorText.AssetReadOnly.Format(AssetDatabase.GetAssetPath(SettingsAsset)), MessageType.Warning);

            DrawMembers();
            DrawMemberRules();

            DebugxSwitches switches = DebugxSwitches.Of(SettingsAsset);
            EditorGUI.BeginChangeCheck();
            switches.Draw(Members, _width.Value);
            if (EditorGUI.EndChangeCheck()) Edit("Debugx Settings", () => switches.SaveTo(SettingsAsset));

            EditorGUILayout.Space(16f);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(EditorText.StoredIn, GUIStyleEx.RowTextSecondary, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
            // MinWidth: a long path must not make the page wider than its window. MinWidth：路径长时不能把页面撑得比窗口宽。
            if (EditorGUILayout.LinkButton(AssetDatabase.GetAssetPath(SettingsAsset), GUILayout.MinWidth(50f)))
                EditorGUIUtility.PingObject(SettingsAsset);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(16f);
        }

        // Every edit of the asset outside the rules: records the undo, then saves if Auto Save is on.
        // 规则以外，改资源都走这里：记录撤销，开着自动保存时保存。
        private static void Edit(string undoName, Action edit)
        {
            Undo.RecordObject(SettingsAsset, undoName);
            edit();
            SaveCheck();
        }

        // Buttons leave the keyboard focus where it is, so a name or key may still be being typed. It is committed at the end
        // of this event, to the member it was typed for; only then may something else be saved, edited or moved.
        // 按钮不会拿走键盘焦点，所以名称或 Key 可能还在输入。它在这次事件结束时提交给原来的成员；在那之后才能保存、换成员或挪位置。
        private static void AfterCommit(Action action)
        {
            GUIUtility.keyboardControl = 0;
            Later(action);
        }

        private static void Later(Action action) => GUILayoutEx.NextTick(() =>
        {
            if (SettingsAsset) action();
            _settingsProvider?.Repaint();
        });

        #region Member Rules

        private static ReorderableList _memberRules;

        private static void DrawMemberRules()
        {
            GUILayoutEx.Heading(EditorText.MemberRules);
            GUILayout.Label(EditorText.MemberRulesNote, GUIStyleEx.Hint);

            if (_memberRules == null || _memberRules.serializedProperty.serializedObject.targetObject != SettingsAsset)
            {
                var serialized = new SerializedObject(SettingsAsset);
                _memberRules = new ReorderableList(serialized, serialized.FindProperty(nameof(SettingsAsset.memberRules)))
                {
                    drawHeaderCallback = DrawMemberRuleHeader,
                    drawElementCallback = DrawMemberRule,
                    onAddCallback = AddMemberRule,
                    onRemoveCallback = RemoveMemberRule,
                };
            }

            SerializedObject rules = _memberRules.serializedProperty.serializedObject;
            rules.Update();
            _memberRules.DoLayoutList();
            bool changed = rules.ApplyModifiedProperties(); // records the undo too. 同时记录撤销。

            for (int i = 0; i < _memberRules.serializedProperty.arraySize; i++)
            {
                if (!RuleIsBroken(_memberRules.serializedProperty.GetArrayElementAtIndex(i))) continue;
                GUILayout.Label(EditorText.RulesWithoutEffect, GUIStyleEx.ErrorText);
                break;
            }

            if (changed) SaveCheck();
        }

        // A rule without text has no effect either, but it is still being filled in. 没填内容的规则也不生效，但那是还没填完。
        private static bool RuleIsBroken(SerializedProperty rule)
        {
            string match = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.match)).stringValue;
            if (string.IsNullOrEmpty(match)) return false;
            bool textStart = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.type)).intValue == (int)DebugxMemberRuleType.TextStart;
            return !textStart && string.IsNullOrWhiteSpace(match)
                || !Members.HasKey(rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.memberKey)).intValue);
        }

        private static (Rect Type, Rect Match, Rect Member) RuleColumns(Rect rect)
        {
            const float gap = 4f;
            // The text gives way first, then the two others. 先缩内容列，再缩另外两列。
            float others = Mathf.Min(270f, rect.width - gap * 2f - 80f);
            float typeWidth = others * 4f / 9f, memberWidth = others * 5f / 9f;
            rect.height = EditorGUIUtility.singleLineHeight;
            return (new Rect(rect.x, rect.y, typeWidth, rect.height),
                new Rect(rect.x + typeWidth + gap, rect.y, rect.width - typeWidth - memberWidth - gap * 2, rect.height),
                new Rect(rect.xMax - memberWidth, rect.y, memberWidth, rect.height));
        }

        private static void DrawMemberRuleHeader(Rect rect)
        {
            rect.xMin += ReorderableList.Defaults.dragHandleWidth - ReorderableList.Defaults.padding;
            (Rect type, Rect match, Rect member) = RuleColumns(rect);
            EditorGUI.LabelField(type, new GUIContent(EditorText.RuleType, EditorText.TipRules));
            EditorGUI.LabelField(match, new GUIContent(EditorText.RuleMatch, EditorText.TipRules));
            EditorGUI.LabelField(member, EditorText.RuleMember);
        }

        private static readonly int[] RuleTypes =
        {
            (int)DebugxMemberRuleType.TextStart, (int)DebugxMemberRuleType.Namespace, (int)DebugxMemberRuleType.Assembly,
        };

        private static void DrawMemberRule(Rect rect, int index, bool isActive, bool isFocused)
        {
            SerializedProperty rule = _memberRules.serializedProperty.GetArrayElementAtIndex(index);
            SerializedProperty type = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.type));
            SerializedProperty text = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.match));
            SerializedProperty key = rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.memberKey));
            rect.y += 2f;
            (Rect typeRect, Rect match, Rect member) = RuleColumns(rect);

            bool broken = RuleIsBroken(rule);
            if (broken) GUIUtilityEx.PushTintBg(Color.red);
            var typeNames = new[]
            {
                new GUIContent(EditorText.RuleTextStart), new GUIContent(EditorText.RuleNamespace), new GUIContent(EditorText.RuleAssembly),
            };
            EditorGUI.IntPopup(typeRect, type, typeNames, RuleTypes, GUIContent.none);
            // Delayed: with Auto Save on, every change writes the asset. 延迟提交：开着自动保存时，每次改动都会写资源。
            GUI.SetNextControlName("debugx-rule-" + index);
            EditorGUI.DelayedTextField(match, text, GUIContent.none);
            if (text.stringValue == "" && !(EditorGUIUtility.editingTextField && GUI.GetNameOfFocusedControl() == "debugx-rule-" + index))
                GUI.Label(match, type.intValue == (int)DebugxMemberRuleType.TextStart ? EditorText.RuleTextStartHint
                    : type.intValue == (int)DebugxMemberRuleType.Namespace ? EditorText.RuleNamespaceHint
                    : EditorText.RuleAssemblyHint, GUIStyleEx.RowTextSecondary);
            int picked = Members.Popup(member, key.intValue);
            if (picked != key.intValue) key.intValue = picked;
            if (broken) GUIUtilityEx.PopTintBg();
        }

        private static void AddMemberRule(ReorderableList list)
        {
            int index = list.serializedProperty.arraySize++;
            list.index = index;
            SerializedProperty rule = list.serializedProperty.GetArrayElementAtIndex(index); // starts as a copy of the last one. 初始是上一条的副本。
            rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.match)).stringValue = string.Empty;
            if (index == 0 && Members.All.Length > 0)
                rule.FindPropertyRelative(nameof(DebugxMemberRuleAsset.memberKey)).intValue = Members.All[Members.All.Length - 1].key;
        }

        private static void RemoveMemberRule(ReorderableList list)
        {
            int index = list.index;
            AfterCommit(() => Edit("Delete Member Rule", () =>
            {
                if (index >= 0 && index < SettingsAsset.memberRules.Length) ArrayUtility.RemoveAt(ref SettingsAsset.memberRules, index);
                list.index = Mathf.Min(index, SettingsAsset.memberRules.Length - 1);
            }));
        }

        #endregion

        private static void ResetProjectSettings()
        {
            DebugxSwitches.BuiltIn().SaveTo(SettingsAsset);
            ResetProjectSettingsMembers();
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

        private static void SaveCheck()
        {
            DebugxMembers.Changed();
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

        /// <summary>False when nothing was saved: no changes, or the asset's file is read-only. 没有保存任何东西时返回 false：没有改动，或资源文件是只读的。</summary>
        private static bool Apply()
        {
            // Only do the heavy work (a disk write, ApplyTo, codegen) when the asset really changed.
            // 只有资源真正改变时才做重活（写盘、ApplyTo、重新生成代码）。
            if (!SettingsAsset || !HasUnsavedChanges) return false;

            EditorUtility.SetDirty(SettingsAsset);
            SettingsAsset.ApplyTo(DebugxProjectSettings.Instance);

            // Version control may keep the file read-only until checked out: ask it to, and otherwise stay unsaved. Unity's
            // own save would overwrite the file and clear the flag behind version control's back.
            // 版本管理可能在签出前让文件保持只读：先让它签出，不行就保持“没保存”。Unity 自己的保存会直接覆盖文件并去掉只读，版本管理并不知道。
            _assetReadOnly = DebugxLoggerCodeGenerator.FirstReadOnly(AssetDatabase.GetAssetPath(SettingsAsset)) != null;
            if (_assetReadOnly) return false;

            AssetDatabase.SaveAssetIfDirty(SettingsAsset);
            _assetIsDirty = false;

            // Generate DebugxLogger class with member-specific Log methods.
            // 生成包含成员专用 Log 方法的 Debugx 类。
            DebugxLoggerCodeGenerator.GenerateDebugxLoggerClass();
            return true;
        }

        /// <summary>
        /// Confirmation dialog (OK / Cancel) in the interface language.
        /// 按界面语言显示的确认对话框（确定 / 取消）。
        /// </summary>
        private static bool ConfirmDialog(string title, string message) =>
            EditorUtility.DisplayDialog(title.TrimEnd('…'), message, EditorText.Ok, EditorText.Cancel);
    }
}

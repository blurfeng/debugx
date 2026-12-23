using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DebugxLog.Console.Editor;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditorInternal;
using UnityEngine;
using Columns = DebugxLog.Editor.GUILayoutEx.MemberColumns;

namespace DebugxLog.Editor
{
    /// <summary>
    /// Project Settings > Debugx — the member table, and the fields of the selected member below it.
    /// Project Settings > Debugx —— 成员表，以及表格下面选中成员的各个字段。
    /// </summary>
    static partial class DebugxProjectSettingsProvider
    {
        private const float HandleWidth = 20f, ColorWidth = 40f;
        private const string NameField = "debugx-member-name";

        private static int PresetCount => SettingsAsset.DefaultMemberAssetsLength;
        private static DebugxMembers Members => DebugxMembers.Of(SettingsAsset);

        // The member edited below the table: its position among all members (the preset ones first), -1 for none. The key and
        // the name tell whether an undo or a reimport has put another member there.
        // 表格下面正在编辑的成员：它在全部成员里的位置（预设的在前），没有选中时为 -1。Key 与名称用来看出撤销或重新导入后，那个位置
        // 是不是换成了别的成员。
        private static int _selected = -1;
        private static int _selectedKey;
        private static string _selectedName;
        private static bool _focusName;

        private static ReorderableList _customList;
        private static bool _dropped; // a row was dropped, the move comes next. 刚放下一行，马上要挪动。
        private static bool _listIsStale; // its highlighted row is not the selected member. 它突出显示的行不是选中的成员。
        private static List<int> _shownCustoms = new List<int>(); // positions in customMemberAssets. 在 customMemberAssets 里的位置。
        private static SearchField _searchField;
        private static string _search = "";
        private static Rect _tableRow; // the table's left and right edge. 表格的左右边缘。

        private static ref DebugxMemberInfoAsset Member(int index)
        {
            if (index < PresetCount) return ref SettingsAsset.defaultMemberAssets[index];
            return ref SettingsAsset.customMemberAssets[index - PresetCount];
        }

        private static void Select(int index)
        {
            _selected = index;
            _listIsStale = true;
            if (index < 0) return;
            _selectedKey = Member(index).key;
            _selectedName = Member(index).signature;
        }

        // Follow the selected member to where it is now, or let go of it. 跟着选中的成员走到它现在的位置，找不到就取消选中。
        private static void KeepSelection()
        {
            if (_selected < 0) return;
            DebugxMemberInfoAsset[] all = Members.All;
            if (_selected >= all.Length || all[_selected].key != _selectedKey && all[_selected].signature != _selectedName)
                Select(Array.FindIndex(all, m => m.key == _selectedKey && m.signature == _selectedName));
            else (_selectedKey, _selectedName) = (all[_selected].key, all[_selected].signature);
        }

        private static bool Matches(in DebugxMemberInfoAsset member) => _search == ""
            || DebugxMembers.NameOf(member).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0
            || member.key.ToString().Contains(_search);

        private static void DrawMembers()
        {
            if (Event.current.type == EventType.Layout) KeepSelection();
            DebugxMembers members = Members;

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(3f); // where the other headings start. 与其他标题对齐。
            GUILayout.Label(EditorText.Members, GUIStyleEx.TitleStyle2, GUILayout.Height(20f), GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            if (members.All.Length >= 8 || _search != "")
            {
                _searchField ??= new SearchField();
                Rect rect = GUILayoutUtility.GetRect(60f, 180f, 18f, 18f);
                rect.y += 2f;
                string search = _searchField.OnGUI(rect, _search);
                if (search != _search) _listIsStale = true;
                _search = search;
                if (_search == "" && Event.current.type == EventType.Repaint && !_searchField.HasFocus())
                    GUI.Label(new Rect(rect.x + 16f, rect.y - 1f, rect.width - 30f, rect.height), EditorText.FindMember, GUIStyleEx.RowTextSecondary);
            }
            if (GUILayout.Button(EditorText.AddMember, GUILayout.ExpandWidth(false))) AfterCommit(AddMember);
            MenuButton(EditorText.More, MoreItems);
            EditorGUILayout.EndHorizontal();

            if (members.Duplicates != null) GUILayout.Label(EditorText.DuplicateKeys.Format(members.Duplicates), GUIStyleEx.ErrorText);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawMemberHeader();
            bool found = false;
            for (int i = 0; i < members.PresetCount; i++)
            {
                if (!Matches(members.All[i])) continue;
                found = true;
                Rect row = GUILayoutUtility.GetRect(0f, Columns.RowHeight, GUILayout.ExpandWidth(true));
                DrawMemberBackground(row, i);
                DrawMemberRow(row, i);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
                {
                    int index = i;
                    AfterCommit(() => Select(index));
                    Event.current.Use();
                }
            }

            DrawCustomMembers();
            if (_shownCustoms.Count == 0 && !(found && _search != ""))
                GUILayout.Label(_search != "" ? EditorText.NoMemberFound : EditorText.NoCustomMembers, GUIStyleEx.RowTextSecondary);

            DrawMemberFields();
            EditorGUILayout.EndVertical();
            GUILayout.Label(EditorText.MinLevelNote, GUIStyleEx.Hint);
        }

        private static void DrawMemberHeader()
        {
            Rect row = GUILayoutUtility.GetRect(0f, Columns.RowHeight, GUILayout.ExpandWidth(true));
            _tableRow = row;
            Columns columns = ColumnsOf(row);
            void Title(Rect cell, UiText text, UiText tooltip) => GUI.Label(cell, new GUIContent(text, tooltip), GUIStyleEx.RowTextSecondary);
            Title(columns.Color, EditorText.MemberColor, EditorText.TipMemberColor);
            Title(columns.Name, EditorText.Name, EditorText.TipName);
            Title(columns.Key, EditorText.Key, EditorText.TipKey);
            Title(columns.Print, EditorText.Print, EditorText.TipPrint);
            Title(columns.Level, EditorText.LowestLevel, EditorText.TipLowestLevel);
            EditorGUI.DrawRect(new Rect(row.x, row.yMax - 1f, row.width, 1f), DebugxConsoleStyle.Separator);
        }

        private static Columns ColumnsOf(Rect row)
        {
            row.xMin += HandleWidth;
            return new Columns(row, ColorWidth, 0f);
        }

        private static void DrawCustomMembers()
        {
            if (Event.current.type == EventType.Layout)
                _shownCustoms = Enumerable.Range(0, SettingsAsset.CustomMemberAssetsLength)
                    .Where(i => Matches(SettingsAsset.customMemberAssets[i])).ToList();
            if (_shownCustoms.Count == 0) return;

            // The list holds positions, not the members: it reorders what it is given before saying so, too late to record the
            // undo or to ask.
            // 列表里放的是位置，不是成员：它先改动给它的列表再通知，那时记录撤销或询问都晚了。
            if (_customList == null)
                _customList = new ReorderableList(_shownCustoms, typeof(int), true, false, false, false)
                {
                    headerHeight = 0f,
                    footerHeight = 0f,
                    elementHeight = Columns.RowHeight - 2f, // the list adds 2 between rows. 列表会在行间加 2。
                    showDefaultBackground = false,
                    // The rects of the list start behind the drag handle, if there is one. 列表给的区域在把手（有的话）右边开始。
                    drawElementBackgroundCallback = (rect, i, active, focused) =>
                    {
                        if (i >= 0 && i < _shownCustoms.Count) DrawMemberBackground(WholeRow(rect), PresetCount + _shownCustoms[i]);
                    },
                    drawElementCallback = (rect, i, active, focused) => DrawMemberRow(WholeRow(rect), PresetCount + _shownCustoms[i]),
                    // Doesn't release the focus: the list has already taken it, for its arrow keys. A drop calls this too, after
                    // the callback below: the move selects the member itself.
                    // 不放掉焦点：列表已经拿走了，方向键要用。拖放后也会来这里，而且排在下面那个回调之后：挪动自己会选中该成员。
                    onSelectCallback = list =>
                    {
                        if (_dropped) return;
                        int index = PresetCount + _shownCustoms[list.index];
                        Later(() => Select(index));
                    },
                    onReorderCallbackWithDetails = (list, from, to) =>
                    {
                        _dropped = true;
                        Later(() =>
                        {
                            _dropped = false;
                            AskToMove(from, to);
                        });
                    },
                };
            _customList.list = _shownCustoms;
            _customList.draggable = _search == "";
            // Not on every pass: while a row is dragged, this is the row. 不能每一遍都设：拖动时它就是被拖的那一行。
            if (_listIsStale && Event.current.type == EventType.Layout)
            {
                _listIsStale = false;
                _customList.index = _shownCustoms.IndexOf(_selected - PresetCount);
            }
            GUILayout.Space(-4f); // the list's own space above its first row. 列表在第一行上方留的空。
            _customList.DoLayoutList();
        }

        private static Rect WholeRow(Rect rect) => new Rect(_tableRow.x, rect.y, _tableRow.width, Columns.RowHeight);

        private static void DrawMemberBackground(Rect row, int index)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (index == _selected) EditorGUI.DrawRect(row, DebugxConsoleStyle.SelectedBackground);
            else if (Members.DuplicateKeys.Contains(Members.All[index].key)) EditorGUI.DrawRect(row, new Color(1f, 0.2f, 0.15f, 0.3f));
            else if (index % 2 == 1) EditorGUI.DrawRect(row, new Color(0.5f, 0.5f, 0.5f, 0.1f));
        }

        private static void DrawMemberRow(Rect row, int index)
        {
            ref DebugxMemberInfoAsset member = ref Member(index);
            Columns columns = ColumnsOf(row);
            GUIStyle text = index == _selected ? GUIStyleEx.RowTextSelected : GUIStyleEx.RowText;

            DrawColor(Columns.Middle(columns.Color, 14f), ref member, false);
            string name = DebugxMembers.NameOf(member);
            GUI.Label(columns.Name, new GUIContent(name, name), text);
            if (index < PresetCount)
            {
                Rect mark = columns.Name;
                mark.xMin += text.CalcSize(new GUIContent(name)).x + 4f;
                if (mark.width >= text.CalcSize(new GUIContent(EditorText.Preset)).x)
                    GUI.Label(mark, EditorText.Preset, index == _selected ? text : GUIStyleEx.RowTextSecondary);
            }
            GUI.Label(columns.Key, member.key.ToString(), text);

            bool print = Columns.Toggle(columns.Print, member.enableDefault);
            if (print != member.enableDefault) Edit("Member Print", () => Member(index).enableDefault = print);
            DebugxLogLevel level = Columns.LevelPopup(columns.Level, member.minLevelDefault);
            if (level != member.minLevelDefault) Edit("Member Lowest Level", () => Member(index).minLevelDefault = level);
        }

        private static void DrawColor(Rect rect, ref DebugxMemberInfoAsset member, bool eyedropper)
        {
            Color color = EditorGUI.ColorField(rect, GUIContent.none, member.color, eyedropper, true, false);
            if (color == member.color) return;
            Undo.RecordObject(SettingsAsset, "Member Color");
            member.color = color;
            SaveCheck();
        }

        private static void DrawMemberFields()
        {
            Rect line = GUILayoutUtility.GetRect(0f, 5f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(line.x, line.y + 1f, line.width, 1f), DebugxConsoleStyle.Separator);
            if (_selected < 0)
            {
                GUILayout.Label(EditorText.SelectAMember, GUIStyleEx.Hint);
                return;
            }

            int index = _selected;
            ref DebugxMemberInfoAsset member = ref Member(index);
            bool preset = index < PresetCount;
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 130f;
            void Hint(string text)
            {
                if (_width.Value >= 480f) GUILayout.Label(new GUIContent(text, text), GUIStyleEx.RowTextSecondary,
                    GUILayout.Width(210f), GUILayout.Height(18f));
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(preset);
            GUI.SetNextControlName(NameField);
            string name = EditorGUILayout.DelayedTextField(new GUIContent(EditorText.Name, EditorText.TipName), member.signature ?? "");
            EditorGUI.EndDisabledGroup();
            string suffix = Members.MethodSuffixes[index];
            Hint(preset ? EditorText.PresetLocked : suffix == null ? EditorText.NoMethods : $"DebugxLogger.Log{suffix}()");
            EditorGUILayout.EndHorizontal();
            if (_focusName && Event.current.type != EventType.Layout)
            {
                _focusName = false;
                GUI.ScrollTo(line);
                EditorGUI.FocusTextInControl(NameField);
                _settingsProvider?.Repaint();
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(preset);
            int key = EditorGUILayout.DelayedIntField(new GUIContent(EditorText.Key, EditorText.TipKey), member.key);
            EditorGUI.EndDisabledGroup();
            Hint(preset ? "" : EditorText.RulesFollowKey);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            Rect color = EditorGUILayout.GetControlRect();
            color = EditorGUI.PrefixLabel(color, new GUIContent(EditorText.MemberColor, EditorText.TipMemberColor));
            DrawColor(color, ref member, true);
            if (GUILayout.Button(new GUIContent(EditorText.AdaptColor, EditorText.AdaptColorTooltip), GUILayout.ExpandWidth(false)))
                Edit("Adapt Member Color", () => Member(index).color = ColorDispenser.GetMemberColorByEditorSkin(Member(index).color));
            EditorGUILayout.EndHorizontal();

            Rect writeNameRow = EditorGUILayout.GetControlRect();
            bool writeName = EditorGUI.Toggle(writeNameRow, new GUIContent(EditorText.WriteName, EditorText.TipWriteName), member.logSignature);
            writeNameRow.xMin += 130f + 24f;
            GUI.Label(writeNameRow, EditorText.WriteNameHint, GUIStyleEx.RowTextSecondary);

            string header = EditorGUILayout.DelayedTextField(new GUIContent(EditorText.HeaderText, EditorText.TipHeaderText), member.header ?? "");

            if (!preset)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayoutEx.ButtonRed(EditorText.DeleteMember, GUILayout.ExpandWidth(false))) AfterCommit(AskToDelete);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUIUtility.labelWidth = labelWidth;

            if (name != (member.signature ?? "")) RenameMember(index, name);
            if (key != member.key) ChangeKey(index, key);
            if (writeName != member.logSignature) Edit("Member Write Name", () => Member(index).logSignature = writeName);
            if (header != (member.header ?? "")) Edit("Member Header", () => Member(index).header = header);
        }

        // ---------- Changes 修改 ----------

        private static void AddMember()
        {
            Edit("Add Member", () =>
            {
                AutoGetMemberKey(out int key);
                SettingsAsset.customMemberAssets = (SettingsAsset.customMemberAssets ?? new DebugxMemberInfoAsset[0])
                    .Append(new DebugxMemberInfoAsset(key)).ToArray();
            });
            _search = ""; // or the new row may not show. 否则新的一行可能不显示。
            Select(PresetCount + SettingsAsset.customMemberAssets.Length - 1);
            _focusName = true;
        }

        private static void AskToDelete()
        {
            if (_selected >= PresetCount && ConfirmDialog(EditorText.DeleteMember,
                    EditorText.DeleteMemberConfirm.Format(DebugxMembers.NameOf(Member(_selected))))) DeleteMember(_selected);
        }

        private static void DeleteMember(int index)
        {
            Edit("Delete Member", () => SettingsAsset.customMemberAssets =
                SettingsAsset.customMemberAssets.Where((_, i) => i != index - PresetCount).ToArray());
            Select(-1);
        }

        // The positions here are those in customMemberAssets. 以下几个方法里的位置是在 customMemberAssets 里的位置。
        private static void AskToMove(int from, int to)
        {
            string changes = MethodChanges(from, to);
            if (changes == null || EditorUtility.DisplayDialog(EditorText.MoveMember, EditorText.MoveMemberConfirm.Format(changes),
                    EditorText.MoveAnyway, EditorText.Cancel)) MoveMember(from, to);
            else _listIsStale = true;
        }

        private static void MoveMember(int from, int to)
        {
            Edit("Move Member", () => SettingsAsset.customMemberAssets = Moved(SettingsAsset.customMemberAssets, from, to));
            Select(PresetCount + to);
        }

        private static T[] Moved<T>(IEnumerable<T> items, int from, int to)
        {
            List<T> moved = items.ToList();
            T item = moved[from];
            moved.RemoveAt(from);
            moved.Insert(to, item);
            return moved.ToArray();
        }

        /// <summary>
        /// The DebugxLogger methods a move would rename, one per line; null when there are none. Members whose names give the
        /// same method are told apart by their order.
        /// 挪动后 DebugxLogger 里会改名的方法，每行一个；没有时返回 null。名称转成同一个方法名的成员靠顺序区分。
        /// </summary>
        private static string MethodChanges(int from, int to)
        {
            int[] order = Moved(Enumerable.Range(PresetCount, SettingsAsset.CustomMemberAssetsLength), from, to);
            order = Enumerable.Range(0, PresetCount).Concat(order).ToArray(); // where each one is now. 每个成员现在的位置。
            string[] before = Members.MethodSuffixes;
            string[] after = DebugxLoggerCodeGenerator.MethodSuffixes(order.Select(i => Members.All[i]).ToArray());
            string[] lines = order.Select((old, i) => before[old] == after[i] ? null
                : $"{DebugxMembers.NameOf(Members.All[old])}: Log{before[old]} → Log{after[i]}").Where(l => l != null).ToArray();
            return lines.Length == 0 ? null : string.Join("\n", lines);
        }

        private static void RenameMember(int index, string name)
        {
            CheckMemberSignatureRepetition(ref name, Member(index).signature);
            Edit("Rename Member", () => Member(index).signature = name);
        }

        // An invalid or duplicated key is replaced by a newly issued one (see AutoGetMemberKey).
        // Key 非法或重复时，改用新发放的 key（见 AutoGetMemberKey）。
        private static void ChangeKey(int index, int key)
        {
            if (key <= 0) key = 1;
            Edit("Member Key", () =>
            {
                int oldKey = Member(index).key;
                if (CheckMemberKeyRepetition(key, oldKey) && !AutoGetMemberKey(out key, oldKey)) return;
                Member(index).key = key;
                // Not while another member has the old key too (after a merge): the rules may be that one's. 合并后另一个成员也用着旧 Key 时不动：规则可能是它的。
                if (!CheckMemberKeyRepetition(oldKey)) MoveMemberRules(SettingsAsset.memberRules, oldKey, key);
            });
        }

        // A member whose key changes keeps its rules. 成员改了 key，归入它的规则跟着改。
        private static void MoveMemberRules(DebugxMemberRuleAsset[] rules, int oldKey, int newKey)
        {
            for (int i = 0; i < (rules?.Length ?? 0); i++)
                if (rules[i].memberKey == oldKey) rules[i].memberKey = newKey;
        }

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
    }
}

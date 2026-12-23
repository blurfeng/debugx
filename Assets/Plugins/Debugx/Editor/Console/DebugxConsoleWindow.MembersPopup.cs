using System;
using System.Collections.Generic;
using System.Linq;
using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — the member filter and its drop-down window.
    /// Debugx Console —— 成员过滤与它的下拉窗。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        // Kept per project: the keys are the project's. 按工程保存：Key 是工程里的。
        private static string HiddenMembersKey => PrefPrefix + "HiddenMembers[" + Application.dataPath + "]";

        private readonly struct MemberRow
        {
            public readonly int Key;
            public readonly string Name;
            public readonly Color Color;

            public MemberRow(int key, string name, Color color)
            {
                Key = key;
                Name = name;
                Color = color;
            }
        }

        private static string MemberName(DebugxMemberInfo m) => string.IsNullOrEmpty(m.signature) ? "Member" : m.signature;

        // The configured members, the two pseudo-members that log rarely (only once they have logs or are hidden), keys that
        // have logs but no member any more, and Uncategorized.
        // 配置的成员、两个很少打印的伪成员（有日志或已被藏起才列出）、有日志但已经没有成员的 Key，以及未分类。
        private List<MemberRow> ListedMembers()
        {
            var rows = new List<MemberRow>();
            void Add(int key, string name, string html)
            {
                if (!ColorUtility.TryParseHtmlString("#" + html, out Color color)) color = Color.gray;
                rows.Add(new MemberRow(key, name, color));
            }
            bool Present(int key) => _store.Statistics.CountForMember(key) > 0 || !IsMemberVisible(key);

            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            if (settings.members != null)
                foreach (DebugxMemberInfo m in settings.members)
                    if (m != null) Add(m.key, MemberName(m), m.color);
            DebugxMemberInfo admin = settings.AdminInfo;
            if (admin != null && rows.All(r => r.Key != admin.key) && Present(admin.key))
                Add(admin.key, MemberName(admin), admin.color);
            if (Present(DebugxRawLog.UnregisteredKey)) Add(DebugxRawLog.UnregisteredKey, EditorText.Unregistered, null);
            // Logs kept from a member deleted since: without a row they could not be shown again one by one.
            // 之后被删掉的成员留下的日志：没有这一行就无法单独重新显示。
            foreach (int key in _store.Statistics.MemberCounts.Keys)
                if (key != DebugxLogEntry.UncategorizedKey && rows.All(r => r.Key != key)) Add(key, key.ToString(), null);
            Add(DebugxLogEntry.UncategorizedKey, EditorText.Uncategorized, null);
            return rows;
        }

        private bool IsMemberVisible(int key) =>
            _criteria.HiddenMemberKeys == null || !_criteria.HiddenMemberKeys.Contains(key);

        private bool MemberFilterActive() =>
            _criteria.HiddenMemberKeys != null && ListedMembers().Any(m => !IsMemberVisible(m.Key));

        // Every key there is to hide right now; a member added later is in none of the hidden sets and so shows.
        // 当前能藏的全部 Key；之后新增的成员不在任何隐藏集合里，所以看得见。
        private HashSet<int> AllMemberKeys()
        {
            HashSet<int> keys = LogFilterCriteria.CreateAllMemberKeySet();
            keys.UnionWith(_store.Statistics.MemberCounts.Keys);
            return keys;
        }

        private void SetHiddenMembers(HashSet<int> hidden)
        {
            _criteria.HiddenMemberKeys = hidden != null && hidden.Count > 0 ? hidden : null;
            OnCriteriaChanged();
        }

        private void SetMemberVisible(int key, bool visible)
        {
            var hidden = new HashSet<int>(_criteria.HiddenMemberKeys ?? Enumerable.Empty<int>());
            if (visible) hidden.Remove(key);
            else hidden.Add(key);
            SetHiddenMembers(hidden);
        }

        private void ShowAllMembers() => SetHiddenMembers(null);

        private void HideAllMembers() => SetHiddenMembers(AllMemberKeys());

        private void ShowOnlyMember(int key)
        {
            HashSet<int> hidden = AllMemberKeys();
            hidden.Remove(key);
            SetHiddenMembers(hidden);
        }

        private VisualElement BuildMembersContent()
        {
            VisualElement root = PopupContent();

            var header = PopupRow();
            Label note = Secondary(EditorText.ViewOnly);
            note.style.flexGrow = 1;
            header.Add(note);
            header.Add(new Button(() => { ShowAllMembers(); SyncChecks(root); }) { name = "members-all", text = EditorText.SelectAll });
            header.Add(new Button(() => { HideAllMembers(); SyncChecks(root); }) { name = "members-none", text = EditorText.SelectNone });
            root.Add(header);

            var counts = new List<Action>();
            foreach (MemberRow member in ListedMembers())
            {
                int key = member.Key;
                var row = PopupRow();
                row.name = "member-" + key;

                var visible = new Toggle { name = "visible", userData = key, value = IsMemberVisible(key) };
                visible.RegisterValueChangedCallback(evt => SetMemberVisible(key, evt.newValue));
                row.Add(visible);

                var swatch = new VisualElement();
                swatch.style.width = swatch.style.height = 10;
                swatch.style.marginLeft = swatch.style.marginRight = 4;
                swatch.style.backgroundColor = ConsoleColorUtil.MemberSwatch(member.Color, EditorGUIUtility.isProSkin);
                row.Add(swatch);

                var name = new Label(member.Name) { name = "name" };
                name.style.flexGrow = 1;
                name.style.flexShrink = 1;
                name.style.flexBasis = 0;
                name.style.overflow = Overflow.Hidden;
                name.style.textOverflow = TextOverflow.Ellipsis;
                row.Add(name);

                // The pseudo-members' keys are Debugx's own markers. 伪成员的 Key 只是 Debugx 内部的记号。
                bool real = key != DebugxRawLog.UnregisteredKey && key != DebugxLogEntry.UncategorizedKey;
                row.Add(Column(Secondary(real ? key.ToString() : string.Empty), 30));

                var count = new Label { name = "count" };
                row.Add(Column(count, 48));
                void Count() => count.text = _store.Statistics.CountForMember(key).ToString();
                Count();
                counts.Add(Count);

                row.Add(new Button(() => { ShowOnlyMember(key); SyncChecks(root); }) { name = "only", text = EditorText.Only });
                root.Add(row);
            }
            // Logs keep coming while the window is open. 窗口开着时日志还在进来。
            root.schedule.Execute(() => { foreach (Action count in counts) count(); }).Every(500);

            var debugxOnly = new Toggle { name = "debugx-only", text = EditorText.DebugxOnly, value = _criteria.OnlyDebugx };
            debugxOnly.tooltip = EditorText.DebugxOnlyTooltip;
            debugxOnly.RegisterValueChangedCallback(evt =>
            {
                _criteria.OnlyDebugx = evt.newValue;
                OnCriteriaChanged();
            });
            root.Add(Separator());
            root.Add(debugxOnly);
            return root;
        }

        private void SyncChecks(VisualElement members)
        {
            List<Toggle> checks = members.Query<Toggle>("visible").ToList();
            foreach (Toggle t in checks) t.SetValueWithoutNotify(IsMemberVisible((int)t.userData));
            // None and Only also hide Admin and Unregistered, which get a row now: else nothing would say so, or show them again.
            // “全不选”与“只看”也会藏起 Admin 与未登记，这时要给它们补上一行：否则看不出来，也没法单独重新显示。
            if (checks.Count != ListedMembers().Count) _popup?.Rebuild();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Runtime Console — the member filter: which members' logs the list shows. Nothing here changes what is printed; that is
    /// in the Settings popup. Kept between sessions as the keys that are hidden, so a member added later shows.
    /// 运行时 Console —— 成员过滤：列表显示哪些成员的日志。这里不影响真正的打印，打印开关在 Settings 弹层里。跨会话保存的是隐藏了哪些
    /// key，所以之后新增的成员看得见。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        // The configured members, Admin and Unregistered once they have logs or are hidden, keys that have logs but no member
        // any more, and Uncategorized. The same list as in the Editor Console.
        // 配置的成员；有日志或已被藏起时的 Admin 与未注册；有日志但已经没有成员的 key；以及未分类。与 Editor 版的列表一致。
        private List<(int Key, string Name, Color Color)> ListedMembers()
        {
            var rows = new List<(int Key, string Name, Color Color)>();
            void Add(int key, string name, string color)
            {
                if (rows.All(r => r.Key != key)) rows.Add((key, name, MemberColor(color)));
            }
            bool Present(int key) => _store.Statistics.CountForMember(key) > 0 || !IsMemberVisible(key);

            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            if (settings.members != null)
                foreach (DebugxMemberInfo m in settings.members)
                    if (m != null) Add(m.key, MemberName(m), m.color);
            DebugxMemberInfo admin = settings.AdminInfo;
            if (admin != null && Present(admin.key)) Add(admin.key, MemberName(admin), admin.color);
            if (Present(DebugxRawLog.UnregisteredKey)) Add(DebugxRawLog.UnregisteredKey, "Unregistered", null);
            foreach (int key in _store.Statistics.MemberCounts.Keys)
                if (key != DebugxLogEntry.UncategorizedKey) Add(key, "Key " + key, null);
            Add(DebugxLogEntry.UncategorizedKey, "Uncategorized", null);
            return rows;
        }

        private static string MemberName(DebugxMemberInfo m) => string.IsNullOrEmpty(m.signature) ? "Member" : m.signature;

        private static Color MemberColor(string colorHex) =>
            ColorUtility.TryParseHtmlString("#" + colorHex, out Color c) ? c : Color.gray; // gray for members without a color. 无色成员用灰色。

        private bool IsMemberVisible(int key) => _criteria.HiddenMemberKeys == null || !_criteria.HiddenMemberKeys.Contains(key);

        private bool MemberFilterActive() =>
            _criteria.HiddenMemberKeys != null && ListedMembers().Any(m => !IsMemberVisible(m.Key));

        private string MembersChipText()
        {
            List<string> shown = ListedMembers().Where(m => IsMemberVisible(m.Key)).Select(m => m.Name).ToList();
            return shown.Count == 1 ? "Only " + shown[0] : "Members";
        }

        // Every key there is to hide right now, including members that haven't logged yet and keys whose member was removed.
        // 当前能藏的全部 key，包括还没打印过的成员，以及成员已被移除的 key。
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

        private void ShowOnlyMember(int key)
        {
            HashSet<int> hidden = AllMemberKeys();
            hidden.Remove(key);
            SetHiddenMembers(hidden);
        }

        private void SetDebugxOnly(bool on)
        {
            _criteria.OnlyDebugx = on;
            OnCriteriaChanged();
        }

        private void FillMembers(VisualElement list)
        {
            var checks = new List<(int Key, Toggle Toggle)>();
            void Sync()
            {
                foreach (var check in checks) check.Toggle.SetValueWithoutNotify(IsMemberVisible(check.Key));
                // None and Only also hide Admin and Unregistered, which get a row now: else nothing would say so, or show them again.
                // Deferred, as the button just pressed goes too.
                // None 与 Only 也会藏起 Admin 与未登记，这时要给它们补上一行：否则看不出来，也没法单独重新显示。延后执行，因为刚按下的按钮也会被换掉。
                if (checks.Count == ListedMembers().Count) return;
                list.schedule.Execute(() =>
                {
                    if (_popupKind != PopupKind.Members) return;
                    list.Clear();
                    FillMembers(list);
                });
            }

            VisualElement header = MakePopupRow();
            header.style.paddingLeft = 6;
            header.Add(MakeButton("All", () => { ShowAllMembers(); Sync(); }, "debugx-members-all"));
            header.Add(MakeButton("None", () => { SetHiddenMembers(AllMemberKeys()); Sync(); }, "debugx-members-none"));
            list.Add(header);

            foreach (var member in ListedMembers())
            {
                int key = member.Key;
                VisualElement row = MakePopupRow();
                row.name = "debugx-member-" + key;
                row.style.paddingLeft = 0;
                Toggle check = MakeCheck(member.Name, IsMemberVisible(key), on => SetMemberVisible(key, on), member.Color);
                checks.Add((key, check));
                row.Add(check);
                Label count = MakeText(_store.Statistics.CountForMember(key).ToString());
                count.style.color = DebugxRuntimeConsoleStyle.HintColor;
                count.style.marginRight = 6;
                row.Add(count);
                row.Add(MakeButton("Only", () => { ShowOnlyMember(key); Sync(); }, "debugx-only"));
                list.Add(row);
            }
            list.Add(MakeCheck("Debugx only", _criteria.OnlyDebugx, SetDebugxOnly));
        }
    }
}

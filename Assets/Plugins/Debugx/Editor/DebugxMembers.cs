using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Editor
{
    /// <summary>
    /// What both settings pages work out from the members of the settings asset. IMGUI draws several times a frame, so it is
    /// kept until the members change.
    /// 两个设置页从设置资源的成员算出来的东西。IMGUI 一帧要画好几遍，所以成员不变就不重算。
    /// </summary>
    internal sealed class DebugxMembers
    {
        private static DebugxMembers _current;
        private DebugxMemberInfoAsset[] _presets, _customs; // the arrays this was made from. 据以算出的两个数组。

        /// <summary>All members, the preset ones first. 全部成员，预设的在前。</summary>
        internal DebugxMemberInfoAsset[] All;
        internal int PresetCount;
        /// <summary>The keys used more than once, and their description; null when there are none. 重复的 Key 与描述；没有时为 null。</summary>
        internal string Duplicates;
        internal HashSet<int> DuplicateKeys;
        /// <summary>See <see cref="DebugxLoggerCodeGenerator.MethodSuffixes"/>.</summary>
        internal string[] MethodSuffixes;
        private GUIContent[] _names;
        private int[] _keys;

        // An asset changed on disk, such as by a merge, is reimported into the same object. 资源文件变了（如合并分支）会重新导入到同一个对象里。
        [InitializeOnLoadMethod]
        private static void FollowImports() => EditorApplication.projectChanged += Changed;

        /// <summary>Whoever edits the members in place calls <see cref="Changed"/>. 就地修改成员的地方要调用 <see cref="Changed"/>。</summary>
        internal static DebugxMembers Of(DebugxProjectSettingsAsset asset)
        {
            if (_current != null && ReferenceEquals(_current._presets, asset.defaultMemberAssets)
                                 && ReferenceEquals(_current._customs, asset.customMemberAssets)) return _current;

            var presets = asset.defaultMemberAssets ?? new DebugxMemberInfoAsset[0];
            var all = presets.Concat(asset.customMemberAssets ?? new DebugxMemberInfoAsset[0]).ToArray();
            return _current = new DebugxMembers
            {
                _presets = asset.defaultMemberAssets,
                _customs = asset.customMemberAssets,
                All = all,
                PresetCount = presets.Length,
                Duplicates = DebugxProjectSettingsAssetEditor.DescribeDuplicateMemberKeys(asset),
                DuplicateKeys = new HashSet<int>(all.GroupBy(m => m.key).Where(g => g.Count() > 1).Select(g => g.Key)),
                MethodSuffixes = DebugxLoggerCodeGenerator.MethodSuffixes(all),
                _names = all.Select(m => new GUIContent($"{NameOf(m)} [{m.key}]")).ToArray(),
                _keys = all.Select(m => m.key).ToArray(),
            };
        }

        internal static void Changed() => _current = null;

        internal static string NameOf(in DebugxMemberInfoAsset member) =>
            string.IsNullOrEmpty(member.signature) ? $"Member {member.key}" : member.signature;

        internal bool HasKey(int key) => System.Array.IndexOf(_keys, key) >= 0;

        internal string NameOf(int key)
        {
            int i = System.Array.IndexOf(_keys, key);
            return i < 0 ? EditorText.DeletedMember.Format(key) : _names[i].text;
        }

        /// <summary>
        /// Pick a member by its key. A key no member has stays, as "deleted". <paramref name="withOff"/> adds 0 as "Off".
        /// 选成员，存的是 Key。没有成员用的 Key 照样留着，显示“已删除”。<paramref name="withOff"/> 时加上 0，即“不限”。
        /// </summary>
        internal int Popup(Rect rect, int key, bool withOff = false)
        {
            GUIContent[] names = _names;
            int[] keys = _keys;
            if (withOff)
            {
                names = names.Prepend(new GUIContent(EditorText.Off)).ToArray();
                keys = keys.Prepend(0).ToArray();
            }
            if (System.Array.IndexOf(keys, key) < 0)
            {
                ArrayUtility.Add(ref names, new GUIContent(EditorText.DeletedMember.Format(key)));
                ArrayUtility.Add(ref keys, key);
            }
            return EditorGUI.IntPopup(rect, GUIContent.none, key, names, keys);
        }
    }
}

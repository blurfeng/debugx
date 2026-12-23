using System.Collections.Generic;
using UnityEngine;

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// Debugx runtime Console — view-option persistence. The runtime Console lives on a play-only GameObject rebuilt from
    /// scratch every launch, so (unlike the Editor Console, which persists via EditorPrefs) its toolbar state would
    /// otherwise reset each run. This partial mirrors the Editor Console's LoadPrefs/SavePrefs through DebugxStaticData's
    /// prefs (EditorPrefs in the editor, PlayerPrefs in builds), keeping the same scope: severity filters, Debugx-Only, the hidden
    /// members, the search options, the timestamp column, collapse, the net-tag filter and the detail pane's height, plus the
    /// runtime-only position and size of the panel and its maximized state (saved by its button, see ToggleMaximized). Search text
    /// is deliberately NOT persisted, matching the Editor Console. Loaded in OnEnable (before the toolbar is built) and saved on
    /// teardown (OnDisable), at the end of a drag, and when the app is paused (OnApplicationPause, so a backgrounded-then-killed
    /// mobile app still keeps changes).
    /// Debugx 运行时 Console —— 视图选项持久化。运行时 Console 挂在仅 Play 的 GameObject 上、每次启动从零重建，故（不同于用
    /// EditorPrefs 持久化的 Editor 版）其工具栏状态本会每次运行重置。本 partial 经 DebugxStaticData 的偏好存储（编辑器中为 EditorPrefs，打包后为 PlayerPrefs）对齐 Editor 版的
    /// LoadPrefs/SavePrefs，范围一致：严重级别过滤、仅 Debugx、隐藏的成员、搜索选项、时间戳列、折叠、网络标签过滤与详情高度，以及运行时
    /// 特有的面板位置、大小与最大化状态（由按钮自己保存，见 ToggleMaximized）。搜索文本刻意不持久化，与 Editor 版一致。于 OnEnable
    /// 加载（早于工具栏构建），于拆卸（OnDisable）、拖动结束及应用暂停（OnApplicationPause，使移动端“后台被杀”也能保留改动）时保存。
    /// </summary>
    public partial class DebugxRuntimeConsole
    {
        // Key prefix; distinctive so it never collides with the game's own prefs. 键前缀；足够独特，避免与游戏自身偏好冲突。
        private static string PrefPrefix = "Debugx.RuntimeConsole."; // not const: tests use their own. 非 const：测试换用自己的。

        // Stored through DebugxStaticData: EditorPrefs in the editor, where a game calling PlayerPrefs.DeleteAll() would
        // otherwise wipe them; PlayerPrefs in a build. Values older versions kept in the editor's PlayerPrefs (bools as 0/1)
        // are copied into EditorPrefs the first time they are read.
        // 经 DebugxStaticData 存储：编辑器中为 EditorPrefs，否则游戏调用 PlayerPrefs.DeleteAll() 会把它们一起清掉；打包后为 PlayerPrefs。
        // 旧版本存在编辑器 PlayerPrefs 里的值（布尔存为 0/1）在第一次读取时复制进 EditorPrefs。
        private static bool PrefGetBool(string key, bool defaultValue) => DebugxStaticData.PlayerPrefsGetBool(key, defaultValue);
        private static void PrefSetBool(string key, bool value) => DebugxStaticData.PlayerPrefsSetBool(key, value);

        // Load persisted toolbar state into the criteria / fields BEFORE the toolbar is built, so each control can sync its
        // initial value. 在工具栏构建前把持久化的工具栏状态加载进 criteria/字段，使各控件能同步初始值。
        private void LoadViewPrefs()
        {
            SyncViewPrefs(save: false);
            // Phones start maximized. Saved by the button itself (see ToggleMaximized). 手机默认最大化。由按钮自己保存（见 ToggleMaximized）。
            _maximized = PrefGetBool(PrefPrefix + "Maximized", OnPhone);
        }

        // Save the current toolbar state, then flush to disk. Not called every frame: only on teardown, pause and the end of a drag.
        // 保存当前工具栏状态并落盘。不会每帧调用：只在拆卸、暂停与拖动结束时。
        private void SaveViewPrefs()
        {
            SyncViewPrefs(save: true);
            PlayerPrefs.Save();
        }

        // One list for loading and saving, so each default is written once. Saving skips what hasn't changed, so a preference
        // nobody touched stays unset and a later default still reaches it.
        // 读写共用一张表，每个默认值只写一处。保存时跳过没变的，没人动过的偏好保持未设置，以后改默认值仍能生效。
        private void SyncViewPrefs(bool save)
        {
            void Bool(ref bool value, string key, bool defaultValue)
            {
                bool saved = PrefGetBool(PrefPrefix + key, defaultValue);
                if (!save) value = saved;
                else if (value != saved) PrefSetBool(PrefPrefix + key, value);
            }
            // Shares, in ten-thousandths. 比例，以万分之一为单位。
            float Share(float value, string key)
            {
                int saved = DebugxStaticData.PrefsGetInt(PrefPrefix + key, 0), current = Mathf.RoundToInt(value * 10000f);
                if (!save) return saved / 10000f;
                if (current != saved) DebugxStaticData.PrefsSetInt(PrefPrefix + key, current);
                return value;
            }

            Bool(ref _criteria.ShowLog, "ShowLog", true);
            Bool(ref _criteria.ShowWarning, "ShowWarning", true);
            Bool(ref _criteria.ShowError, "ShowError", true);
            Bool(ref _criteria.OnlyDebugx, "OnlyDebugx", false);
            Bool(ref _criteria.Search.UseRegex, "SearchRegex", false);
            Bool(ref _criteria.Search.CaseSensitive, "SearchMatchCase", false);
            Bool(ref _criteria.Search.SearchStackTrace, "SearchStack", false);
            Bool(ref _showTimestamp, "ShowTimestamp", true);

            bool collapse = _store.CollapseMode != LogCollapser.Mode.Off;
            Bool(ref collapse, "Collapse", false);
            if (!save) _store.CollapseMode = collapse ? LogCollapser.Mode.ByMemberAndMessage : LogCollapser.Mode.Off;

            int net = DebugxStaticData.PrefsGetInt(PrefPrefix + "NetTagMode", (int)NetTagFilterMode.All);
            if (!save) _criteria.NetTagMode = (NetTagFilterMode)net;
            else if (net != (int)_criteria.NetTagMode) DebugxStaticData.PrefsSetInt(PrefPrefix + "NetTagMode", (int)_criteria.NetTagMode);

            _detailShare = Share(_detailShare, "DetailHeight");
            _placed = new Rect(Share(_placed.x, "PanelX"), Share(_placed.y, "PanelY"),
                Share(_placed.width, "PanelWidth"), Share(_placed.height, "PanelHeight"));

            string keys = DebugxStaticData.PrefsGetString(PrefPrefix + "HiddenMembers");
            if (!save)
            {
                var hidden = new HashSet<int>();
                foreach (string key in keys.Split(','))
                    if (int.TryParse(key, out int value)) hidden.Add(value);
                _criteria.HiddenMemberKeys = hidden.Count > 0 ? hidden : null;
            }
            else
            {
                string hidden = _criteria.HiddenMemberKeys == null ? string.Empty : string.Join(",", _criteria.HiddenMemberKeys);
                if (hidden != keys) DebugxStaticData.PrefsSetString(PrefPrefix + "HiddenMembers", hidden);
            }
        }
    }
}

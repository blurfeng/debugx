using System.Linq;
using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — the net tag filter, the Clear menu, and what follows the project settings.
    /// Debugx Console —— 网络标签过滤、清空时机菜单，以及跟着项目设置变化的内容。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        // ---------- Net tag filter ----------

        // All -> Server -> Client, like the runtime Console. 全部→Server→Client，与运行时 Console 一致。
        private void CycleNetTag()
        {
            switch (_criteria.NetTagMode)
            {
                case NetTagFilterMode.All: _criteria.NetTagMode = NetTagFilterMode.Server; break;
                case NetTagFilterMode.Server: _criteria.NetTagMode = NetTagFilterMode.Client; break;
                default: _criteria.NetTagMode = NetTagFilterMode.All; break;
            }
            UpdateNetButtonText();
            OnCriteriaChanged();
        }

        private void UpdateNetButtonText()
        {
            switch (_criteria.NetTagMode)
            {
                case NetTagFilterMode.Server: _netButton.text = EditorText.NetServer; break;
                case NetTagFilterMode.Client: _netButton.text = EditorText.NetClient; break;
                default: _netButton.text = EditorText.NetAll; break;
            }
            SetFiltering(_netButton, _criteria.NetTagMode != NetTagFilterMode.All);
            _netButton.tooltip = EditorText.NetTooltip;
        }

        // ---------- Clear dropdown (native-style Clear-on options) ----------

        private void ShowClearMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(EditorText.ClearOnPlay), _clearOnPlay,
                () => { _clearOnPlay = !_clearOnPlay; SavePrefs(); });
            menu.AddItem(new GUIContent(EditorText.ClearOnRecompile), _clearOnRecompile,
                () => { _clearOnRecompile = !_clearOnRecompile; SavePrefs(); });
            menu.AddItem(new GUIContent(EditorText.ClearOnBuild), _clearOnBuild,
                () => { _clearOnBuild = !_clearOnBuild; SavePrefs(); });
            menu.ShowAsContext();
        }

        // Set in OnEnable for the first update to load the rules: the settings asset may not be loadable yet while the editor
        // starts or reloads scripts. 在 OnEnable 里置位，由第一次更新加载规则：编辑器启动或重载脚本期间，设置资源可能还加载不出来。
        private bool _memberRulesStale;

        private void ApplyMemberRules()
        {
            _memberRulesStale = false;
            DebugxProjectSettingsAsset asset = DebugxProjectSettingsAsset.Instance;
            _store.Collector.SetMemberRules(asset != null
                ? asset.memberRules?.Select(r => new LogMemberRule((LogMemberRuleType)r.type, r.match, r.memberKey))
                : null);
        }

        // Fired when project settings are (re)applied; refresh what depends on them.
        // 项目设置（重新）应用时触发；刷新依赖它们的内容。
        private void OnSettingsApplied()
        {
            ApplyMemberRules();
            _popup?.Rebuild(); // the members may have changed. 成员可能变了。
            UpdatePrintNotice();
            UpdateFilterNotice(); // it names members. 上面写着成员名。
            Repaint();
        }

        // The folder is created by the first recording; before that it is made here, so there is something to open.
        // 目录在第一次写日志时才创建；在那之前由这里建好，使之有东西可打开。
        private static void OpenLogFolder()
        {
            string directory = DebugxManager.EditorLogDirectory;
            System.IO.Directory.CreateDirectory(directory);
            EditorUtility.OpenWithDefaultApp(directory);
        }
    }
}

using DebugxLog.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// Debugx Console — help on first use: the notice that DEBUG_X is missing, and what an empty Console shows.
    /// Debugx Console —— 第一次使用时的帮助：缺 DEBUG_X 的提示，以及还没有日志时显示的内容。
    /// </summary>
    public partial class DebugxConsoleWindow
    {
        private const string ExampleCode = "DebugxLogger.LogNormal(\"Hello\");";

        private ConsoleNotice _defineNotice;
        private VisualElement _emptyState; // over the list while there are no logs at all. 一条日志都没有时盖在列表上。
        private Label _emptyTitle;
        private Button _copyExampleButton, _emptyMembersButton;

        private VisualElement BuildDefineNotice()
        {
            _defineNotice = new ConsoleNotice(DebugxConsoleStyle.WarningNotice, DebugxConsoleStyle.WarningNoticeText, () =>
            {
                DebugxDefine.AskToAdd();
                UpdateDefineNotice();
            }) { name = "define-notice" };
            UpdateDefineNotice();
            // Follows changes made elsewhere (a settings page, Player settings). Defining the symbol reloads the scripts,
            // which rebuilds the window.
            // 跟上在别处做的修改（设置页、Player 设置）。宏真正生效时会重载脚本，窗口随之重建。
            if (DebugxDefine.State != DefineState.Defined)
                _defineNotice.schedule.Execute(UpdateDefineNotice).Every(500);
            return _defineNotice;
        }

        private void UpdateDefineNotice()
        {
            DefineState state = DebugxDefine.State;
            _defineNotice?.Show(DebugxDefine.Notice(state), DebugxDefine.NoticeButton(state));
        }

        private VisualElement BuildEmptyState()
        {
            _emptyState = new VisualElement { name = "empty-state", pickingMode = PickingMode.Ignore };
            _emptyState.style.position = Position.Absolute;
            _emptyState.style.left = 0;
            _emptyState.style.right = 0;
            _emptyState.style.top = 0;
            _emptyState.style.bottom = 0;
            _emptyState.style.alignItems = Align.Center;
            _emptyState.style.justifyContent = Justify.Center;
            _emptyState.style.overflow = Overflow.Hidden;

            _emptyTitle = new Label();
            _emptyTitle.style.color = DebugxConsoleStyle.SecondaryText;
            _emptyTitle.style.fontSize = ConsoleListUtil.NoResultsFontSize;
            _emptyState.Add(_emptyTitle);

            var example = new Label(ExampleCode);
            example.style.marginTop = 6;
            example.style.marginBottom = 6;
            _emptyState.Add(example);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            _copyExampleButton = new Button(CopyExample) { name = "copy-example" };
            _emptyMembersButton = new Button(DebugxProjectSettingsProvider.Open) { name = "empty-configure-members" };
            buttons.Add(_copyExampleButton);
            buttons.Add(_emptyMembersButton);
            _emptyState.Add(buttons);
            return _emptyState;
        }

        private void CopyExample()
        {
            EditorGUIUtility.systemCopyBuffer = ExampleCode;
            _copyExampleButton.text = EditorText.Copied;
            _copyExampleButton.schedule.Execute(() => _copyExampleButton.text = EditorText.CopyExample).StartingIn(1500);
        }

        private void UpdateEmptyState() => SetVisible(_emptyState, NoLogsYet(_store.Buffer.Count, _criteria));

        // An empty list while something is filtered is another matter, even when there is nothing to filter.
        // 开着过滤时的空列表是另一回事，哪怕本来就没有日志。
        private static bool NoLogsYet(int count, LogFilterCriteria c) =>
            count == 0 && c.ShowLog && c.ShowWarning && c.ShowError && !c.OnlyDebugx && c.VisibleMemberKeys == null
            && c.HiddenMemberKeys == null && c.NetTagMode == NetTagFilterMode.All && c.Search.IsEmpty;

        private void LocalizeFirstUse()
        {
            UpdateDefineNotice();
            if (_emptyState == null) return; // not built yet. 界面还没建。
            _emptyTitle.text = EditorText.NoLogsYet;
            _copyExampleButton.text = EditorText.CopyExample;
            _emptyMembersButton.text = EditorText.ConfigureMembers;
        }
    }
}

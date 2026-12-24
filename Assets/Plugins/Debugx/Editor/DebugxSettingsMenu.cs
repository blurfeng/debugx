using System;
using DebugxLog.Console.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Editor
{
    /// <summary>
    /// A menu whose items say below their name what they touch, which a system menu can't.
    /// 每一项下面写明会动到什么的菜单；系统菜单做不到。
    /// </summary>
    internal static class DebugxSettingsMenu
    {
        internal readonly struct Item
        {
            internal readonly string Name, Note;
            internal readonly Action Run;

            internal Item(string name, string note, Action run)
            {
                Name = name;
                Note = note;
                Run = run;
            }
        }

        private const float Width = 340f;

        internal static void Show(Rect button, params Item[] items)
        {
            ConsolePopup popup = null;
            popup = new ConsolePopup(Width, () => Build(items, () => popup.editorWindow.Close()));
            // PopupWindow.Show ends the event with an ExitGUIException, which Unity 6's settings window logs as an error when it
            // comes from the title bar. PopupWindow.Show 用 ExitGUIException 结束事件，在标题栏里会被 Unity 6 的设置窗口记成错误。
            Rect screen = GUIUtility.GUIToScreenRect(button);
            GUILayoutEx.NextTick(() => UnityEditor.PopupWindow.Show(GUIUtility.ScreenToGUIRect(screen), popup));
        }

        internal static VisualElement Build(Item[] items, Action close)
        {
            var menu = new VisualElement();
            menu.style.paddingTop = menu.style.paddingBottom = 4;
            menu.style.flexShrink = 0;
            foreach (Item item in items)
            {
                // Once the menu is gone: the action may open a dialog. 等菜单关掉再执行：里面可能弹对话框。
                var button = new Button(() => { close(); GUILayoutEx.NextTick(item.Run); });
                button.style.alignItems = Align.FlexStart;
                button.style.flexDirection = FlexDirection.Column;
                button.style.paddingTop = button.style.paddingBottom = 3;
                button.Add(new Label(item.Name));
                var note = new Label(item.Note);
                note.style.color = DebugxConsoleStyle.SecondaryText;
                note.style.whiteSpace = WhiteSpace.Normal;
                note.style.unityTextAlign = TextAnchor.UpperLeft;
                button.Add(note);
                menu.Add(button);
            }
            return menu;
        }
    }
}

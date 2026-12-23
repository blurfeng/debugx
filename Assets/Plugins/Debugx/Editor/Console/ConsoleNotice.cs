using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// A line under the toolbar with something the user should know, and a button to deal with it.
    /// 工具栏下面的一行提示，写要让用户知道的事，带一个处理它的按钮。
    /// </summary>
    internal sealed class ConsoleNotice : VisualElement
    {
        private readonly Label _label;
        private readonly Button _button;

        internal ConsoleNotice(Color background, Color text, Action onClick)
        {
            style.display = DisplayStyle.None;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            style.minHeight = 22;
            style.paddingLeft = 6;
            style.paddingRight = 3;
            style.backgroundColor = background;

            _label = new Label();
            _label.style.color = text;
            _label.style.whiteSpace = WhiteSpace.Normal;
            _label.style.flexGrow = 1;
            _label.style.flexShrink = 1;
            _label.style.flexBasis = 0; // wraps instead of pushing the button out. 自己换行，不把按钮挤出去。
            Add(_label);

            _button = new Button(onClick);
            _button.style.flexShrink = 0;
            Add(_button);
        }

        /// <summary>Null text hides the line, null button the button. text 为 null 时不显示这一行，button 为 null 时不显示按钮。</summary>
        internal void Show(string text, string button = null)
        {
            _label.text = text;
            _button.text = button;
            _button.style.display = button != null ? DisplayStyle.Flex : DisplayStyle.None;
            style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}

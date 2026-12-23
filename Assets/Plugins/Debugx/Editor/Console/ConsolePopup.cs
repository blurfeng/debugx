using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Console.Editor
{
    /// <summary>
    /// The frame of the Console's drop-down windows: clicks inside keep it open, a click elsewhere closes it, and it may
    /// reach past the Console window. What it shows is built by the caller.
    /// Console 下拉窗的外壳：点里面不关，点别处才关，可以超出 Console 窗口。显示什么由调用方生成。
    /// </summary>
    internal sealed class ConsolePopup : PopupWindowContent
    {
        private const float MaxHeight = 560f; // taller content scrolls. 更高的内容在窗内滚动。

        private readonly float _width;
        private readonly Func<VisualElement> _build;
        private float _height = 100f; // until the content is laid out. 内容布局好之前。
        internal Action Closed;

        internal ConsolePopup(float width, Func<VisualElement> build)
        {
            _width = width;
            _build = build;
        }

        public override Vector2 GetWindowSize() => new Vector2(_width, _height);

        public override void OnGUI(Rect rect) { } // everything is UI Toolkit. 全部用 UI Toolkit。

        public override void OnOpen() => Build();

        public override void OnClose() => Closed?.Invoke();

        // Deferred: the change may come from a click on an element that is about to go.
        // 延后执行：引起变化的那一下点击可能正落在要被换掉的控件上。
        internal void Rebuild()
        {
            if (editorWindow != null) editorWindow.rootVisualElement.schedule.Execute(Build);
        }

        private void Build()
        {
            if (editorWindow == null) return;
            VisualElement root = editorWindow.rootVisualElement;
            root.Clear();
            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            VisualElement content = _build();
            content.RegisterCallback<GeometryChangedEvent>(_ => Fit(content.layout.height));
            scroll.Add(content);
            root.Add(scroll);
        }

        private void Fit(float contentHeight)
        {
            float height = Mathf.Min(Mathf.Ceil(contentHeight) + 2f, MaxHeight);
            if (!(height > 0f) || Mathf.Approximately(height, _height)) return;
            _height = height;
            editorWindow?.Repaint(); // the popup takes its size while it repaints. 弹窗在重绘时取大小。
        }
    }
}

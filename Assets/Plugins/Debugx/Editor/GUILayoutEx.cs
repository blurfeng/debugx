using System;
using System.Collections.Generic;
using DebugxLog.Console.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using SettingsProvider = UnityEditor.SettingsProvider;

namespace DebugxLog.Editor
{
    public static class GUILayoutEx
    {
        /// <summary>
        /// Warn when DEBUG_X is not defined. Checked at compile time: the editor compiles with the ACTIVE platform's defines,
        /// so this matches exactly whether Debugx works in the editor right now (reading another platform's defines didn't).
        /// 未定义 DEBUG_X 时给出警告。在编译期判断：编辑器按【当前激活平台】的宏编译，因此与 Debugx 此刻在编辑器中是否工作完全一致
        /// （读取其他平台的宏则不一致）。
        /// </summary>
        public static void DebugxDefineMissingWarning()
        {
            DefineState state = DebugxDefine.State;
            string notice = DebugxDefine.Notice(state), button = DebugxDefine.NoticeButton(state);
            if (notice == null) return;

            // Overflow: 2022.3 cuts the bottom of the last line off, "_" included. Overflow：否则 2022.3 会裁掉末行的底部，连“_”都看不见。
            var text = new GUIStyle(EditorStyles.wordWrappedLabel)
                { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            text.normal.textColor = text.hover.textColor = DebugxConsoleStyle.WarningNoticeText;
            Rect area = EditorGUILayout.BeginHorizontal(new GUIStyle { padding = new RectOffset(6, 6, 4, 4) });
            EditorGUI.DrawRect(area, DebugxConsoleStyle.WarningNotice);
            GUILayout.Label(notice, text);
            bool add = button != null && GUILayout.Button(button, GUILayout.ExpandWidth(false));
            EditorGUILayout.EndHorizontal();
            if (add) DebugxDefine.AskToAdd();
        }

        /// <summary>
        /// The top of a settings page: what it is for, and the buttons that open the other page and the Console.
        /// 设置页的开头：这一页管什么，以及打开另一个设置页与 Console 的按钮。
        /// </summary>
        internal static void PageNote(string note, bool narrow, string otherPage, Action openOtherPage)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(note, EditorStyles.wordWrappedLabel);
            if (narrow)
            {
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
            }
            if (GUILayout.Button(otherPage, GUILayout.ExpandWidth(false))) openOtherPage();
            if (GUILayout.Button(EditorText.OpenConsole, GUILayout.ExpandWidth(false))) DebugxConsoleWindow.Open();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// Run once this event is over. Not EditorApplication.delayCall, which can stay out until the editor has the focus.
        /// 等这次事件结束后执行。不用 EditorApplication.delayCall：编辑器没有焦点时它可能一直不来。
        /// </summary>
        internal static void NextTick(Action action)
        {
            void Run()
            {
                EditorApplication.update -= Run;
                action();
            }
            EditorApplication.update += Run;
        }

        internal static void Heading(string text)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(text, GUIStyleEx.TitleStyle2);
        }

        /// <summary>
        /// A page's width. IMGUI only knows it while repainting, and the layout may only follow it on the next pass.
        /// 页面的宽度。IMGUI 只在重绘时才知道它，布局要到下一遍才能跟着变。
        /// </summary>
        internal struct PageWidth
        {
            private float _measured;
            internal float Value { get; private set; }

            /// <summary>Call first on the page. 在页面最开头调用。</summary>
            internal void Measure(SettingsProvider page)
            {
                Rect line = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Layout) Value = _measured > 0f ? _measured : 700f;
                if (Event.current.type != EventType.Repaint || Mathf.Approximately(line.width, _measured)) return;
                _measured = line.width;
                page.Repaint();
            }
        }

        /// <summary>The columns of a row in the member tables of both settings pages. 两个设置页的成员表里一行的各列。</summary>
        internal readonly struct MemberColumns
        {
            internal const float RowHeight = 20f;
            private const float KeyWidth = 46f, PrintWidth = 54f, LevelWidth = 138f, LevelMinWidth = 50f, NameMinWidth = 60f, Gap = 6f;

            internal readonly Rect Color, Name, Key, Print, Level, Revert;

            // The name gives way first, then the level; narrower than that is cut off on the right.
            // 先缩名称列，再缩级别列；再窄就从右边截掉。
            internal MemberColumns(Rect row, float colorWidth, float revertWidth)
            {
                float free = row.width - colorWidth - KeyWidth - PrintWidth - revertWidth - Gap * 2f;
                float level = Mathf.Clamp(free - NameMinWidth, LevelMinWidth, LevelWidth);
                float x = row.x;
                Rect Next(float width)
                {
                    var column = new Rect(x, row.y, width, row.height);
                    x += width;
                    return column;
                }

                Color = Next(colorWidth);
                x += Gap;
                Name = Next(Mathf.Max(NameMinWidth, free - level) - Gap); // a long name stops before the key. 长名称不会贴着 Key。
                x += Gap;
                Key = Next(KeyWidth);
                Print = Next(PrintWidth);
                Level = Next(level);
                x += Gap;
                Revert = Next(revertWidth);
            }

            internal static Rect Middle(Rect cell, float height)
            {
                cell.y += Mathf.Floor((cell.height - height) / 2f);
                cell.height = height;
                return cell;
            }

            internal static bool Toggle(Rect cell, bool on)
            {
                const float size = 16f;
                cell.x += Mathf.Floor((cell.width - size) / 2f);
                cell.width = size;
                return EditorGUI.Toggle(cell, on);
            }

            internal static DebugxLogLevel LevelPopup(Rect cell, DebugxLogLevel level) => (DebugxLogLevel)EditorGUI.IntPopup(
                Middle(cell, EditorGUIUtility.singleLineHeight), (int)level, DebugxStaticDataEditor.LevelNames, DebugxStaticDataEditor.LevelValues);
        }

        #region Button

        public static bool ButtonGreen(string text, string tooltip = "", params GUILayoutOption[] options)
        {
            GUIUtilityEx.PushTintBg(Color.green);
            bool press = GUILayout.Button(new GUIContent(text, tooltip), options);
            GUIUtilityEx.PopTintBg();

            return press;
        }

        public static bool ButtonGreen(string text, params GUILayoutOption[] options)
        {
            return ButtonGreen(text, "", options);
        }

        public static bool ButtonYellow(string text, string tooltip = "", params GUILayoutOption[] options)
        {
            GUIUtilityEx.PushTintBg(Color.yellow);
            bool press = GUILayout.Button(new GUIContent(text, tooltip), options);
            GUIUtilityEx.PopTintBg();

            return press;
        }

        public static bool ButtonRed(GUIContent content, GUIStyle style = null, params GUILayoutOption[] options)
        {
            GUIUtilityEx.PushTintBg(Color.red);
            if (style == null)
                style = GUI.skin.button;
            bool press = GUILayout.Button(content, style, options);
            GUIUtilityEx.PopTintBg();

            return press;
        }

        public static bool ButtonRed(string text, string tooltip = "", params GUILayoutOption[] options)
        {
            return ButtonRed(new GUIContent(text, tooltip), null, options);
        }

        public static bool ButtonRed(string text, params GUILayoutOption[] options)
        {
            return ButtonRed(text, "", options);
        }

        #endregion

        public static bool Toggle(string label, string tooltip, bool value, params GUILayoutOption[] options)
        {
            return EditorGUILayout.Toggle(new GUIContent(label, tooltip), value, options);
        }

        public static bool ToggleUndo(string label, string tooltip, bool value, Object undoObject, string undoName,
            params GUILayoutOption[] options)
        {
            bool change = Toggle(label, tooltip, value, options);
            if (change != value)
            {
                Undo.RecordObject(undoObject, undoName);
            }

            return change;
        }

        public static int IntField(string label, string tooltip, int value, params GUILayoutOption[] options)
        {
            return EditorGUILayout.IntField(new GUIContent(label, tooltip), value, options);
        }

        public static int IntFieldUndo(string label, string tooltip, int value, Object undoObject, string undoName,
            params GUILayoutOption[] options)
        {
            int change = IntField(label, tooltip, value, options);
            if (change != value)
            {
                Undo.RecordObject(undoObject, undoName);
            }

            return change;
        }

        public static string TextField(string label, string tooltip, string value, params GUILayoutOption[] options)
        {
            return EditorGUILayout.TextField(new GUIContent(label, tooltip), value, options);
        }

        public static string TextFieldUndo(string label, string tooltip, string value, Object undoObject,
            string undoName, params GUILayoutOption[] options)
        {
            string change = TextField(label, tooltip, value, options);
            if (change != value)
            {
                Undo.RecordObject(undoObject, undoName);
            }

            return change;
        }

        public static Color ColorField(string label, string tooltip, Color value, params GUILayoutOption[] options)
        {
            return EditorGUILayout.ColorField(new GUIContent(label, tooltip), value, options);
        }

        public static Color ColorFieldUndo(string label, string tooltip, Color value, Object undoObject,
            string undoName, params GUILayoutOption[] options)
        {
            Color change = ColorField(label, tooltip, value, options);
            if (change != value)
            {
                Undo.RecordObject(undoObject, undoName);
            }

            return change;
        }
    }

    /// <summary>
    /// GUI extension tool: push / pop a background tint.
    /// GUI扩展工具：背景色的压栈 / 出栈。
    /// </summary>
    public static class GUIUtilityEx
    {
        private static readonly Stack<Color> _colorsBg = new Stack<Color>();

        public static void PushTintBg(Color tint)
        {
            // 必须保存/恢复同一个属性 backgroundColor（原来误存了 GUI.color）。
            // Must save/restore the same property, backgroundColor (previously it saved GUI.color by mistake).
            _colorsBg.Push(GUI.backgroundColor);
            GUI.backgroundColor = tint;
        }

        public static void PopTintBg()
        {
            GUI.backgroundColor = _colorsBg.Pop();
        }
    }

    /// <summary>
    /// Switchable hidden area GUI.
    /// 可开关隐藏区域GUI。
    /// Sequence of invocation:
    /// 调用顺序:
    /// - Begin
    /// - Header
    /// - if(BeginFade)
    /// - { customize content 自定义内容 }
    /// - End
    /// </summary>
    public class FadeArea
    {
        private Rect _lastRect;
        private float _value;
        private float _lastUpdate;
        private readonly GUIStyle _labelStyle;
        private readonly GUIStyle _areaStyle;
        private bool _visible;
        private readonly SettingsProvider _settingsProvider;
        private readonly bool _immediately;
        private bool _changedCached;

        private readonly float _beginSpace;

        // Exclude the "Header" from the "GUI.changed" list. // 将点击Header排除出GUI.changed。
        private readonly bool _changedExcludeHeaderClick;

        /// <summary>
        /// Is this area open.
        /// This is not the same as if any contents are visible, use <see cref="BeginFade"/> for that.
        /// </summary>
        private bool _open;

        private const float AnimationSpeed = 100f;

        public FadeArea(SettingsProvider settingsProvider, bool open = false, float beginSpace = 1f,
            bool immediately = false, bool changedExcludeHeaderClick = true)
        {
            this._settingsProvider = settingsProvider;

            this._areaStyle = GUIStyleEx.AreaStyle1;
            this._labelStyle = GUIStyleEx.LabelStyleFadeAreaHeader;
            _visible = this._open = open;
            _value = open ? 1 : 0;
            this._beginSpace = beginSpace;
            this._immediately = immediately;
            this._changedExcludeHeaderClick = changedExcludeHeaderClick;
        }

        void Tick()
        {
            if (Event.current.type == EventType.Repaint)
            {
                float deltaTime = Time.realtimeSinceStartup - _lastUpdate;

                // Right at the start of a transition the deltaTime will
                // not be reliable, so use a very small value instead
                // until the next repaint
                if (_value == 0f || Mathf.Approximately(_value, 1f)) deltaTime = 0.001f;
                deltaTime = Mathf.Clamp(deltaTime, 0.00001F, 0.1F);

                // Larger regions fade slightly slower
                deltaTime /= Mathf.Sqrt(Mathf.Max(_lastRect.height, 100));

                _lastUpdate = Time.realtimeSinceStartup;


                float targetValue = _open ? 1F : 0F;
                if (!Mathf.Approximately(targetValue, _value))
                {
                    _value += deltaTime * AnimationSpeed * Mathf.Sign(targetValue - _value);
                    _value = Mathf.Clamp01(_value);

                    _settingsProvider?.Repaint();
                }
                else
                {
                    _value = targetValue;
                }
            }
        }

        public void Begin()
        {
            _lastRect = _areaStyle != null
                ? EditorGUILayout.BeginVertical(_areaStyle)
                : EditorGUILayout.BeginVertical();
            EditorGUILayout.Space(_beginSpace);
        }

        public bool Header(string label, string tooltip = "")
        {
            return Header(label, ref _open, tooltip);
        }

        public bool Header(string label, int width)
        {
            return Header(label, ref _open, "", width);
        }

        /// <summary>
        /// 页眉。
        /// </summary>
        /// <param name="label"></param>
        /// <param name="open"></param>
        /// <param name="tooltip"></param>
        /// <param name="width"></param>
        /// <returns>Header是否被点击产生开关变化</returns>
        public bool Header(string label, ref bool open, string tooltip = "", int width = -1)
        {
            if (_changedExcludeHeaderClick)
                _changedCached = GUI.changed;

            bool press;
            if (width > 0)
            {
                press = GUILayout.Button(new GUIContent(label, tooltip), _labelStyle, GUILayout.Width(width));
            }
            else
            {
                press = GUILayout.Button(new GUIContent(label, tooltip), _labelStyle);
            }

            if (press)
            {
                open = !open;
                _settingsProvider?.Repaint();
            }

            this._open = open;
            if (_immediately) _value = open ? 1f : 0f;

            if (_changedExcludeHeaderClick && !_changedCached) GUI.changed = _changedCached; //开关FadeArea排除Changed判断

            return press;
        }

        /// <summary>Hermite spline interpolation</summary>
        static float Hermite(float start, float end, float value)
        {
            return Mathf.Lerp(start, end, value * value * (3.0f - 2.0f * value));
        }

        public bool BeginFade()
        {
            var hermite = Hermite(0, 1, _value);

            _visible = EditorGUILayout.BeginFadeGroup(hermite);
            GUIUtilityEx.PushTintBg(new Color(1, 1, 1, hermite));
            Tick();

            // Another vertical group is necessary to work around
            // a kink of the BeginFadeGroup implementation which
            // causes the padding to change when value!=0 && value!=1
            EditorGUILayout.BeginVertical();

            return _visible;
        }

        public void End()
        {
            EditorGUILayout.EndVertical();

            if (_visible)
            {
                // Some space that cannot be placed in the GUIStyle unfortunately
                GUILayout.Space(4);
            }

            EditorGUILayout.EndFadeGroup();
            EditorGUILayout.EndVertical();
            GUIUtilityEx.PopTintBg();
        }
    }
}
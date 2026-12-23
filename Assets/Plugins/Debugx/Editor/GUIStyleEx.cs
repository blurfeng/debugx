using DebugxLog.Console.Editor;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Editor
{
    public class GUIStyleEx
    {
        public static bool IsDarkSkin => EditorGUIUtility.isProSkin;
        
        private static GUIStyleEx Instance
        {
            get
            {
                // 根据当前皮肤类型缓存样式实例。修改皮肤后会重新创建实例。
                // 注意：这里不销毁旧实例的 _backgroundTex。已存活的 FadeArea 会缓存引用该纹理的 GUIStyle，
                // 皮肤切换时 FadeArea 不会重建，若在此销毁纹理会导致其背景渲染破损。纹理数量恒定，泄漏可忽略。
                // Note: do NOT destroy the previous instance's _backgroundTex here. Live FadeAreas cache a GUIStyle that
                // references it and are not rebuilt on skin change; destroying it would corrupt their background rendering.
                // The texture count is constant, so the leak is negligible.
                if (_style == null || _editorSkinCached != (EditorGUIUtility.isProSkin ? 1 : 2))
                {
                    _editorSkinCached = EditorGUIUtility.isProSkin ? 1 : 2;
                    _style = new GUIStyleEx();
                }

                return _style;
            }
        }
        private static GUIStyleEx _style;
        private static int _editorSkinCached = -1;

        /// <summary>
        /// 标题风格2级。
        /// </summary>
        public static GUIStyle TitleStyle2 => Instance._titleStyle2;
        private readonly GUIStyle _titleStyle2;

        /// <summary>
        /// 标题风格3级。
        /// </summary>
        public static GUIStyle TitleStyle3 => Instance._titleStyle3;
        private readonly GUIStyle _titleStyle3;

        /// <summary>
        /// 隐藏空间标题。
        /// </summary>
        public static GUIStyle AreaStyle1 => Instance._areaStyle1;
        private readonly GUIStyle _areaStyle1;

        /// <summary>
        /// 隐藏空间标题。
        /// </summary>
        public static GUIStyle LabelStyleFadeAreaHeader => Instance._labelStyleFadeAreaHeader;
        private readonly GUIStyle _labelStyleFadeAreaHeader;

        // Table rows and secondary text of the settings pages. 设置页的表格行与次要文字。
        internal static GUIStyle RowText => Instance._rowText;
        internal static GUIStyle RowTextBold => Instance._rowTextBold;
        internal static GUIStyle RowTextSelected => Instance._rowTextSelected;
        internal static GUIStyle RowTextSecondary => Instance._rowTextSecondary;
        internal static GUIStyle Hint => Instance._hint;
        internal static GUIStyle ErrorText => Instance._errorText;
        private readonly GUIStyle _rowText, _rowTextBold, _rowTextSelected, _rowTextSecondary, _hint, _errorText;

        // Background texture of AreaStyle1. AreaStyle1 的背景纹理。
        private readonly Texture2D _backgroundTex;

        private GUIStyleEx()
        {
            Color colorDark = new(0.1f, 0.1f, 0.1f);
            Color colorLightGray = new(0.8784f, 0.8784f, 0.8784f);
            
            bool isDark = EditorGUIUtility.isProSkin;

            _backgroundTex = new Texture2D(32, 32);
            Color colorBg = isDark ? new(0.2509f, 0.2509f, 0.2509f) : new(0.8117f, 0.8117f, 0.8117f);
            Color colorLine = isDark ? new(0.1372f, 0.1372f, 0.1372f) : new(0.6627f, 0.6627f, 0.6627f);
            Color colorSideRound = isDark ? new(0.1764f, 0.1764f, 0.1764f) : new(0.7137f, 0.7137f, 0.7137f);
            Color colorNone = new(1f, 1f, 1f, 0f);
            int width = _backgroundTex.width;
            int height = _backgroundTex.height;
            for (int w = 0; w < width; w++)
            {
                for (int h = 0; h < height; h++)
                {
                    if (w == 0 && (h <= 0 || h >= height - 1)
                        || w == width - 1 && (h <= 0 || h >= height - 1))
                    {
                        _backgroundTex.SetPixel(w, h, colorNone);
                    }
                    else if ((w == 0 || w == 1 || w == width - 1 || w == width - 2) && (h == 0 || h == 1 || h == height - 2 || h == height - 1))
                    {
                        _backgroundTex.SetPixel(w, h, colorSideRound);
                    }
                    else if (w == 0 || h == 0 || w == width - 1 || h == height - 1)
                    {
                        _backgroundTex.SetPixel(w, h, colorLine);
                    }
                    else
                        _backgroundTex.SetPixel(w, h, colorBg);
                }
            }
            _backgroundTex.Apply();

            // 二级标题风格。
            _titleStyle2 = new GUIStyle
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold,
                normal = new GUIStyleState
                {
                    textColor = IsDarkSkin ? colorLightGray : colorDark
                }
            };

            // 三级标题风格。
            _titleStyle3 = new GUIStyle
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold,
                normal = new GUIStyleState
                {
                    textColor = IsDarkSkin ? colorLightGray : colorDark
                }
            };

            _rowText = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft };
            _rowTextBold = new GUIStyle(_rowText) { fontStyle = FontStyle.Bold };
            _rowTextSelected = Colored(_rowText, Color.white);
            _rowTextSecondary = Colored(_rowText, DebugxConsoleStyle.SecondaryText);
            // Overflow: 2022.3 cuts the bottom of the last line off. Overflow：否则 2022.3 会裁掉末行的底部。
            var wrapped = new GUIStyle(EditorStyles.wordWrappedLabel) { clipping = TextClipping.Overflow };
            _hint = Colored(wrapped, DebugxConsoleStyle.SecondaryText);
            _errorText = Colored(wrapped, DebugxConsoleStyle.ErrorText);

            _labelStyleFadeAreaHeader = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold
            };

            _areaStyle1 = new GUIStyle(GUI.skin.button)
            {
                normal =
                {
                    background = _backgroundTex
                }
            };
        }

        private static GUIStyle Colored(GUIStyle style, Color color)
        {
            var colored = new GUIStyle(style);
            colored.normal.textColor = colored.hover.textColor = colored.focused.textColor = color;
            return colored;
        }
    }
}
using System;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Editor
{
    public static class DebugxStaticDataEditor
    {
        // Label column of both settings pages; the longest field names have to fit. 两个设置页的标签列宽，要放得下最长的字段名。
        internal const float LabelWidth = 240f;

        // The choices of a member's lowest level, in DebugxLogLevel order. 成员最低级别的选项，顺序同 DebugxLogLevel。
        internal static GUIContent[] LevelNames => new[]
        {
            new GUIContent(EditorText.LevelAll), new GUIContent(EditorText.LevelWarnings), new GUIContent(EditorText.LevelErrors),
        };

        internal static readonly int[] LevelValues =
            { (int)DebugxLogLevel.Log, (int)DebugxLogLevel.Warning, (int)DebugxLogLevel.Error };

        #region ProjectSettings
        // Stored per project through DebugxStaticData (these EditorPrefs keys used to be machine-wide, so toggling them in
        // one project changed every project); the old machine-wide value is the default until it is set here.
        // 经 DebugxStaticData 按项目存储（这些 EditorPrefs 键以前是全机共享的，在一个项目里切换会改到所有项目）；在此设置之前以旧的全机值为默认。
        // No longer used: the members are a table now. 不再使用：成员改成表格了。
        public static bool FaMemberConfigSettingOpen
        {
            get => DebugxStaticData.PlayerPrefsGetBool("DebugxStaticData.FAMemberConfigSettingOpen",
                EditorPrefs.GetBool("DebugxStaticData.FAMemberConfigSettingOpen", true));
            set => DebugxStaticData.PlayerPrefsSetBool("DebugxStaticData.FAMemberConfigSettingOpen", value);
        }

        /// <summary>Raised when <see cref="AutoSave"/> changes, with its new value. <see cref="AutoSave"/> 改变时触发，参数为新值。</summary>
        public static event Action<bool> OnAutoSaveChange;
        // 0 = Not set 1 = Automatic saving 2 = Do not automatically save.
        // 0=未设置 1=自动保存 2=不自动保存。
        private static byte _autoSaveByte;
        public static bool AutoSave
        {
            get
            {
                if (_autoSaveByte == 0)
                {
                    _autoSaveByte = (byte)(DebugxStaticData.PlayerPrefsGetBool("DebugxStaticData.AutoSave",
                        EditorPrefs.GetBool("DebugxStaticData.AutoSave", true)) ? 1 : 2);
                }

                return _autoSaveByte == 1;
            }
            set
            {
                if (value != (_autoSaveByte == 1))
                {
                    DebugxStaticData.PlayerPrefsSetBool("DebugxStaticData.AutoSave", value);
                    _autoSaveByte = (byte)(value ? 1 : 2);

                    OnAutoSaveChange?.Invoke(AutoSave);
                }
            }
        }
        #endregion
    }
}
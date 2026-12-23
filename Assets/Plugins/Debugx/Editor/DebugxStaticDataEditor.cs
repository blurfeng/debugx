using System;
using UnityEditor;

namespace DebugxLog.Editor
{
    public static class DebugxStaticDataEditor
    {
        // Shown on both settings pages. 两个设置页都显示。
        internal static string MinLevelNote => DebugxStaticData.IsChineseSimplified
            ? "最低级别：低于它的日志不打印，日志文件里也不会有，与 Debugx Console 里的显示过滤是两回事。Log 为全部打印，Warning 为只打印警告和错误，Error 为只打印错误。成员开关关闭时什么都不打印。"
            : "Minimum level: logs below it are not printed and are not in the log file either, unlike the display filters of the Debugx Console. Log prints everything, Warning only warnings and errors, Error only errors. A member that is switched off prints nothing.";

        #region ProjectSettings
        // Stored per project through DebugxStaticData (these EditorPrefs keys used to be machine-wide, so toggling them in
        // one project changed every project); the old machine-wide value is the default until it is set here.
        // 经 DebugxStaticData 按项目存储（这些 EditorPrefs 键以前是全机共享的，在一个项目里切换会改到所有项目）；在此设置之前以旧的全机值为默认。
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
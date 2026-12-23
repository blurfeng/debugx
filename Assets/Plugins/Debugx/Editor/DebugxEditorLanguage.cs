using System;
using UnityEditor;
using UnityEditorInternal;

namespace DebugxLog.Editor
{
    internal enum DebugxLanguage
    {
        System,
        Chinese,
        English,
    }

    /// <summary>
    /// The language of the Debugx Console and the two settings pages, shared by every project on this machine.
    /// Debugx Console 与两个设置页的界面语言，本机所有工程共用。
    /// </summary>
    internal static class DebugxEditorLanguage
    {
        // Not const: the tests swap it, to stay out of the user's preferences.
        // 不用 const：测试会换掉它，不碰用户的偏好。
        private static string PrefPrefix = "Debugx.";

        /// <summary>Raised after the setting changed. 设置改变后触发。</summary>
        internal static event Action Changed;

        internal static DebugxLanguage Setting
        {
            get
            {
                int value = EditorPrefs.GetInt(PrefPrefix + "Language", -1);
                if (value >= 0) return (DebugxLanguage)value;

                // Once: older Consoles saved LangChinese = false for people who never chose too, so only true counts.
                // The old key stays for projects still on an older version.
                // 只迁移一次：旧版 Console 给没选过的人也存了 LangChinese = false，故只认 true。旧键留给仍用旧版本的工程。
                var moved = EditorPrefs.GetBool(PrefPrefix + "Console.LangChinese", false)
                    ? DebugxLanguage.Chinese : DebugxLanguage.System;
                EditorPrefs.SetInt(PrefPrefix + "Language", (int)moved);
                return moved;
            }
            set
            {
                if (value == Setting) return;
                EditorPrefs.SetInt(PrefPrefix + "Language", (int)value);
                Changed?.Invoke();
                InternalEditorUtility.RepaintAllViews(); // the settings pages are IMGUI. 设置页是 IMGUI。
            }
        }

        internal static bool IsChinese
        {
            get
            {
                DebugxLanguage setting = Setting;
                return setting == DebugxLanguage.Chinese
                       || setting == DebugxLanguage.System && DebugxStaticData.IsChineseSimplified;
            }
        }
    }
}

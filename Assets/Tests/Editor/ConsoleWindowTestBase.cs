using System;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // For tests that open a DebugxConsoleWindow: the window keeps its preferences (shared by every project on the machine, and
    // by test runs in parallel) and its logs under a prefix of the test's own, so it starts from the defaults and never
    // touches the user's; clearing it leaves the native Console alone. NUnit runs this SetUp before the derived class's and this
    // TearDown after it, so the derived TearDown must close the window.
    // 供会打开 DebugxConsoleWindow 的测试使用：窗口的偏好（本机所有工程、并行的测试共用）和留存的日志都存在测试自己的前缀下，
    // 因此从默认值开始，也不碰用户的；清空它时不影响原生 Console。NUnit 先跑这里的 SetUp 再跑子类的，TearDown 则相反，
    // 所以子类的 TearDown 要关掉窗口。
    public abstract class ConsoleWindowTestBase
    {
        // Every key the window saves under its prefix. 窗口在其前缀下保存的全部键。
        private static readonly string[] Prefs =
        {
            "ShowLog", "ShowWarning", "ShowError", "OnlyDebugx", "NetTagMode", "SearchRegex", "SearchMatchCase", "SearchStack",
            "ClearOnPlay", "ClearOnRecompile", "ClearOnBuild", "ShowTimestamp", "MemberTags", "InternalCalls", "Collapse",
            "BufferCapacity", "ShowFrame", "RowLines", "DetailHeight",
            "Language", "Console.LangChinese", // DebugxEditorLanguage
        };

        private string _prefix, _userPrefix, _userLanguagePrefix;
        private bool _redirect;
        private Action<string> _copy;

        /// <summary>What the Console copied last, which never reaches the user's clipboard. Console 上次复制的内容，不会进用户的剪贴板。</summary>
        protected string Copied { get; private set; }

        protected string PersistKey => _prefix + "PersistedLogs"; // DebugxConsoleWindow.PersistKey

        private static FieldInfo PrefPrefix => StaticField(typeof(DebugxConsoleWindow), "PrefPrefix");

        private static FieldInfo LanguagePrefPrefix => StaticField(
            typeof(DebugxConsoleWindow).Assembly.GetType("DebugxLog.Editor.DebugxEditorLanguage"), "PrefPrefix");

        /// <summary>Where the test's language setting lives. 测试的语言设置所在的前缀。</summary>
        protected string LanguagePrefix => _prefix;

        // Not the Enabled property, which saves the preference. 不用 Enabled 属性，它会保存偏好。
        private static FieldInfo Redirect => StaticField(
            typeof(DebugxConsoleWindow).Assembly.GetType("DebugxLog.Console.Editor.NativeConsoleRedirect"), "_enabled");

        private static FieldInfo StaticField(Type type, string name)
        {
            FieldInfo f = type?.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(f, $"{name} not found; update this test after renaming it.");
            return f;
        }

        // As the language dropdown does. 与语言下拉的做法一样。
        protected static void SetLanguage(bool chinese)
        {
            PropertyInfo setting = typeof(DebugxConsoleWindow).Assembly.GetType("DebugxLog.Editor.DebugxEditorLanguage")
                .GetProperty("Setting", BindingFlags.NonPublic | BindingFlags.Static);
            setting.SetValue(null, Enum.ToObject(setting.PropertyType, chinese ? 1 : 2));
        }

        // Destroying a shown window would leave its empty frame on the user's screen; Close() throws for one never shown.
        // 直接销毁显示着的窗口会在用户屏幕上留下空的外框；而对从没显示过的窗口，Close() 会抛异常。
        protected static void Close(EditorWindow window)
        {
            if (!window) return;
            if (window.rootVisualElement.panel == null)
            {
                Object.DestroyImmediate(window);
                return;
            }
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs an error here too. 没有图形设备的批处理模式下这里也会报错。
            window.Close();
        }

        [SetUp]
        public void IsolateConsole()
        {
            _copy = ConsoleTextUtil.Copy;
            ConsoleTextUtil.Copy = text => Copied = text;
            Copied = null;
            _userPrefix = (string)PrefPrefix.GetValue(null);
            _redirect = (bool)Redirect.GetValue(null);
            _prefix = "ConsoleWindowTestBase." + Guid.NewGuid().ToString("N") + ".";
            PrefPrefix.SetValue(null, _prefix);
            _userLanguagePrefix = (string)LanguagePrefPrefix.GetValue(null);
            LanguagePrefPrefix.SetValue(null, _prefix);
            EditorPrefs.SetInt(_prefix + "Language", 2); // English, whatever the machine's language. 不管本机语言，一律英文。
            Redirect.SetValue(null, false);
        }

        [TearDown]
        public void RestoreConsole()
        {
            ConsoleTextUtil.Copy = _copy;
            PrefPrefix.SetValue(null, _userPrefix);
            LanguagePrefPrefix.SetValue(null, _userLanguagePrefix);
            Redirect.SetValue(null, _redirect);
            foreach (string key in Prefs)
                if (EditorPrefs.HasKey(_prefix + key)) EditorPrefs.DeleteKey(_prefix + key); // deleting is slow. 删除很慢。
            EditorPrefs.DeleteKey(_prefix + "HiddenMembers[" + Application.dataPath + "]"); // kept per project. 按工程保存。
            DebugxStaticData.PlayerPrefsDeleteKey(_prefix + "ErrorPauseMoved"); // kept per project. 按工程保存。
            SessionState.EraseString(PersistKey);
        }
    }
}

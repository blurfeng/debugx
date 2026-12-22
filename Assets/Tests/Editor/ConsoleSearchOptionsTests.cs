using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace DebugxLog.Tests
{
    // P2-6: the Editor Console's search box. The window is shown so its field sends change events; its preferences are put back.
    // P2-6：Editor Console 的搜索框。显示窗口，搜索框才会派发变化事件；测完还原窗口的偏好。
    public class ConsoleSearchOptionsTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const string Prefix = "Debugx.Console.";
        private const string PersistKey = Prefix + "PersistedLogs"; // DebugxConsoleWindow.PersistKey

        private static readonly string[] BoolPrefs =
        {
            "ShowLog", "ShowWarning", "ShowError", "OnlyDebugx", "SearchRegex", "SearchMatchCase", "SearchStack", "ClearOnPlay",
            "ClearOnRecompile", "ClearOnBuild", "LangChinese", "ShowTimestamp", "StackScriptOnly", "Collapse",
        };

        private readonly Dictionary<string, bool> _prefs = new Dictionary<string, bool>();
        private string _persisted;
        private DebugxConsoleWindow _window;

        [SetUp]
        public void SetUp()
        {
            _prefs.Clear();
            foreach (string key in BoolPrefs)
                if (EditorPrefs.HasKey(Prefix + key)) _prefs[key] = EditorPrefs.GetBool(Prefix + key);
            foreach (string key in new[] { "SearchRegex", "SearchMatchCase", "SearchStack", "LangChinese" })
                EditorPrefs.DeleteKey(Prefix + key);
            _persisted = SessionState.GetString(PersistKey, string.Empty);
            SessionState.EraseString(PersistKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (_window) Object.DestroyImmediate(_window);
            foreach (string key in BoolPrefs)
            {
                if (_prefs.TryGetValue(key, out bool value)) EditorPrefs.SetBool(Prefix + key, value);
                else EditorPrefs.DeleteKey(Prefix + key);
            }
            SessionState.SetString(PersistKey, _persisted);
        }

        private void Open()
        {
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs errors for shown windows. 没有图形设备的批处理模式下显示窗口会报错。
            if (_window) Object.DestroyImmediate(_window);
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            _window.Show();
            if (Box == null) _window.CreateGUI();
        }

        private T Field<T>(string name)
        {
            FieldInfo f = typeof(DebugxConsoleWindow).GetField(name, Private);
            Assert.IsNotNull(f, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return (T)f.GetValue(_window);
        }

        private ToolbarPopupSearchField Box => Field<ToolbarPopupSearchField>("_searchField");
        private LogFilter Filter => Field<DebugxLogStore>("_store").Filter;
        private StyleColor TextColor => Box.Q(TextField.textInputUssName).style.color;

        private List<DropdownMenuAction> Options()
        {
            Box.menu.PrepareForDisplay(null);
            return Box.menu.MenuItems().OfType<DropdownMenuAction>().ToList();
        }

        private void Type(string text)
        {
            using (ChangeEvent<string> evt = ChangeEvent<string>.GetPooled(Box.value, text))
            {
                Box.SetValueWithoutNotify(text);
                evt.target = Box;
                Box.SendEvent(evt);
            }
            Assert.AreEqual(text, Filter.Criteria.Search.Text, "the box's change event must have arrived");
        }

        [Test]
        public void Options_SurviveTyping_AndReopening()
        {
            Open();
            Assert.IsTrue(Options().All(o => o.status == DropdownMenuAction.Status.Normal), "all off by default");
            foreach (DropdownMenuAction option in Options()) option.Execute();
            Assert.IsTrue(Options().All(o => o.status == DropdownMenuAction.Status.Checked));

            Type("a");
            Type("ab");
            Assert.IsTrue(Filter.Criteria.Search.UseRegex && Filter.Criteria.Search.CaseSensitive && Filter.Criteria.Search.SearchStackTrace);

            Open();
            SearchQuery reopened = Filter.Criteria.Search;
            Assert.IsTrue(reopened.IsEmpty, "the text is not kept");
            Assert.IsTrue(reopened.UseRegex && reopened.CaseSensitive && reopened.SearchStackTrace);
            StringAssert.Contains("Regular Expression, Match Case, Search Stack Trace", Box.tooltip);

            Options()[1].Execute();
            Open();
            Assert.IsTrue(Filter.Criteria.Search.UseRegex && !Filter.Criteria.Search.CaseSensitive && Filter.Criteria.Search.SearchStackTrace);
        }

        [Test]
        public void InvalidRegex_ShowsInTheBox_UntilFixed()
        {
            Open();
            Options()[0].Execute();
            Type("(");
            StringAssert.StartsWith("Invalid regex", Box.tooltip);
            StringAssert.Contains(Filter.InvalidRegexMessage, Box.tooltip);
            Assert.AreEqual(DebugxConsoleStyle.SearchErrorColor, TextColor.value);

            Type("(a)");
            StringAssert.DoesNotContain("Invalid", Box.tooltip);
            Assert.AreEqual(StyleKeyword.Null, TextColor.keyword);
        }

        [Test]
        public void SwitchingTheLanguage_SwitchesMenuAndTooltip()
        {
            Open();
            Options()[0].Execute();
            Type("(");
            MethodInfo toggle = typeof(DebugxConsoleWindow).GetMethod("ToggleLanguage", Private);
            Assert.IsNotNull(toggle, "DebugxConsoleWindow.ToggleLanguage not found; update this test after renaming it.");

            toggle.Invoke(_window, null);
            CollectionAssert.AreEqual(new[] { "正则表达式", "区分大小写", "搜索堆栈" }, Options().Select(o => o.name));
            StringAssert.StartsWith("正则写错", Box.tooltip);

            toggle.Invoke(_window, null);
            CollectionAssert.AreEqual(new[] { "Regular Expression", "Match Case", "Search Stack Trace" }, Options().Select(o => o.name));
            StringAssert.StartsWith("Invalid regex", Box.tooltip);
        }
    }
}

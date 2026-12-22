using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace DebugxLog.Tests
{
    // P2-6: the Editor Console's search box. The window is shown so its field sends change events.
    // P2-6：Editor Console 的搜索框。显示窗口，搜索框才会派发变化事件。
    public class ConsoleSearchOptionsTests : ConsoleWindowTestBase
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private DebugxConsoleWindow _window;

        [TearDown]
        public void TearDown()
        {
            Close(_window);
        }

        private void Open()
        {
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs errors for shown windows. 没有图形设备的批处理模式下显示窗口会报错。
            Close(_window);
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

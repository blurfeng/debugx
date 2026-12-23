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

        private ToolbarSearchField Box => Field<ToolbarSearchField>("_searchField");
        private LogFilter Filter => Field<DebugxLogStore>("_store").Filter;
        private StyleColor TextColor => Box.Q(TextField.textInputUssName).style.color;
        // Regex, match case, stack traces. 正则、区分大小写、堆栈。
        private ToolbarToggle[] Options =>
            new[] { Field<ToolbarToggle>("_regexToggle"), Field<ToolbarToggle>("_caseToggle"), Field<ToolbarToggle>("_stackToggle") };
        private VisualElement Notice => Field<VisualElement>("_regexNotice");
        private string NoticeText => Notice.Q<Label>().text;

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
            Assert.IsTrue(Options.All(o => !o.value), "all off by default");
            foreach (ToolbarToggle option in Options) option.value = true;

            Type("a");
            Type("ab");
            Assert.IsTrue(Filter.Criteria.Search.UseRegex && Filter.Criteria.Search.CaseSensitive && Filter.Criteria.Search.SearchStackTrace);

            Open();
            SearchQuery reopened = Filter.Criteria.Search;
            Assert.IsTrue(reopened.IsEmpty, "the text is not kept");
            Assert.IsTrue(reopened.UseRegex && reopened.CaseSensitive && reopened.SearchStackTrace);
            Assert.IsTrue(Options.All(o => o.value), "the buttons show what is on");

            Options[1].value = false;
            Open();
            Assert.IsTrue(Filter.Criteria.Search.UseRegex && !Filter.Criteria.Search.CaseSensitive && Filter.Criteria.Search.SearchStackTrace);
            CollectionAssert.AreEqual(new[] { true, false, true }, Options.Select(o => o.value));
        }

        [Test]
        public void InvalidRegex_IsExplainedAboveTheList_UntilFixed()
        {
            Open();
            Options[0].value = true;
            Assert.AreEqual(DisplayStyle.None, Notice.style.display.value);
            Type("(");
            Assert.AreEqual(DisplayStyle.Flex, Notice.style.display.value);
            StringAssert.StartsWith("Invalid regex", NoticeText);
            StringAssert.Contains(Filter.InvalidRegexMessage, NoticeText);
            Assert.AreEqual(typeof(DebugxConsoleStyle).GetProperty("ErrorText", BindingFlags.NonPublic | BindingFlags.Static)
                .GetValue(null), TextColor.value);

            Type("(a)");
            Assert.AreEqual(DisplayStyle.None, Notice.style.display.value);
            Assert.AreEqual(StyleKeyword.Null, TextColor.keyword);
        }

        [Test]
        public void SwitchingTheLanguage_SwitchesButtonsAndNotice()
        {
            Open();
            Options[0].value = true;
            Type("(");
            SetLanguage(chinese: true);
            CollectionAssert.AreEqual(new[] { "正则表达式", "区分大小写", "连堆栈一起搜" }, Options.Select(o => o.tooltip));
            Assert.AreEqual("堆栈", Options[2].text);
            StringAssert.StartsWith("正则写错", NoticeText);

            SetLanguage(chinese: false);
            CollectionAssert.AreEqual(new[] { "Regular expression", "Match case", "Search stack traces too" }, Options.Select(o => o.tooltip));
            Assert.AreEqual("Stack", Options[2].text);
            StringAssert.StartsWith("Invalid regex", NoticeText);
        }
    }
}

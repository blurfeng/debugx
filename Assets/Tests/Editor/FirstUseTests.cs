using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace DebugxLog.Tests
{
    // P4-3: the notice that DEBUG_X is missing, and what an empty Console shows. The tests always compile with DEBUG_X, so
    // they swap the flag; adding the symbol for real is only tried in throwaway projects.
    // P4-3：缺 DEBUG_X 的提示，以及还没有日志时显示的内容。测试总是带 DEBUG_X 编译，所以换掉那个标志；真的添加宏只在临时工程里试。
    public class FirstUseTests : ConsoleWindowTestBase
    {
        private const BindingFlags Any =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        private static readonly Type Define = typeof(DebugxConsoleWindow).Assembly.GetType("DebugxLog.Editor.DebugxDefine", true);
        private static FieldInfo Compiled => Define.GetField("_compiled", Any);

        private DebugxConsoleWindow _window;

        [TearDown]
        public void CloseWindow()
        {
            Compiled.SetValue(null, true);
            Close(_window);
        }

        private void OpenWindow()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // batch mode logs errors for shown windows. 批处理模式下显示窗口会报错。
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            _window.Show();
            if (Get<VisualElement>("_emptyState") == null) _window.CreateGUI();
            // Only what the test adds. 只有测试放进去的日志。
            DebugxLogStore store = Get<DebugxLogStore>("_store");
            store.Stop();
            store.Pump();
            store.Clear();
            Refresh();
        }

        private T Get<T>(string field) => (T)typeof(DebugxConsoleWindow).GetField(field, Any).GetValue(_window);
        private void Refresh() => typeof(DebugxConsoleWindow).GetMethod("ForceRefresh", Any).Invoke(_window, null);
        private bool Shown(string field) => Get<VisualElement>(field).style.display == DisplayStyle.Flex;

        // ---------- DEBUG_X ----------

        private static readonly object[] Lists =
        {
            new object[] { new string[0], new[] { "DEBUG_X" } },
            new object[] { new[] { "B", "A" }, new[] { "B", "A", "DEBUG_X" } },
            new object[] { new[] { "DEBUG_X", "A" }, new[] { "DEBUG_X", "A" } },
            new object[] { new[] { " A", " DEBUG_X " }, new[] { " A", " DEBUG_X " } },
            new object[] { new[] { "DEBUG_XY", "debug_x" }, new[] { "DEBUG_XY", "debug_x", "DEBUG_X" } },
        };

        [TestCaseSource(nameof(Lists))]
        public void Adding_KeepsTheOtherSymbols_AndNeverRepeats(string[] before, string[] after) =>
            CollectionAssert.AreEqual(after, (string[])Define.GetMethod("WithSymbol", Any).Invoke(null, new object[] { before }));

        [TestCase(true, "", "Defined")]
        [TestCase(true, "DEBUG_X", "Defined")]
        [TestCase(false, "A", "Missing")]
        [TestCase(false, "A;DEBUG_X", "Pending")]
        public void State_FollowsTheCompilation(bool compiled, string declared, string expected)
        {
            object state = Define.GetMethod("StateOf", Any).Invoke(null, new object[] { compiled, declared.Split(';') });
            Assert.AreEqual(expected, state.ToString());
            Assert.AreEqual(expected != "Defined", Define.GetMethod("Notice", Any).Invoke(null, new[] { state }) != null);
            // No button while an added symbol waits for the compilation. 已添加、等编译时没有按钮。
            Assert.AreEqual(expected == "Missing", Define.GetMethod("NoticeButton", Any).Invoke(null, new[] { state }) != null);
        }

        [Test]
        public void Console_ShowsTheNotice_OnlyWithoutTheSymbol()
        {
            OpenWindow();
            Assert.IsFalse(Shown("_defineNotice"));
            Close(_window);

            Compiled.SetValue(null, false);
            OpenWindow();
            Assert.IsTrue(Shown("_defineNotice"));
        }

        // ---------- No logs yet 还没有日志 ----------

        [Test]
        public void EmptyState_ShowsOnlyWithoutAnyLog()
        {
            OpenWindow();
            Assert.IsTrue(Shown("_emptyState"), "just opened");

            DebugxLogStore store = Get<DebugxLogStore>("_store");
            store.Buffer.Add(new DebugxLogEntry(LogType.Log, "a", "a", "", DebugxLogEntry.UncategorizedKey, null, null, null,
                NetTag.None, false, LogEntryCategory.Uncategorized, DateTime.Now, 1, 0));
            Refresh();
            Assert.IsFalse(Shown("_emptyState"), "a log");

            typeof(DebugxConsoleWindow).GetMethod("ClearConsole", Any).Invoke(_window, null);
            Assert.IsTrue(Shown("_emptyState"), "cleared");
        }

        private static readonly Dictionary<string, Action<LogFilterCriteria>> Filters = new Dictionary<string, Action<LogFilterCriteria>>
        {
            ["level"] = c => c.ShowWarning = false,
            ["debugx only"] = c => c.OnlyDebugx = true,
            ["members"] = c => c.VisibleMemberKeys = new HashSet<int> { 1 },
            ["hidden members"] = c => c.HiddenMemberKeys = new HashSet<int> { 1 },
            ["net"] = c => c.NetTagMode = NetTagFilterMode.Server,
            ["search"] = c => c.Search.Text = "a",
        };

        private static string[] FilterNames => Filters.Keys.ToArray();

        [TestCaseSource(nameof(FilterNames))]
        public void EmptyState_IsNotMixedUpWithAFilter(string filter)
        {
            OpenWindow();
            Filters[filter](Get<LogFilterCriteria>("_criteria"));
            Refresh();
            Assert.IsFalse(Shown("_emptyState"));
            Assert.AreEqual(filter == "search", Shown("_noResultsLabel"));
        }

        [Test]
        public void ExampleLine_CallsAMethodThatExists()
        {
            string code = (string)typeof(DebugxConsoleWindow).GetField("ExampleCode", Any).GetValue(null);
            string[] call = code.Substring(0, code.IndexOf('(')).Split('.');
            Type logger = typeof(DebugxManager).Assembly.GetType(call[0]);
            Assert.IsNotNull(logger, call[0]);
            Assert.IsTrue(logger.GetMethods().Any(m => m.Name == call[1]), code);
        }
    }
}

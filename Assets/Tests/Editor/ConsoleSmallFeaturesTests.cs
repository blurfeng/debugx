using System;
using System.Collections.Generic;
using System.IO;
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
    // P2-7: net tag button, member counts, dropped count and the log folder.
    // P2-7：网络标签按钮、成员条数、丢弃数与日志目录。
    public class ConsoleSmallFeaturesTests : ConsoleWindowTestBase
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private DebugxConsoleWindow _window;

        [TearDown]
        public void TearDown()
        {
            Close(_window);
        }

        // Opens (or reopens) the window, with capture stopped so only the test's entries are in it.
        // 打开（或重新打开）窗口，并停掉采集，使缓冲里只有测试放进去的条目。
        private void Open()
        {
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs errors for shown windows. 没有图形设备的批处理模式下显示窗口会报错。
            Close(_window);
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            _window.Show();
            if (Field<ToolbarButton>("_netButton") == null) _window.CreateGUI();
            Store.Stop();
            Store.Pump(); // or a later Clear would let in the logs still queued. 否则之后的清空会放进还在排队的日志。
        }

        private T Field<T>(string name)
        {
            FieldInfo f = typeof(DebugxConsoleWindow).GetField(name, Private);
            Assert.IsNotNull(f, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return (T)f.GetValue(_window);
        }

        private object Call(string name, params object[] args)
        {
            MethodInfo m = typeof(DebugxConsoleWindow).GetMethod(name, Private);
            Assert.IsNotNull(m, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return m.Invoke(_window, args);
        }

        private DebugxLogStore Store => Field<DebugxLogStore>("_store");
        private Label Dropped => Field<Label>("_droppedLabel");

        private void Add(int memberKey, NetTag tag = NetTag.None)
        {
            Store.Buffer.Add(new DebugxLogEntry(LogType.Log, "m", "m", "", memberKey, null, null, null,
                tag, true, LogEntryCategory.Member, DateTime.Now, Store.Buffer.Version + 1));
        }

        [Test]
        public void NetButton_Cycles_Filters_AndSurvivesReopening()
        {
            Open();
            Store.Clear();
            Add(1, NetTag.Server);
            Add(1, NetTag.Client);
            Add(1);
            ToolbarButton button = Field<ToolbarButton>("_netButton");
            Assert.AreEqual("Net: All", button.text);

            var expected = new[] { ("Server", NetTagFilterMode.Server, 1), ("Client", NetTagFilterMode.Client, 1), ("Net: All", NetTagFilterMode.All, 3) };
            foreach ((string text, NetTagFilterMode mode, int rows) in expected)
            {
                Call("CycleNetTag");
                Assert.AreEqual(text, button.text);
                Assert.AreEqual(mode == NetTagFilterMode.All, button.style.color.keyword == StyleKeyword.Null,
                    "coloured only while filtering");
                Assert.AreEqual(mode, Store.Filter.Criteria.NetTagMode);
                Assert.AreEqual(rows, Store.Rows.Count);
            }

            Call("CycleNetTag");
            Open();
            Assert.AreEqual(NetTagFilterMode.Server, Store.Filter.Criteria.NetTagMode);
            Assert.AreEqual("Server", Field<ToolbarButton>("_netButton").text);
            Call("CycleNetTag");
            Call("CycleNetTag");
            SetLanguage(chinese: true);
            Assert.AreEqual("网络:全部", Field<ToolbarButton>("_netButton").text);
        }

        [Test]
        public void MemberWindow_ShowsEachMembersCount()
        {
            Open();
            Store.Clear();
            Add(DebugxProjectSettings.Instance.AdminInfo.key);
            Add(DebugxRawLog.UnregisteredKey);
            Add(DebugxRawLog.UnregisteredKey);
            Add(DebugxLogEntry.UncategorizedKey);
            Call("ForceRefresh");

            var content = (VisualElement)Call("BuildMembersContent");
            VisualElement Row(int key) => content.Q("member-" + key);
            string Count(int key) => Row(key).Q<Label>("count").text;
            Assert.AreEqual("1", Count(DebugxProjectSettings.Instance.AdminInfo.key));
            Assert.AreEqual("2", Count(DebugxRawLog.UnregisteredKey));
            Assert.AreEqual("Unregistered", Row(DebugxRawLog.UnregisteredKey).Q<Label>("name").text);
            Assert.AreEqual("1", Count(DebugxLogEntry.UncategorizedKey));
            foreach (DebugxMemberInfo m in DebugxProjectSettings.Instance.members)
                Assert.AreEqual(Store.Statistics.CountForMember(m.key).ToString(), Count(m.key));

            // The two pseudo-members that rarely log are listed only once they have logs. 很少打印的两个伪成员有日志才列出。
            Store.Clear();
            Call("ForceRefresh");
            content = (VisualElement)Call("BuildMembersContent");
            Assert.IsNull(Row(DebugxProjectSettings.Instance.AdminInfo.key));
            Assert.IsNull(Row(DebugxRawLog.UnregisteredKey));
            Assert.IsNotNull(Row(DebugxLogEntry.UncategorizedKey));
        }

        [Test]
        public void DroppedCount_StartsOverAtClear()
        {
            Open();
            Store.Clear();
            Store.Capacity = 2;
            Call("ClearConsole"); // shrinking may have dropped some. 收缩时可能已丢弃若干。
            Assert.AreEqual(DisplayStyle.None, Dropped.style.display.value);

            for (int i = 0; i < 5; i++) Add(1);
            Call("ForceRefresh");
            Assert.AreEqual(DisplayStyle.Flex, Dropped.style.display.value);
            Assert.AreEqual("Dropped the oldest 3 logs (keeps 2)", Dropped.text);
            SetLanguage(chinese: true);
            Assert.AreEqual("已丢弃 3 条最旧的日志（最多保留 2 条）", Dropped.text);
            SetLanguage(chinese: false);

            // Dropped by the full queue. 队列满时丢弃的。
            FieldInfo queueDrops = typeof(DebugxLogCollector).GetField("_droppedByBackpressure", Private);
            Assert.IsNotNull(queueDrops);
            queueDrops.SetValue(Store.Collector, 4L);
            Call("ForceRefresh");
            Assert.AreEqual("Dropped 7 logs", Dropped.text, "logs dropped on arrival aren't the oldest");

            // Kept with the logs across a domain reload / reopening. 随日志跨域重载、关窗保留。
            Store.Capacity = 100; // closing flushes pending native rows into the buffer. 关窗时会把待处理的原生行写进缓冲。
            Open();
            Assert.AreEqual("Dropped 7 logs", Dropped.text);

            Call("ClearConsole");
            Assert.AreEqual(DisplayStyle.None, Dropped.style.display.value);
            Add(1);
            Call("ForceRefresh");
            Assert.AreEqual(DisplayStyle.None, Dropped.style.display.value);
        }

        // A domain reload keeps the window's private fields but not its list selection; OnDisable + OnEnable stand in for it.
        // 域重载会保留窗口的私有字段，但不保留列表的选中；这里用 OnDisable + OnEnable 代替它。
        [Test]
        public void Reload_LeavesNoDetailTextOfTheOldSelection()
        {
            Open();
            Store.Clear();
            Add(1);
            Call("ForceRefresh");
            Field<ListView>("_listView").SetSelection(0);
            Assert.AreEqual("m", Field<string>("_detailCombinedText"));

            Call("OnDisable");
            Call("OnEnable");
            Store.Stop();
            Assert.AreEqual(-1, Field<int>("_selectedIndex"));
            Assert.IsEmpty(Field<string>("_detailCombinedText"));
        }

        // The label shows the search text, which may hold backslashes. 该 Label 显示搜索词，其中可能有反斜杠。
        [Test]
        public void NoResultsLabel_ShowsBackslashesAsTheyAre()
        {
            Open();
            Assert.IsFalse(Field<Label>("_noResultsLabel").parseEscapeSequences);
        }

        [Test]
        public void LogDirectory_IsTheProjectsLogsFolder()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            Assert.AreEqual(Path.Combine(project, "Logs"), DebugxManager.EditorLogDirectory);
        }
    }
}

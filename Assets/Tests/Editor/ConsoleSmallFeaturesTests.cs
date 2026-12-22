using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // P2-7: net tag button, member counts, dropped count and the log folder. The window's preferences are put back.
    // P2-7：网络标签按钮、成员条数、丢弃数与日志目录。测完还原窗口的偏好。
    public class ConsoleSmallFeaturesTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const string Prefix = "Debugx.Console.";
        private const string PersistKey = Prefix + "PersistedLogs"; // DebugxConsoleWindow.PersistKey

        private int? _netTag;
        private bool? _chinese;
        private string _persisted;
        private DebugxConsoleWindow _window;

        [SetUp]
        public void SetUp()
        {
            _netTag = EditorPrefs.HasKey(Prefix + "NetTagMode") ? EditorPrefs.GetInt(Prefix + "NetTagMode") : (int?)null;
            _chinese = EditorPrefs.HasKey(Prefix + "LangChinese") ? EditorPrefs.GetBool(Prefix + "LangChinese") : (bool?)null;
            EditorPrefs.DeleteKey(Prefix + "NetTagMode");
            EditorPrefs.DeleteKey(Prefix + "LangChinese");
            _persisted = SessionState.GetString(PersistKey, string.Empty);
            SessionState.EraseString(PersistKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (_window) Object.DestroyImmediate(_window);
            if (_netTag.HasValue) EditorPrefs.SetInt(Prefix + "NetTagMode", _netTag.Value);
            else EditorPrefs.DeleteKey(Prefix + "NetTagMode");
            if (_chinese.HasValue) EditorPrefs.SetBool(Prefix + "LangChinese", _chinese.Value);
            else EditorPrefs.DeleteKey(Prefix + "LangChinese");
            SessionState.SetString(PersistKey, _persisted);
        }

        // Opens (or reopens) the window, with capture stopped so only the test's entries are in it.
        // 打开（或重新打开）窗口，并停掉采集，使缓冲里只有测试放进去的条目。
        private void Open()
        {
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs errors for shown windows. 没有图形设备的批处理模式下显示窗口会报错。
            if (_window) Object.DestroyImmediate(_window);
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            _window.Show();
            if (Field<ToolbarButton>("_netButton") == null) _window.CreateGUI();
            Store.Stop();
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

            var expected = new[] { ("Net: S", NetTagFilterMode.Server, 1), ("Net: C", NetTagFilterMode.Client, 1), ("Net: All", NetTagFilterMode.All, 3) };
            foreach ((string text, NetTagFilterMode mode, int rows) in expected)
            {
                Call("CycleNetTag");
                Assert.AreEqual(text, button.text);
                Assert.AreEqual(mode, Store.Filter.Criteria.NetTagMode);
                Assert.AreEqual(rows, Store.Rows.Count);
            }

            Call("CycleNetTag");
            Open();
            Assert.AreEqual(NetTagFilterMode.Server, Store.Filter.Criteria.NetTagMode);
            Assert.AreEqual("Net: S", Field<ToolbarButton>("_netButton").text);
            Call("ToggleLanguage");
            Assert.AreEqual("网络:服务端", Field<ToolbarButton>("_netButton").text);
        }

        [Test]
        public void MemberMenu_ShowsEachMembersCount()
        {
            Open();
            Store.Clear();
            Add(DebugxProjectSettings.Instance.AdminInfo.key);
            Add(DebugxRawLog.UnregisteredKey);
            Add(DebugxRawLog.UnregisteredKey);
            Add(DebugxLogEntry.UncategorizedKey);
            Call("ForceRefresh");

            var items = (List<KeyValuePair<int, string>>)Call("MemberMenuItems");
            string Text(int key) => items.Find(i => i.Key == key).Value;
            StringAssert.EndsWith("(1)", Text(DebugxProjectSettings.Instance.AdminInfo.key));
            Assert.AreEqual("Unregistered (2)", Text(DebugxRawLog.UnregisteredKey));
            Assert.AreEqual("Uncategorized (1)", Text(DebugxLogEntry.UncategorizedKey));
            foreach (DebugxMemberInfo m in DebugxProjectSettings.Instance.members)
                StringAssert.EndsWith($"({Store.Statistics.CountForMember(m.key)})", Text(m.key));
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
            Assert.AreEqual("Dropped logs: 3", Dropped.text);
            Call("ToggleLanguage");
            Assert.AreEqual("已丢弃 3 条日志", Dropped.text);
            Call("ToggleLanguage");

            // Dropped by the full queue. 队列满时丢弃的。
            FieldInfo queueDrops = typeof(DebugxLogCollector).GetField("_droppedByBackpressure", Private);
            Assert.IsNotNull(queueDrops);
            queueDrops.SetValue(Store.Collector, 4L);
            Call("ForceRefresh");
            Assert.AreEqual("Dropped logs: 7", Dropped.text);

            // Kept with the logs across a domain reload / reopening. 随日志跨域重载、关窗保留。
            Store.Capacity = 100; // closing flushes pending native rows into the buffer. 关窗时会把待处理的原生行写进缓冲。
            Open();
            Assert.AreEqual("Dropped logs: 7", Dropped.text);

            Call("ClearConsole");
            Assert.AreEqual(DisplayStyle.None, Dropped.style.display.value);
            Add(1);
            Call("ForceRefresh");
            Assert.AreEqual(DisplayStyle.None, Dropped.style.display.value);
        }

        [Test]
        public void LogDirectory_IsTheProjectsLogsFolder()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            Assert.AreEqual(Path.Combine(project, "Logs"), DebugxManager.EditorLogDirectory);
        }
    }
}

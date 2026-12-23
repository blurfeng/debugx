#if DEBUG_X // Debugx.Log calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.Log 调用会被编译移除。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // P2-4: a plain left click on a log highlights its context object, nothing else does. PingObject leaves the requested id in
    // a private field of every Hierarchy window, so each test creates one and reads it back. The windows are not shown (except
    // for the test that sends real events), and the Console's private members are reached by reflection.
    // P2-4：普通左键单击日志会高亮它的 context 物体，其他操作都不会。PingObject 会把请求的 ID 留在每个 Hierarchy 窗口的私有字段里，
    // 故每个测试各建一个并从中读回。窗口都不显示（发送真实事件的那条测试除外），Console 的私有成员经反射访问。
    public class ConsoleContextPingTests : ConsoleWindowTestBase
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        // An unregistered key, so the result doesn't depend on the project's members. 未注册的 key，结果不依赖工程的成员配置。
        private const int Key = 987657;

        private bool _enableLog, _enableLogMember, _allowUnregistered;
        private int _onlyKey;
        private EditorWindow _hierarchy;
        private object _sceneHierarchy;
        private FieldInfo _requestedId;
        private DebugxConsoleWindow _window;
        private GameObject _a, _b;

        [SetUp]
        public void SetUp()
        {
            Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.SceneHierarchyWindow");
            FieldInfo sceneHierarchy = type?.GetField("m_SceneHierarchy", Private);
            _requestedId = sceneHierarchy?.FieldType.GetField("m_FrameRequestID", Private);
            Assume.That(_requestedId, Is.Not.Null, "the Hierarchy's ping request can't be read in this Unity version");
            _hierarchy = (EditorWindow)ScriptableObject.CreateInstance(type);
            _sceneHierarchy = sceneHierarchy.GetValue(_hierarchy);

            _enableLog = Debugx.enableLog;
            _enableLogMember = Debugx.enableLogMember;
            _allowUnregistered = Debugx.allowUnregisteredMember;
            _onlyKey = Debugx.logThisKeyMemberOnly;
            Debugx.enableLog = Debugx.enableLogMember = Debugx.allowUnregisteredMember = true;
            Debugx.logThisKeyMemberOnly = 0;

            _a = new GameObject("ConsoleContextPingTests A");
            _b = new GameObject("ConsoleContextPingTests B");
            OpenWindow();
        }

        [TearDown]
        public void TearDown()
        {
            CloseWindow();
            if (_hierarchy) Object.DestroyImmediate(_hierarchy);
            if (_a) Object.DestroyImmediate(_a);
            if (_b) Object.DestroyImmediate(_b);
            Debugx.enableLog = _enableLog;
            Debugx.enableLogMember = _enableLogMember;
            Debugx.allowUnregisteredMember = _allowUnregistered;
            Debugx.logThisKeyMemberOnly = _onlyKey;
        }

        private void OpenWindow()
        {
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            _window.CreateGUI();
            Filter(null);
        }

        private void CloseWindow()
        {
            Close(_window);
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
        private ListView List => Field<ListView>("_listView");

        // Take in what was logged and rebuild the list, as the window's update loop does. 摄入已打的日志并重建列表，同窗口的更新循环。
        private void Refresh()
        {
            Store.Pump();
            Call("ForceRefresh");
        }

        private void Filter(string search)
        {
            Store.SetFilterCriteria(new LogFilterCriteria { Search = new SearchQuery { Text = search } });
            Refresh();
        }

        private int Row(string message)
        {
            int i = Field<List<CollapsedRow>>("_rows").FindIndex(r => r.Entry.PlainText == message);
            Assert.GreaterOrEqual(i, 0, $"no row shows \"{message}\"");
            return i;
        }

        private VisualElement BoundRow(string message) => BoundRow(Row(message));

        private VisualElement BoundRow(int index)
        {
            var row = (VisualElement)Call("MakeRow");
            Call("BindRow", row, index);
            return row;
        }

        private static PointerDownEvent PointerDown(int button = 0, int clickCount = 1, EventModifiers modifiers = EventModifiers.None) =>
            PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = button, clickCount = clickCount, modifiers = modifiers });

        // Click the row that shows the message, by calling its handler: an unshown window dispatches no events.
        // 点击显示该消息的行：直接调用它的处理方法，因为没有显示的窗口不会派发事件。
        private void Click(string message, int button = 0, int clickCount = 1, EventModifiers modifiers = EventModifiers.None)
        {
            using (PointerDownEvent evt = PointerDown(button, clickCount, modifiers))
                Call("OnRowPointerDown", evt, BoundRow(message));
        }

        // What each row showing the message highlights when clicked, top to bottom. 从上到下点击显示该消息的每一行，各高亮了什么。
        private int[] ClickAll(string message)
        {
            var ids = new List<int>();
            List<CollapsedRow> rows = Field<List<CollapsedRow>>("_rows");
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Entry.PlainText != message) continue;
                Pinged();
                using (PointerDownEvent evt = PointerDown()) Call("OnRowPointerDown", evt, BoundRow(i));
                ids.Add(Pinged());
            }
            return ids.ToArray();
        }

        // Without a stack trace, so an entry made by hand can look the same. 不带堆栈，使手工构造的条目能与它相同。
        private static void Plain(string message, Object context, LogType type = LogType.Log) =>
            Debug.LogFormat(type, LogOption.NoStacktrace, context, "{0}", message);

        private int A => _a.GetInstanceID();
        private int B => _b.GetInstanceID();

        private void Select(string message) => List.SetSelection(Row(message));

        // The id highlighted since the last call, 0 for none. 上次调用之后高亮的 ID，没有则为 0。
        private int Pinged()
        {
            int id = Convert.ToInt32(_requestedId.GetValue(_sceneHierarchy));
            _requestedId.SetValue(_sceneHierarchy, 0);
            return id;
        }

        private void LogRows()
        {
            Debugx.Log(Key, "on A", _a);
            Debugx.Log(Key, "on B", _b);
            Debugx.Log(Key, "on nothing");
            Debugx.Log(Key, "on A again", _a.transform);
            Refresh();
            Pinged();
        }

        [Test]
        public void ClickingALog_HighlightsItsObject_EveryTime()
        {
            LogRows();
            Click("on A");
            Assert.AreEqual(_a.GetInstanceID(), Pinged());
            Select("on A"); // what the list does with that click. 列表收到这次点击后会做的事。
            Click("on A");
            Assert.AreEqual(_a.GetInstanceID(), Pinged(), "the row already selected");
            Click("on B");
            Assert.AreEqual(_b.GetInstanceID(), Pinged());
            Click("on nothing");
            Assert.AreEqual(0, Pinged());
            Click("on A again");
            Assert.AreEqual(_a.transform.GetInstanceID(), Pinged());
        }

        [Test]
        public void OnlyAPlainLeftClick_Highlights()
        {
            LogRows();
            Click("on A", button: 1);
            Assert.AreEqual(0, Pinged(), "the right button opens the menu");
            Click("on A", clickCount: 2);
            Assert.AreEqual(0, Pinged(), "the second click of a double click opens the source");
            foreach (EventModifiers extend in new[] { EventModifiers.Control, EventModifiers.Command, EventModifiers.Shift })
            {
                Click("on A", modifiers: extend);
                Assert.AreEqual(0, Pinged(), extend + " extends the selection");
            }
            Click("on A", modifiers: EventModifiers.CapsLock);
            Assert.AreEqual(_a.GetInstanceID(), Pinged(), "Caps Lock being on doesn't matter");
        }

        // The arrow keys, a status-bar click and extending the selection all arrive as selection changes.
        // 方向键、点击状态栏、加选，到这里都是选中变化。
        [Test]
        public void ChangingTheSelection_DoesNotHighlight()
        {
            LogRows();
            Select("on A");
            Select("on B");
            List.AddToSelection(Row("on A"));
            Assert.AreEqual("on B", Field<DebugxLogEntry>("_detailEntry").PlainText);
            Assert.AreEqual(0, Pinged());
        }

        // A refresh puts the selection back; the detail pane must stay on the row selected first when more are added after it.
        // 刷新会恢复选中；之后再加选时，详情应仍停在最先选中的那一行。
        [Test]
        public void AddingToTheSelection_AfterARefresh_KeepsTheDetail()
        {
            LogRows();
            Select("on nothing");
            List.AddToSelection(Row("on A"));
            Debugx.Log(Key, "later");
            Refresh();
            List.AddToSelection(Row("on B"));
            Assert.AreEqual("on nothing", Field<DebugxLogEntry>("_detailEntry").PlainText);
            CollectionAssert.AreEquivalent(new[] { Row("on nothing"), Row("on A"), Row("on B") }, List.selectedIndices);
        }

        // The list is rebuilt whenever logs come in, and a filter moves the selected row: both put the selection back.
        // 每有新日志列表都会重建，过滤也会让选中的行移动：两者都会恢复选中。
        [Test]
        public void RefreshingOrFiltering_DoesNotHighlight()
        {
            LogRows();
            Click("on A again");
            Select("on A again");
            Assert.AreEqual(_a.transform.GetInstanceID(), Pinged());

            for (int i = 0; i < 3; i++)
            {
                Debugx.Log(Key, "later " + i, _b);
                Refresh();
            }
            Assert.AreEqual(0, Pinged(), "new logs");

            Filter("again");
            Assert.AreEqual(0, List.selectedIndex, "the selection follows its entry");
            Filter(null);
            Assert.AreEqual(Row("on A again"), List.selectedIndex);
            Filter("on B");
            Assert.AreEqual(-1, List.selectedIndex);
            Assert.AreEqual(0, Pinged(), "filters");
        }

        // A collapsed row stands for its oldest log, which the detail pane shows. 折叠行代表组内最旧的日志，详情面板显示的也是它。
        [Test]
        public void CollapsedRow_HighlightsItsOldestLogsObject()
        {
            Debugx.Log(Key, "same", _b);
            Debugx.Log(Key, "same", _a);
            Store.CollapseMode = LogCollapser.Mode.ByMemberAndMessage;
            Refresh();
            Pinged();
            Click("same");
            Assert.AreEqual(_b.GetInstanceID(), Pinged());
        }

        // A destroyed object is left alone entirely: a highlight request for it would still clear the Hierarchy's search.
        // 已销毁的物体完全不处理：即使对它发出高亮请求，也会清掉 Hierarchy 的搜索。
        [Test]
        public void DestroyedObject_DoesNothing()
        {
            LogRows();
            Object.DestroyImmediate(_a);
            Click("on A");
            Assert.AreEqual(0, Pinged());
        }

        // The same through Unity's event system, which needs a shown window: the row receives the click, and an arrow key moves the
        // selection without a highlight. 经 Unity 的事件系统再验证一次，这需要显示窗口：行能收到点击；方向键移动选中时不高亮。
        [Test]
        public void RealEvents_ClickHighlights_ArrowKeyDoesNot()
        {
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs errors for shown windows. 没有图形设备的批处理模式下显示窗口会报错。
            LogRows();
            _window.Show();

            VisualElement row = BoundRow("on A");
            _window.rootVisualElement.Add(row);
            using (PointerDownEvent click = PointerDown())
            {
                click.target = row;
                row.SendEvent(click);
            }
            Assert.AreEqual(_a.GetInstanceID(), Pinged());

            Select("on A");
            VisualElement rows = List.Q<ScrollView>().contentContainer;
            using (NavigationMoveEvent down = NavigationMoveEvent.GetPooled(Vector2.down))
            {
                down.target = rows;
                rows.SendEvent(down);
            }
            Assert.AreEqual(Row("on B"), List.selectedIndex, "the arrow key must have moved the selection");
            Assert.AreEqual(0, Pinged());

            // The member's tag in the row filters instead: neither the object nor the selection. 行里的成员标签是过滤用的：不高亮物体，也不改变选中。
            Debugx.Log(-1, "tagged", _b);
            Refresh();
            Select("on B");
            VisualElement tagged = BoundRow("tagged");
            _window.rootVisualElement.Add(tagged);
            using (PointerDownEvent click = PointerDown())
            {
                click.target = tagged.Q("member-tag");
                tagged.Q("member-tag").SendEvent(click);
            }
            Assert.AreEqual(0, Pinged());
            Assert.AreEqual("on B", Field<DebugxLogEntry>("_detailEntry")?.PlainText ?? "on B");
            Assert.IsTrue(Store.Rows.All(r => r.Entry.MemberKey == -1), "only that member shows");
        }

        // Closing and opening the window goes through the same save and restore as a domain reload.
        // 关闭再打开窗口，走的是与域重载相同的保存与恢复。
        [Test]
        public void KeptLogs_StillHighlight()
        {
            LogRows();
            CloseWindow();
            OpenWindow();
            Click("on B");
            Assert.AreEqual(_b.GetInstanceID(), Pinged());
        }

        // Logs kept by a version without contextId (the plugin was upgraded while the editor was open).
        // 由没有 contextId 的版本留存的日志（编辑器开着时升级了插件）。
        [Test]
        public void KeptLogs_FromAnOlderVersion_AreRestored()
        {
            CloseWindow();
            SessionState.SetString(PersistKey, "{\"entries\":[{\"logType\":2,\"richText\":\"[Debugx] old\",\"plainText\":\"old\"," +
                "\"stackTrace\":\"stack\",\"memberKey\":1,\"memberSignature\":\"Blur\",\"colorHex\":\"ffffff\",\"header\":\"H\"," +
                "\"netTag\":1,\"isDebugx\":true,\"category\":0,\"timestampTicks\":638000000000000000,\"sequenceId\":7}]}");
            OpenWindow();

            DebugxLogEntry e = Field<List<CollapsedRow>>("_rows").Single(r => r.Entry.PlainText == "old").Entry;
            Assert.AreEqual(LogType.Warning, e.LogType);
            Assert.AreEqual("Blur", e.MemberSignature);
            Assert.AreEqual(NetTag.Server, e.NetTag);
            Assert.AreEqual(7, e.SequenceId);
            Assert.AreEqual(0, e.ContextId);
            Click("old");
            Assert.AreEqual(0, Pinged());
        }

        // From here on: logs not printed by Debugx, whose object the log callback doesn't pass on (P3-10).
        // 从这里起：不是 Debugx 打的日志，日志回调不传它们的物体（P3-10）。
        [Test]
        public void PlainLog_HighlightsItsObject()
        {
            LogAssert.ignoreFailingMessages = true;
            string longLine = new string('x', 10000);
            Debug.Log("plain", _a);
            Debug.LogWarning("warning\r\n", _b);
            Debug.LogError("<b>rich</b> error\nsecond line\n", _a);
            Debug.Log(longLine, _b);
            Debug.Log("\nstarts empty", _a);
            Debug.Log("no object");
            Refresh();
            CollectionAssert.AreEqual(new[] { A }, ClickAll("plain"));
            CollectionAssert.AreEqual(new[] { A }, ClickAll("plain"), "clicked again");
            CollectionAssert.AreEqual(new[] { B }, ClickAll("warning\r\n"));
            CollectionAssert.AreEqual(new[] { A }, ClickAll("rich error\nsecond line\n"));
            CollectionAssert.AreEqual(new[] { B }, ClickAll(longLine));
            CollectionAssert.AreEqual(new[] { A }, ClickAll("\nstarts empty"));
            CollectionAssert.AreEqual(new[] { 0 }, ClickAll("no object"));
        }

        private class ThrowsOnEnable : ScriptableObject
        {
            public static int Id;

            private void OnEnable()
            {
                Id = GetInstanceID();
                throw new InvalidOperationException("caught by Unity");
            }
        }

        // A compile message has no object; its script is highlighted, and what is selected in the editor stays selected.
        // 编译消息没有物体，高亮的是它的脚本；编辑器里的选中不变。
        [Test]
        public void CompileMessage_HighlightsItsScript()
        {
            string path = AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:MonoScript DebugxConsoleStyle").First());
            Store.Collector.InjectExternal(LogType.Error, "broken", $"(at {path.Replace('/', '\\')}:3)", LogEntryCategory.Compile);
            Store.Collector.InjectExternal(LogType.Error, "no file", null, LogEntryCategory.Compile);
            Refresh();
            Object[] selected = Selection.objects;
            Selection.activeObject = _a;
            try
            {
                Pinged();
                Click("broken");
                Assert.AreEqual(AssetDatabase.LoadMainAssetAtPath(path).GetInstanceID(), Pinged());
                Click("no file");
                Assert.AreEqual(0, Pinged());
                Assert.AreEqual(_a, Selection.activeObject);
            }
            finally { Selection.objects = selected; }
        }

        [Test]
        public void ExceptionsAndEngineErrors_HighlightTheirObject()
        {
            LogAssert.ignoreFailingMessages = true;
            Debug.LogException(new InvalidOperationException("logged"), _a);
            Object thrower = ScriptableObject.CreateInstance<ThrowsOnEnable>();
            _b.AddComponent<Camera>();
            _b.AddComponent<Camera>(); // refused with an error on B. 被拒绝，报错带的物体是 B。
            Refresh();
            CollectionAssert.AreEqual(new[] { A }, ClickAll("InvalidOperationException: logged"));
            CollectionAssert.AreEqual(new[] { ThrowsOnEnable.Id }, ClickAll("InvalidOperationException: caught by Unity"));
            string refused = Field<List<CollapsedRow>>("_rows").Last().Entry.PlainText;
            StringAssert.Contains("Camera", refused);
            CollectionAssert.AreEqual(new[] { B }, ClickAll(refused));
            Object.DestroyImmediate(thrower);
        }

        [Test]
        public void SameText_EachHighlightsItsOwnObject()
        {
            LogAssert.ignoreFailingMessages = true;
            foreach (Object o in new Object[] { _a, _b, null, _a }) Debug.Log("same", o);
            Debug.LogWarning("same", _b);
            Debug.Log("same but longer", _b);
            Debugx.Log(Key, "same", _b);
            Refresh();
            CollectionAssert.AreEqual(new[] { A, B, 0, A, B, B }, ClickAll("same"));

            Debug.Log("same", _b); // not in the list yet, but in Unity's store. 还没进列表，但已在 Unity 的存储里。
            CollectionAssert.AreEqual(new[] { A, B, 0, A, B, B }, ClickAll("same"));

            Store.CollapseMode = LogCollapser.Mode.ByMemberAndMessage;
            Refresh();
            CollectionAssert.AreEqual(new[] { A, B, B }, ClickAll("same"), "collapsed: the oldest log of the row");
        }

        // The native Console was cleared: its store holds only the newer logs. 原生 Console 被清空过：存储里只有较新的日志。
        [Test]
        public void MissingFromUnitysStore_DoesNotHighlight()
        {
            string text = "cleared " + Guid.NewGuid(); // earlier runs are still in the store. 之前跑测的日志还在存储里。
            Store.Pump();
            for (int i = 0; i < 2; i++) Store.Collector.InjectExternal(LogType.Log, text, null);
            Plain(text, _a);
            Plain(text, _b);
            Refresh();
            CollectionAssert.AreEqual(new[] { 0, 0, A, B }, ClickAll(text));
        }

        // Dropped logs are in Unity's store only, so the order no longer tells the older ones apart.
        // 被丢弃的日志只在 Unity 的存储里，之前的日志就不能再按次序区分。
        [Test]
        public void LogsBeforeADrop_DoNotHighlight()
        {
            string text = "dropped " + Guid.NewGuid();
            Store.Pump();
            Plain(text, _a);
            Store.Collector.MaxPendingEntries = 1;
            Plain(text, _b);
            Refresh();
            Store.Collector.MaxPendingEntries = 100;
            CollectionAssert.AreEqual(new[] { 0 }, ClickAll(text));
            Plain(text, _a);
            Refresh();
            CollectionAssert.AreEqual(new[] { 0, A }, ClickAll(text));
        }

        // P3-R: a list scrolled up keeps showing logs the full buffer has dropped. P3-R：上翻的列表会一直显示已被写满的缓冲挤掉的日志。
        [Test]
        public void LogsTheBufferDropped_DoNotHighlight()
        {
            string text = "evicted " + Guid.NewGuid();
            Plain(text, _a);
            Plain(text, _b);
            Refresh();
            Store.Capacity = 2;
            Plain("other 1", null);
            Plain("other 2", null);
            Store.Pump(); // the rows stay as they were. 行还是原来那些。
            CollectionAssert.AreEqual(new[] { 0, 0 }, ClickAll(text));
        }

        [Test]
        public void KeptPlainLogs_StillHighlight_WhateverWasLoggedMeanwhile()
        {
            string text = "kept " + Guid.NewGuid();
            Plain(text, _a);
            Plain(text, _b);
            Plain(text, null);
            CloseWindow();
            Plain(text, _a);
            OpenWindow();
            Plain(text, _b);
            Refresh();
            CollectionAssert.AreEqual(new[] { A, B, 0, B }, ClickAll(text));
        }

        // The first scan after a domain reload adds the logs printed before the window subscribed again.
        // 域重载后的第一次扫描会补上窗口重新订阅之前打的日志。
        [Test]
        public void LogsAddedAfterAReload_Highlight_UnlessTheSameTextWasAlsoLoggedLive()
        {
            string once = "once " + Guid.NewGuid(), twice = "twice " + Guid.NewGuid();
            Refresh();
            Call("ResetNativeMirrorCursor");
            Store.Stop();
            Plain(once, _a);
            Plain(twice, _a);
            Store.Start();
            Plain(twice, _b);
            Store.Pump();
            typeof(DebugxConsoleWindow).GetField("_nativeScanScriptRows", Private).SetValue(_window, true);
            Call("ScanNativeRows");
            Refresh();
            CollectionAssert.AreEqual(new[] { A }, ClickAll(once));
            Assert.AreEqual(0, ClickAll(twice)[0], "live");
        }

        // Ids no longer fit an int from Unity 6000.5 on. 从 Unity 6000.5 起 ID 超出 int。
        [Test]
        public void KeptLogs_ContextIdSurvivesTheJson([Values(-1234L, 1L << 62, long.MinValue)] long id)
        {
            object Static(string name, object arg) => typeof(DebugxConsoleWindow)
                .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new[] { arg });

            object saved = Static("ToPersisted", new DebugxLogEntry(LogType.Log, "m", "m", "", 1, null, null, null,
                NetTag.None, true, LogEntryCategory.Member, DateTime.Now, 1, id));
            object loaded = JsonUtility.FromJson(JsonUtility.ToJson(saved), saved.GetType());
            Assert.AreEqual(id, ((DebugxLogEntry)Static("FromPersisted", loaded)).ContextId);
        }
    }
}
#endif

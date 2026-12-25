using System;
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
    // P4-5: tags, detail pane, shortcuts and scrolling of the Editor Console.
    // P4-5：Editor Console 的标签、详情、快捷键与滚动。
    public class ConsoleListTests : ConsoleWindowTestBase
    {
        private const BindingFlags Any =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        private const string Own = "Game.Loader:Finish () (at Assets/Game/Loader.cs:42)", Engine = "UnityEngine.Debug:Log (object)",
            Tail = "Game.Tool:Run ()", Forwarder = "DebugxLogger:LogBlur (object) (at Assets/DebugxSettings/DebugxLogger.cs:9)";

        private DebugxConsoleWindow _window;

        [TearDown]
        public void TearDown() => Close(_window);

        private void Open()
        {
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs errors for shown windows. 没有图形设备的批处理模式下显示窗口会报错。
            Close(_window);
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            _window.Show();
            if (Field<ListView>("_listView") == null) _window.CreateGUI();
            Store.Stop();
            Store.Pump();
            Store.Clear();
            Root.style.width = 796; // whatever size the window opened at. 不管窗口打开时多大。
            Root.style.height = 498;
        }

        private T Field<T>(string name)
        {
            FieldInfo f = typeof(DebugxConsoleWindow).GetField(name, Any);
            Assert.IsNotNull(f, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return (T)f.GetValue(_window);
        }

        private object Call(string name, params object[] args)
        {
            MethodInfo m = typeof(DebugxConsoleWindow).GetMethod(name, Any);
            Assert.IsNotNull(m, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return m.Invoke(_window, args);
        }

        private DebugxLogStore Store => Field<DebugxLogStore>("_store");
        private ListView List => Field<ListView>("_listView");
        private VisualElement Root => _window.rootVisualElement;
        private string DetailText => Field<string>("_detailCombinedText");
        private void Layout() => Root.panel.GetType().GetMethod("ValidateLayout", Any).Invoke(Root.panel, null);
        private static bool Shown(VisualElement el) => el.style.display != DisplayStyle.None;

        private void Refresh()
        {
            Call("ForceRefresh");
            Layout();
        }

        private void Add(string rich, string message, LogType type = LogType.Log, int key = 1, string signature = "Blur",
            LogEntryCategory category = LogEntryCategory.Member, bool isDebugx = true, string stack = "", NetTag tag = NetTag.None)
        {
            Store.Buffer.Add(new DebugxLogEntry(type, rich, message, stack, key, signature, null, null, tag, isDebugx, category,
                DateTime.Now, Store.Buffer.Version + 1, 0, 7));
        }

        private void AddBlur(string message, LogType type = LogType.Log, string stack = "") =>
            Add("[Debugx][Sig: Blur] " + message, message, type, stack: stack);

        private static void Send(VisualElement target, EventBase evt)
        {
            evt.target = target;
            target.SendEvent(evt);
        }

        private void ClickTag(int row, int button = 0, int clickCount = 1)
        {
            VisualElement tag = Row(row).Q("member-tag");
            using (PointerDownEvent evt = PointerDownEvent.GetPooled(new Event
                       { type = EventType.MouseDown, button = button, clickCount = clickCount, mousePosition = tag.worldBound.center }))
                Send(tag, evt);
        }

        private VisualElement Row(int index) =>
            List.Query("tags").ToList().Select(t => t.parent).Single(r => Shown(r) && r.userData is int i && i == index);

        private string RowRich(int index)
        {
            object text = Row(index)[1].userData;
            return (string)text.GetType().GetField("Rich").GetValue(text);
        }

        // ---------- Rows 列表行 ----------

        [Test]
        public void Tags_ReplaceThePrefix_AndAClickShowsOnlyThatMember()
        {
            Open();
            AddBlur("one", stack: Own);
            Add("[Debugx]Server: [Sig: Net] two", "two", key: 2, signature: "Net", tag: NetTag.Server);
            Add("[Debugx] UnregisteredMember : three", "three", key: DebugxRawLog.UnregisteredKey, signature: null,
                category: LogEntryCategory.Unregistered);
            Add("four", "four", key: DebugxLogEntry.UncategorizedKey, signature: null, category: LogEntryCategory.Uncategorized, isDebugx: false);
            Add("by rule", "by rule", key: 2, signature: "Net", isDebugx: false);
            Refresh();

            string Tag(int row, string name)
            {
                VisualElement tags = Row(row).Q("tags");
                return Shown(tags) && Shown(tags.Q(name)) ? tags.Q<Label>(name).text : null;
            }
            CollectionAssert.AreEqual(new[] { "Blur", "Net", null, null, "Net" }, Enumerable.Range(0, 5).Select(i => Tag(i, "member-tag")));
            CollectionAssert.AreEqual(new[] { null, "Server", null, null, null }, Enumerable.Range(0, 5).Select(i => Tag(i, "net-tag")));
            CollectionAssert.AreEqual(new[] { "one", "two", "UnregisteredMember : three", "four", "by rule" },
                Enumerable.Range(0, 5).Select(RowRich));

            // Copy gives what it always gave. 复制的内容与以前一样。
            Assert.AreEqual("one\n" + Own + "\n\ntwo", ConsoleTextUtil.FormatEntriesForCopy(new[] { Store.Buffer[0], Store.Buffer[1] }, true));

            var menu = new DropdownMenu();
            using (ContextualMenuPopulateEvent evt = ContextualMenuPopulateEvent.GetPooled(null, menu, Row(0), null))
                Call("BuildRowContextMenu", evt, Row(0));
            CollectionAssert.AreEqual(new[] { "Open Source", "Only show Blur", "Hide Blur", null, "Copy Message + Stack", "Copy Message", "Copy Stack" },
                menu.MenuItems().Select(i => (i as DropdownMenuAction)?.name.Replace('\u00A0', ' ')));
            Assert.AreEqual("Hide∕a\u00A0#1", typeof(DebugxConsoleWindow).GetMethod("MenuText", Any).Invoke(null, new object[] { "Hide/a #1" }),
                "neither a submenu nor a shortcut");

            ClickTag(0, button: 1); // on Unity 6 this selects the row, as anywhere on it. Unity 6 上会选中该行，与点行的其他地方一样。
            List.SetSelection(1);
            ClickTag(0, clickCount: 2);
            Assert.IsNull(Store.Filter.Criteria.HiddenMemberKeys, "only a single left click filters");
            Assert.AreEqual(1, List.selectedIndex);
            ClickTag(4);
            CollectionAssert.AreEqual(new[] { "two", "by rule" }, Store.Rows.Select(r => r.Entry.PlainText));
            Assert.AreEqual("two", Field<DebugxLogEntry>("_detailEntry").PlainText, "the selection stays");
            CollectionAssert.AreEqual(new[] { 0 }, List.selectedIndices);
            Call("ClearFilters");

            var view = (VisualElement)Call("BuildViewContent");
            var option = view.Q<Toggle>("member-tags");
            Assert.IsTrue(option.value, "on by default");
            typeof(DebugxConsoleWindow).GetField("_memberTags", Any).SetValue(_window, false);
            Refresh();
            Assert.AreEqual("[Debugx]Server: [Sig: Net] two", RowRich(1));
            Assert.IsNull(Tag(1, "member-tag"));
            Assert.IsNull(Tag(1, "net-tag"));

            Call("SavePrefs");
            Open();
            Assert.IsFalse(Field<bool>("_memberTags"), "kept");
        }

        [Test]
        public void SearchHits_OutsideTheRowsText_AreMarked()
        {
            Open();
            AddBlur("one", stack: Own);
            AddBlur("Blur in the text");
            Refresh();
            var criteria = Field<LogFilterCriteria>("_criteria");
            criteria.Search.SearchStackTrace = true;
            void Search(string text)
            {
                criteria.Search.Text = text;
                Call("OnCriteriaChanged");
                Layout();
            }
            bool TagLit(int row)
            {
                VisualElement tag = Row(row).Q("member-tag");
                return tag.style.borderTopColor.value != tag.style.backgroundColor.value;
            }
            bool InStack(int row) => Shown(Row(row).Q("in-stack"));

            Search("blur");
            Assert.IsTrue(TagLit(0));
            Assert.IsFalse(TagLit(1), "the hit in the text is highlighted there");
            Assert.IsFalse(InStack(0));
            Search("Loader");
            Assert.AreEqual(1, Store.Rows.Count);
            Assert.IsTrue(InStack(0));
            Assert.IsFalse(TagLit(0));
            Search("");
            Assert.IsFalse(InStack(0));
        }

        // Measuring a hit keeps the tags that change the width. 量命中的宽度时保留会改变宽度的标签。
        [TestCase("<color=#FFF>ab</color>", 0, 14, "ab")]
        [TestCase("a<b>bc</b>d", 0, 5, "a<b>b</b>")]
        [TestCase("a<b>bc</b>d", 0, 11, "a<b>bc</b>d")]
        [TestCase("<b>x\nyz</b>", 5, 6, "<b>y</b>")]
        [TestCase("<size=20><i>x</i></size> y", 0, 13, "<size=20><i>x</i></size>")]
        [TestCase("hp < 0", 0, 6, "hp < 0")]
        public void RichPart(string rich, int from, int to, string expected) =>
            Assert.AreEqual(expected, typeof(DebugxConsoleWindow).GetMethod("RichPart", Any).Invoke(null, new object[] { rich, from, to }));

        // ---------- Detail 详情 ----------

        private static (string[] Frames, int Folded) Frames(bool internalCalls, params string[] stack)
        {
            object[] args = { string.Join("\n", stack), internalCalls, 0 };
            var frames = (List<StackFrameInfo>)typeof(DebugxConsoleWindow).GetMethod("DetailFrames", Any).Invoke(null, args);
            return (frames.Select(f => f.RawLine).ToArray(), (int)args[2]);
        }

        [Test]
        public void InternalCalls_AreFolded_UnlessNothingElseIsThere()
        {
            (string[] frames, int folded) = Frames(false, Engine, Forwarder, Own, Tail);
            CollectionAssert.AreEqual(new[] { Own }, frames);
            Assert.AreEqual(2, folded);
            (frames, folded) = Frames(true, Engine, Forwarder, Own, Tail);
            CollectionAssert.AreEqual(new[] { Engine, Own, Tail }, frames, "in their own order");
            Assert.AreEqual(2, folded);
            // The forwarder never shows, so its source file doesn't count. 转发帧从不显示，它的源文件不算。
            (frames, folded) = Frames(false, Engine, Forwarder, Tail);
            CollectionAssert.AreEqual(new[] { Engine, Tail }, frames);
            Assert.AreEqual(0, folded);
            const string rethrown = "Rethrow as TypeInitializationException: outer";
            (frames, folded) = Frames(false, Own, rethrown, Tail);
            CollectionAssert.AreEqual(new[] { Own, rethrown }, frames, "not a call");
            Assert.AreEqual(1, folded);
            (frames, folded) = Frames(false, "");
            Assert.IsEmpty(frames);
            Assert.AreEqual(0, folded);
        }

        [Test]
        public void Detail_HeaderAndInternalCalls()
        {
            Open();
            AddBlur("one", LogType.Error, Engine + "\n" + Own);
            AddBlur("two", LogType.Log, Engine + "\n" + Own);
            AddBlur("three", LogType.Log, Engine);
            Refresh();
            Assert.IsFalse(Shown(Root.Q("detail-header")));
            Assert.IsTrue(Shown(Root.Q("detail-hint")));

            List.SetSelection(0);
            Layout();
            Assert.IsTrue(Shown(Root.Q("detail-header")));
            Assert.IsFalse(Shown(Root.Q("detail-hint")));
            Assert.AreEqual("Assets/Game/Loader.cs:42", Root.Q<Label>("detail-source").text);
            Assert.AreEqual("frame 7", Root.Q<Label>("detail-frame").text);
            Assert.IsTrue(Shown(Root.Q("detail-frame")));
            Assert.AreEqual("Blur", Root.Q("detail-header").Q<Label>("member-tag").text);
            StringAssert.StartsWith("one\nGame.Loader:Finish", DetailText);
            StringAssert.DoesNotContain(Engine, DetailText);

            Call("ToggleInternalCalls");
            StringAssert.StartsWith("one\n" + Engine + "\nGame.Loader:Finish", DetailText);
            Refresh();
            StringAssert.Contains(Engine, DetailText, "a refresh leaves it open");
            List.SetSelection(1);
            StringAssert.DoesNotContain(Engine, DetailText, "only for the log it was opened for");
            List.SetSelection(2);
            Assert.AreEqual("three\n" + Engine, DetailText);
            Assert.IsFalse(Shown(Root.Q("detail-source")));

            Root.style.width = 400;
            Layout();
            Assert.IsFalse(Shown(Root.Q("detail-frame")), "left out when narrow");

            // The older preference is not read: it was saved without anyone choosing it. 旧偏好不读：没人选过它也会被保存。
            string prefix = (string)typeof(DebugxConsoleWindow).GetField("PrefPrefix", Any).GetValue(null);
            EditorPrefs.SetBool(prefix + "StackScriptOnly", false);
            Open();
            EditorPrefs.DeleteKey(prefix + "StackScriptOnly");
            Assert.IsFalse(Field<bool>("_showInternalCalls"));
        }

        // As after the editor theme was changed: Unity leaves a window the tab icon it was given.
        // 与换了编辑器皮肤后一样：窗口的标签页图标，Unity 不会自己换。
        [Test]
        public void TabIcon_FollowsTheSkin()
        {
            Open();
            _window.titleContent = new GUIContent("Debugx Console", Texture2D.whiteTexture);
            typeof(DebugxConsoleWindow).GetField("_rowsProSkin", Any).SetValue(_window, !EditorGUIUtility.isProSkin);
            Call("OnEditorUpdate");
            StringAssert.StartsWith((EditorGUIUtility.isProSkin ? "d_" : "") + "UnityEditor.ConsoleWindow", _window.titleContent.image.name);
        }

        // ---------- Keys 快捷键 ----------

        private void Key(VisualElement target, KeyCode key, EventModifiers modifiers = EventModifiers.None)
        {
            using (KeyDownEvent evt = KeyDownEvent.GetPooled('\0', key, modifiers)) Send(target, evt);
        }

        [Test]
        public void Keys_FindErrors_Search_AndLeaveTextFieldsAlone()
        {
            Open();
            foreach ((string text, LogType type) in new[] { ("a", LogType.Log), ("b", LogType.Error), ("c", LogType.Log), ("d", LogType.Exception) })
                AddBlur(text, type);
            Refresh();
            VisualElement field = Root.Q<ToolbarSearchField>().Q<TextField>();

            var visited = new List<int>();
            foreach (EventModifiers m in new[] { EventModifiers.None, EventModifiers.None, EventModifiers.None, EventModifiers.Shift, EventModifiers.Shift })
            {
                Key(visited.Count == 0 ? field : List, KeyCode.F8, m);
                visited.Add(List.selectedIndex);
            }
            CollectionAssert.AreEqual(new[] { 1, 3, 1, 3, 1 }, visited, "from the search box too, and around the ends");

            EventModifiers action = Application.platform == RuntimePlatform.OSXEditor ? EventModifiers.Command : EventModifiers.Control;
            Key(List, KeyCode.F, action);
            Assert.AreEqual(Field<ToolbarSearchField>("_searchField"), Root.panel.focusController.focusedElement, "Ctrl+F");

            Field<ToolbarSearchField>("_searchField").value = "d";
            Refresh();
            Assert.AreEqual(1, Store.Rows.Count);
            foreach (KeyCode key in new[] { KeyCode.C, KeyCode.Return })
                using (KeyDownEvent evt = KeyDownEvent.GetPooled('\0', key, key == KeyCode.C ? action : EventModifiers.None))
                {
                    evt.target = field;
                    Call("OnWindowKeyDown", evt);
                    Assert.IsFalse(evt.isPropagationStopped, key + " belongs to the text field");
                }

            Key(field, KeyCode.Escape);
            Assert.AreEqual("", Field<ToolbarSearchField>("_searchField").value);
            Assert.AreEqual(4, Store.Rows.Count);
        }

        // On Esc a text field puts back what it held when it got the focus. 按 Esc 时，文本框会放回它得到焦点时的文字。
        [Test]
        public void Escape_ClearsTheSearchForGood()
        {
            Open();
            var search = Field<ToolbarSearchField>("_searchField");
            search.value = "old";
            search.Focus();
            search.value = "new";
            VisualElement text = search.Q<TextField>().Q<TextElement>(); // where real keys go. 真按键送到的地方。
            for (int press = 1; press <= 3; press++)
            {
                Key(text, KeyCode.Escape);
                Assert.AreEqual("", search.value, "press " + press);
            }
            Assert.AreSame(search, Root.panel.focusController.focusedElement, "ready for the next search");
        }

        // Unity takes the focus from a control that is hidden, and a window without a focused element gets no keys.
        // 控件被隐藏后 Unity 会收走它的焦点，而窗口里没有元素得到焦点时收不到按键。
        [Test]
        public void HiddenButton_HandsTheFocusToTheList()
        {
            Open();
            for (int i = 0; i < 200; i++) AddBlur("log " + i);
            Refresh();
            Field<ScrollView>("_listScroll").scrollOffset = Vector2.zero;
            Layout();
            AddBlur("new");
            Refresh();
            Button button = Root.Q<Button>("new-logs");
            Assert.IsTrue(Shown(button));
            button.Focus();
            Assert.AreSame(button, Root.panel.focusController.focusedElement);
            using (NavigationSubmitEvent press = NavigationSubmitEvent.GetPooled()) Send(button, press);
            Layout();
            Assert.IsFalse(Shown(button));
            Assert.IsNull(Root.panel.focusController.focusedElement);
            Type panel = Root.panel.GetType();
            object scheduler = (panel.GetProperty("timerEventScheduler", Any) ?? panel.GetProperty("scheduler", Any)).GetValue(Root.panel); // 2022.3, Unity 6
            scheduler.GetType().GetMethod("UpdateScheduledEvents", Any).Invoke(scheduler, null);
            Assert.AreSame(List, Root.panel.focusController.focusedElement);
        }

        // As Unity does it: the window is told first, the control gets its focus back afterwards. 与 Unity 的顺序一样：先通知窗口，再把焦点还给控件。
        [Test]
        public void SearchBox_HasTheFocusAgain_AfterAnotherWindowHadIt()
        {
            Open();
            Assert.AreSame(List, Root.panel.focusController.focusedElement, "at first");
            var search = Field<ToolbarSearchField>("_searchField");
            search.Focus();
            void Panel(string method) => Root.panel.GetType().GetMethod(method, Any).Invoke(Root.panel, null);
            Panel("Blur");
            Assert.IsNull(Root.panel.focusController.focusedElement);
            Call("OnFocus");
            Panel("Focus");
            Panel("ValidateFocus");
            Assert.AreSame(search, Root.panel.focusController.focusedElement);
        }

        // Rows bound again without a change are left alone, so every option and the search have to count as one.
        // 没有变化的行重新绑定时会跳过，所以每个选项与搜索都要算作变化。
        [Test]
        public void Rows_FollowTheSearchTheOptionsAndTheirCount()
        {
            Open();
            AddBlur("needle one", stack: Own);
            AddBlur("needle one", stack: Own);
            Refresh();
            object Text(string field)
            {
                object text = Row(0)[1].userData;
                return text.GetType().GetField(field).GetValue(text);
            }

            Assert.IsNull(Text("Visible"));
            Field<ToolbarSearchField>("_searchField").value = "needle";
            Assert.IsNotNull(Text("Visible"), "search hits");
            Field<ToolbarSearchField>("_searchField").value = "";
            Assert.IsNull(Text("Visible"), "gone again");

            foreach (string option in new[] { "_showTimestamp", "_showFrame" })
            {
                FieldInfo f = typeof(DebugxConsoleWindow).GetField(option, Any);
                float left = (float)Text("TextLeft");
                f.SetValue(_window, !(bool)f.GetValue(_window));
                List.RefreshItems();
                Assert.AreNotEqual(left, (float)Text("TextLeft"), option);
            }
            typeof(DebugxConsoleWindow).GetField("_memberTags", Any).SetValue(_window, false);
            List.RefreshItems();
            StringAssert.StartsWith("[Debugx]", RowRich(0), "the original text");

            Store.CollapseMode = LogCollapser.Mode.ByMemberAndMessage;
            Refresh();
            Assert.AreEqual("2", Row(0).Q<Label>("badge").text);
            AddBlur("needle one", stack: Own);
            Refresh();
            Assert.AreEqual("3", Row(0).Q<Label>("badge").text);

            Field<ToolbarToggle>("_stackToggle").value = true;
            Field<ToolbarSearchField>("_searchField").value = "Loader";
            Assert.AreEqual("In stack", Row(0).Q<Label>("in-stack").text);
            SetLanguage(chinese: true);
            Assert.AreEqual("命中堆栈", Row(0).Q<Label>("in-stack").text);
        }

        // ---------- Scrolling 滚动 ----------

        // The notice takes its height from the list, at the same moment as the filter makes it shorter.
        // 提示条的高度是从列表里让出来的，同时过滤又让列表变短。
        [Test]
        public void NoticeAboveTheList_LeavesItFollowingNewLogs([Values(1, 5, 60)] int hidden)
        {
            Open();
            for (int i = 0; i < hidden; i++)
                Add("plain", "plain", key: DebugxLogEntry.UncategorizedKey, signature: null, category: LogEntryCategory.Uncategorized, isDebugx: false);
            for (int i = 0; i < 200; i++) AddBlur("log " + i);
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            float view = scroll.contentViewport.layout.height;
            foreach (bool notice in new[] { true, false, true })
            {
                Field<LogFilterCriteria>("_criteria").OnlyDebugx = notice;
                Call("OnCriteriaChanged");
                Layout();
                if (notice) Assert.Less(scroll.contentViewport.layout.height, view, "the notice shows");
                Assert.IsTrue(Field<bool>("_stickToBottom"), "right after the filter");
                Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, "right after the filter");
                AddBlur("new");
                Refresh();
                Assert.IsTrue(Field<bool>("_stickToBottom"));
                Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, "at the newest");
            }

            scroll.scrollOffset -= new Vector2(0f, 40f);
            Assert.IsFalse(Field<bool>("_stickToBottom"), "scrolling up still stops it");
        }

        // More than a screenful is left, but it ends above the old position: the list is at its end again.
        // 剩下的仍超过一屏，但末尾在原位置之上：列表又到底了。
        [Test]
        public void ScrolledUpList_ThatAFilterShortens_FollowsNewLogsAgain()
        {
            Open();
            for (int i = 0; i < 200; i++) AddBlur(i % 4 == 0 ? "keep" : "drop");
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            scroll.scrollOffset = new Vector2(0f, scroll.verticalScroller.highValue * 0.8f);
            Layout();
            Assert.IsFalse(Field<bool>("_stickToBottom"));

            Field<LogFilterCriteria>("_criteria").Search.Text = "keep";
            Call("OnCriteriaChanged");
            Layout();
            Assert.Greater(scroll.verticalScroller.highValue, 100f, "still more than a screenful");
            AddBlur("keep last");
            Refresh();
            Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, "at the newest");
            Assert.IsFalse(Shown(Root.Q<Button>("new-logs")));
        }

        // Unity 2022.3 logs an error when a layout doesn't settle within a few passes, and that error shows up in this very list.
        // It takes a few hundred rows to go. Unity 2022.3 布局几轮还定不下来时会报错，而这条报错正好出现在这个列表里。要少掉几百行才会触发。
        [Test]
        public void LongList_ThatGetsShorter_SettlesWithoutLayoutErrors()
        {
            Open();
            for (int i = 0; i < 2000; i++) AddBlur(i % 20 == 0 ? "keep" : "drop");
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            void AtNewest(string when)
            {
                Assert.IsTrue(Field<bool>("_stickToBottom"), when);
                Assert.Greater(scroll.verticalScroller.highValue, 100f, when + ": more than a screenful");
                Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, when);
            }
            var errors = new List<string>();
            void OnLog(string message, string stack, LogType type)
            {
                if (message.StartsWith("Layout update is struggling", StringComparison.Ordinal)) errors.Add(message);
            }

            Application.logMessageReceived += OnLog;
            try
            {
                Field<LogFilterCriteria>("_criteria").Search.Text = "keep";
                Call("OnCriteriaChanged");
                Layout();
                AtNewest("after a search");

                Field<LogFilterCriteria>("_criteria").Search.Text = "";
                Call("OnCriteriaChanged");
                Layout();
                AtNewest("after clearing the search");

                Store.Clear();
                for (int i = 0; i < 100; i++) AddBlur("new");
                Refresh();
                AtNewest("after a clear");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
            Assert.IsEmpty(errors);
        }

        // Five lines per row are taller than the list at its smallest. 每行 5 行时，一行比压到最矮的列表还高。
        [Test]
        public void RowTallerThanTheList_FollowsNewLogs()
        {
            Open();
            Call("SetRowLines", 5);
            Root.style.height = 200;
            var scroll = Root.Q<ListView>().Q<ScrollView>();
            for (int i = 0; i < 20; i++)
            {
                AddBlur("log " + i);
                Refresh();
                Assert.Less(scroll.contentViewport.layout.height, List.fixedItemHeight);
                Assert.IsTrue(Field<bool>("_stickToBottom"), "log " + i);
                Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, "log " + i);
            }
        }

        [Test]
        public void ListThatFits_ShowsTheNewestWhenTheWindowGetsShorter()
        {
            Open();
            for (int i = 0; i < 15; i++) AddBlur("log " + i);
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            Assert.Less(scroll.verticalScroller.highValue, 1f, "they fit");
            Root.style.height = 400;
            Layout();
            Assert.Greater(scroll.verticalScroller.highValue, 20f, "they no longer do");
            Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, "at the newest");
        }

        [Test]
        public void ListThatFits_StartsAtTheTop()
        {
            Open();
            for (int i = 0; i < 3; i++) AddBlur("log " + i);
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            void AtTop(string when) =>
                Assert.AreEqual(scroll.contentViewport.worldBound.y, Row(0).worldBound.y, 1f, when);
            AtTop("a few logs");
            Root.style.height = 540;
            Layout();
            AtTop("a taller window");

            for (int i = 0; i < 200; i++) AddBlur("more " + i);
            Refresh();
            Field<LogFilterCriteria>("_criteria").Search.Text = "log 1";
            Call("OnCriteriaChanged");
            Layout();
            AtTop("after a filter");
        }

        private bool InView(int index)
        {
            var scroll = Field<ScrollView>("_listScroll");
            float top = index * List.fixedItemHeight - scroll.scrollOffset.y;
            return top > -1f && top + List.fixedItemHeight < scroll.contentViewport.layout.height + 1f;
        }

        // The row jumped to stays, at the end of the list too, where the list would otherwise follow new logs.
        // 跳到的行留在原处；它在列表末尾时也一样，否则列表会继续追新。
        [Test]
        public void JumpToALog_KeepsItInView([Values(false, true)] bool scrolledUp, [Values(0, 1, 5)] int justArrived,
            [Values(0, 2, 5)] int fromEnd)
        {
            Open();
            for (int i = 0; i < 200; i++) AddBlur("log " + i);
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            if (scrolledUp)
            {
                scroll.scrollOffset = Vector2.zero;
                Layout();
            }
            for (int i = 0; i < justArrived; i++) AddBlur("log " + (200 + i));
            int target = 199 + justArrived - fromEnd;
            _window.RevealEntry("[Debugx][Sig: Blur] log " + target);
            Call("TryReveal"); // as on a click in the status bar. 与点击状态栏一样。
            Layout();
            Assert.AreEqual(target, Field<int>("_selectedIndex"));
            Assert.IsTrue(InView(target), "after the jump");
            for (int i = 0; i < 40; i++)
            {
                AddBlur("new");
                Refresh();
            }
            Assert.IsTrue(InView(target), "after new logs");

            scroll.scrollOffset = new Vector2(0f, scroll.verticalScroller.highValue);
            Layout();
            AddBlur("newest");
            Refresh();
            Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, "scrolling to the end follows new logs again");
        }

        // By a real key event: the scroll event waits until the key has been handled. 用真的按键事件：滚动事件要等按键处理完才来。
        [Test]
        public void F8_ToTheNewestLog_TakesTheNewLogsButtonAway()
        {
            Open();
            for (int i = 0; i < 200; i++) AddBlur("log " + i);
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            Button button = Root.Q<Button>("new-logs");
            void ScrollUpAndAdd(int errorAt)
            {
                scroll.scrollOffset = Vector2.zero;
                Layout();
                for (int i = 0; i < 20; i++) AddBlur("new", i == errorAt ? LogType.Error : LogType.Log);
                Refresh();
                Assert.AreEqual("↓ 20 new", button.text);
                Assert.IsTrue(Shown(button));
                Key(List, KeyCode.F8);
                Layout();
                Assert.IsTrue(InView(List.selectedIndex));
            }

            ScrollUpAndAdd(19);
            Assert.IsFalse(Shown(button), "the newest one is in view");
            AddBlur("next");
            Refresh();
            Assert.AreEqual("↓ 1 new", button.text);
            Assert.IsTrue(Shown(button), "and the list stays where it is");

            Store.Clear();
            for (int i = 0; i < 200; i++) AddBlur("log " + i);
            Refresh();
            scroll.scrollOffset = new Vector2(0f, scroll.verticalScroller.highValue);
            Layout();
            ScrollUpAndAdd(0);
            Assert.IsTrue(Shown(button), "the ones below are still to come");
        }

        // A full buffer holds the list still while scrolled up, so the list ends before the newest log.
        // 缓冲满了且往上翻着时列表停着不动，它的末尾不是最新的日志。
        [Test]
        public void F8_WithAFullBuffer_GoesToAnErrorNotListedYet()
        {
            Open();
            Store.Capacity = 200;
            for (int i = 0; i < 200; i++) AddBlur("log " + i, i == 199 ? LogType.Error : LogType.Log);
            Refresh();
            Field<ScrollView>("_listScroll").scrollOffset = Vector2.zero;
            Layout();
            for (int i = 0; i < 20; i++) AddBlur("new " + i, i == 19 ? LogType.Error : LogType.Log);
            Call("UpdateCounts"); // what the window does while it holds the list still. 窗口停住列表时做的就是这些。
            Call("UpdateNewLogs");
            Layout();
            Button button = Root.Q<Button>("new-logs");
            Assert.AreEqual("↓ 20 new", button.text);
            Key(List, KeyCode.F8, EventModifiers.Shift);
            Layout();
            Assert.AreEqual("new 19", Field<DebugxLogEntry>("_detailEntry").PlainText);
            Assert.IsTrue(InView(List.selectedIndex));
            Assert.IsFalse(Shown(button), "the newest one is in view");
        }

        [Test]
        public void FewerLinesPerRow_ThatEndTheListInView_FollowNewLogsAgain()
        {
            Open();
            for (int i = 0; i < 200; i++) AddBlur("log " + i);
            Refresh();
            Call("SetRowLines", 4);
            Layout();
            var scroll = Field<ScrollView>("_listScroll");
            scroll.scrollOffset = new Vector2(0f, scroll.verticalScroller.highValue - 60f);
            Layout();
            Assert.IsFalse(Field<bool>("_stickToBottom"));
            Call("SetRowLines", 1);
            Layout();
            AddBlur("new");
            Refresh();
            Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f);
        }

        // Unity drops the log callback when Play Mode ends; what is logged until the window subscribes again is only in its own store.
        // 退出 Play 时 Unity 停掉日志回调；窗口重新订阅之前打的日志只在它自己的存储里。
        [Test]
        public void LeavingPlayMode_PicksUpTheLogsFromTheGap_Once()
        {
            Open();
            string token = Guid.NewGuid().ToString("N");
            Store.Start();
            Debug.Log("before " + token);
            Call("OnPlayModeChanged", PlayModeStateChange.ExitingPlayMode);
            Debug.Log("live " + token);
            Store.Stop(); // stands in for the lost callback. 代替丢掉的回调。
            Debug.Log("gap " + token);
            Store.Start();
            Call("OnPlayModeChanged", PlayModeStateChange.EnteredEditMode);
            Debug.Log("after " + token);
            Store.Pump();
            Call("ScanNativeRows");
            Store.Pump();
            CollectionAssert.AreEquivalent(new[] { "before", "live", "gap", "after" }, Enumerable.Range(0, Store.Buffer.Count)
                .Select(i => Store.Buffer[i].PlainText).Where(t => t.EndsWith(token)).Select(t => t.Split(' ')[0]));
        }

        // Logs a full buffer has already dropped are still in Unity's own store. 满了的缓冲挤掉的日志，还在 Unity 自己的存储里。
        [Test]
        public void LeavingPlayMode_WithASmallBuffer_KeepsTheNewestLogs()
        {
            Open();
            Store.Capacity = 5;
            string token = Guid.NewGuid().ToString("N");
            Store.Start();
            Call("OnPlayModeChanged", PlayModeStateChange.ExitingPlayMode);
            for (int i = 0; i < 20; i++) Debug.Log(i + " " + token);
            Store.Stop();
            Debug.Log("gap " + token);
            Store.Start();
            Call("OnPlayModeChanged", PlayModeStateChange.EnteredEditMode);
            Store.Pump();
            CollectionAssert.AreEqual(new[] { "16", "17", "18", "19", "gap" }, Enumerable.Range(0, Store.Buffer.Count)
                .Select(i => Store.Buffer[i].PlainText.Split(' ')[0]));
        }

        [Test]
        public void RowLines_KeepTheSelectedRowInView_AndNewLogsAreCounted()
        {
            Open();
            for (int i = 0; i < 10; i++) AddBlur("log " + i);
            Refresh();
            var scroll = Field<ScrollView>("_listScroll");
            void ScrollTo(float y)
            {
                scroll.scrollOffset = new Vector2(0f, y);
                Layout();
            }
            float View() => scroll.contentViewport.layout.height;
            void SetLines(int lines)
            {
                Call("SetRowLines", lines);
                Layout();
            }
            void AssertInView(int row)
            {
                float top = row * List.fixedItemHeight - scroll.scrollOffset.y;
                Assert.GreaterOrEqual(top, -1f);
                Assert.LessOrEqual(top, View() - List.fixedItemHeight + 1f);
            }

            List.SetSelection(1);
            SetLines(5);
            Assert.Greater(scroll.verticalScroller.highValue, 0f, "they no longer fit");
            AssertInView(1);
            SetLines(1);
            for (int i = 10; i < 200; i++) AddBlur("log " + i);
            Refresh();

            ScrollTo(100 * 20);
            List.SetSelection(110);
            foreach (int lines in new[] { 3, 5, 1, 2, 1 })
            {
                SetLines(lines);
                AssertInView(110);
            }
            List.ClearSelection();
            ScrollTo(100 * 20);
            SetLines(3);
            Assert.AreEqual(100f, scroll.scrollOffset.y / List.fixedItemHeight, 0.1f, "without a selection the top row stays");
            SetLines(1);

            Button button = Root.Q<Button>("new-logs");
            Assert.IsFalse(Shown(button));
            AddBlur("new");
            AddBlur("new error", LogType.Error);
            AddBlur("new too");
            Field<LogFilterCriteria>("_criteria").ShowError = false;
            Call("OnCriteriaChanged");
            Layout();
            Assert.IsTrue(Shown(button));
            Assert.AreEqual("↓ 2 new", button.text, "only what the filters show");
            // Fewer lines make the list shorter: its old position is past the new end, for a moment.
            // 行数变少时列表变矮，旧位置会有一瞬间超出新的末尾。
            SetLines(5);
            ScrollTo(scroll.verticalScroller.highValue / 2f);
            SetLines(1);
            Assert.AreEqual("↓ 2 new", button.text);
            Assert.IsTrue(Shown(button), "still not seen");
            using (NavigationSubmitEvent press = NavigationSubmitEvent.GetPooled()) Send(button, press);
            Layout();
            Assert.IsFalse(Shown(button));
            Assert.AreEqual(scroll.verticalScroller.highValue, scroll.scrollOffset.y, 1f, "at the newest");
        }
    }
}

using System;
using System.Collections;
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

namespace DebugxLog.Tests
{
    // P4-4: the toolbar at every width, the filter notices and counts, the drop-down windows and the detail height.
    // P4-4：各种宽度下的工具栏、过滤提示与计数、下拉窗，以及详情高度。
    public class ConsoleToolbarTests : ConsoleWindowTestBase
    {
        private const BindingFlags Any =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        private DebugxConsoleWindow _window;

        [TearDown]
        public void TearDown() => Close(_window);

        // Opens (or reopens) the window, with capture stopped so only the test's entries are in it.
        // 打开（或重新打开）窗口，并停掉采集，使缓冲里只有测试放进去的条目。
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
            Call("ForceRefresh");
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
        private VisualElement Root => _window.rootVisualElement;
        private void Layout() => Root.panel.GetType().GetMethod("ValidateLayout", Any).Invoke(Root.panel, null);
        private static bool Shown(VisualElement el) => el.style.display != DisplayStyle.None;

        private void Add(int memberKey, LogType type = LogType.Log, NetTag tag = NetTag.None, string message = "m")
        {
            Store.Buffer.Add(new DebugxLogEntry(type, message, message, "", memberKey, null, null, null,
                tag, true, LogEntryCategory.Member, DateTime.Now, Store.Buffer.Version + 1));
        }

        // As a click or Enter does. 与点击或回车一样。
        private static void Press(VisualElement button)
        {
            Assert.IsNotNull(button);
            using (NavigationSubmitEvent evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }

        // ---------- Toolbar 工具栏 ----------

        [TestCase(false)]
        [TestCase(true)]
        public void Toolbar_AtEveryWidth_NothingOverlaps_AndEverythingIsReachable(bool chinese)
        {
            Open();
            SetLanguage(chinese);
            // The widest it gets: a network button and three-digit counts. 最宽的情况：有网络按钮，计数超过三位。
            for (int i = 0; i < 1001; i++) Add(1, LogType.Log, NetTag.Server);
            for (int i = 0; i < 1001; i++) Add(1, LogType.Warning);
            for (int i = 0; i < 1001; i++) Add(1, LogType.Error);
            Call("ForceRefresh");
            Assert.AreEqual("999+", Field<Label>("_errorCount").text);

            var items = Field<VisualElement[]>("_items");
            string[] names = { "Clear", "Collapse", "ErrorPause", "Search", "Members", "Net", "Counts", "View", "Gear" };
            var seenRows = new HashSet<string>();
            for (int width = 280; width <= 1200; width += 20)
            {
                Root.style.width = width;
                Call("ArrangeToolbar", (float)width);
                Layout();

                int[] rows = Field<int[]>("_itemRows");
                var placed = Enumerable.Range(0, items.Length).Where(i => rows[i] >= 0).ToList();
                float left = Field<VisualElement>("_toolbarArea").worldBound.xMin;
                foreach (int i in placed)
                {
                    Rect r = items[i].worldBound;
                    string where = $"{names[i]} at {width}: {r}";
                    Assert.IsTrue(Shown(items[i]), where);
                    Assert.Greater(r.width, 0f, where);
                    Assert.GreaterOrEqual(r.xMin, left - 0.5f, where);
                    Assert.LessOrEqual(r.xMax, left + width + 0.5f, where);
                    foreach (int other in placed.Where(o => o > i && rows[o] == rows[i]))
                        // 1 px: widths and positions are rounded to whole pixels separately. 宽度与位置分别按整像素舍入。
                        Assert.LessOrEqual(r.xMax, items[other].worldBound.xMin + 1f, $"{where} overlaps {names[other]}");
                }
                // Search, members, counts, clear and the gear never leave the toolbar. 这几个任何宽度都在工具栏上。
                foreach (string name in new[] { "Clear", "Search", "Members", "Counts", "Gear" })
                    Assert.GreaterOrEqual(rows[Array.IndexOf(names, name)], 0, $"{name} at {width}");
                // What left the toolbar is in the gear menu. 离开工具栏的都在齿轮里。
                var menu = (VisualElement)Call("BuildSettingsContent");
                Assert.AreEqual(rows[1] < 0, menu.Q("Collapse") != null, "Collapse at " + width);
                Assert.AreEqual(rows[2] < 0, menu.Q("ErrorPause") != null, "Error Pause at " + width);
                Assert.AreEqual(rows[5] < 0, menu.Q("net-choice") != null, "Net at " + width);
                Assert.AreEqual(rows[7] < 0, menu.Q("row-lines") != null, "View at " + width);
                // Each search option keeps its full width and the box stays usable. 搜索选项不被挤扁，搜索框仍能用。
                Assert.GreaterOrEqual(Field<VisualElement>("_searchField").worldBound.width, 39f, "search box at " + width);
                seenRows.Add(string.Join(",", rows));
            }
            Assert.IsTrue(seenRows.Contains("0,0,0,0,0,0,0,0,0"), "one row when wide");
            Assert.IsTrue(seenRows.Any(r => r.Contains("1")), "two rows when narrow");
            Assert.IsTrue(seenRows.Any(r => r.Contains("-1")), "some in the gear menu when narrowest");

            // The gear turns blue while a filter it took in is hiding logs, and back. 收进齿轮的过滤开着时齿轮变蓝，清掉后变回。
            Root.style.width = 280;
            Layout();
            Call("ArrangeToolbar", 280f);
            Image gear = Field<Image>("_gearIcon");
            Assert.IsNotNull(gear.image);
            Assert.AreEqual(Color.white, gear.tintColor);
            Call("CycleNetTag");
            Assert.AreNotEqual(Color.white, gear.tintColor);
            Assert.IsNotNull(gear.image);
            Call("ClearFilters");
            Assert.AreEqual(Color.white, gear.tintColor);
        }

        // Widths as the items are: clear, collapse, error pause, search, members, net, counts, view, gear.
        // 依次为各控件的宽度。
        [TestCase(700, "0,0,0,0,0,0,0,0,0")]
        [TestCase(699, "0,0,0,1,1,1,0,0,0")]
        [TestCase(389, "0,0,0,1,1,-1,0,-1,0")]
        [TestCase(329, "0,-1,-1,1,1,-1,0,-1,0")]
        public void Toolbar_GivesWayInOrder(int width, string expected)
        {
            Type layout = typeof(DebugxConsoleWindow).Assembly.GetType("DebugxLog.Console.Editor.ConsoleToolbarLayout", true);
            var widths = new float[] { 60, 60, 70, 180, 70, 60, 100, 60, 40 };
            var rows = (int[])layout.GetMethod("Arrange", Any).Invoke(null, new object[] { (float)width, widths, 120f });
            Assert.AreEqual(expected, string.Join(",", rows));
        }

        [Test]
        public void Toolbar_NetButton_OnlyOnceThereIsSomethingToFilter()
        {
            Open();
            Root.style.width = 1000;
            Layout();
            Add(1);
            Call("ForceRefresh");
            Call("ArrangeToolbar", 1000f);
            Assert.AreEqual(-1, Field<int[]>("_itemRows")[5]);
            Assert.IsNull(((VisualElement)Call("BuildSettingsContent")).Q("net-choice"), "nothing to filter by");

            Add(1, tag: NetTag.Client);
            Call("ForceRefresh");
            Assert.AreEqual(0, Field<int[]>("_itemRows")[5]);
            Store.Clear();
            Call("ForceRefresh");
            Assert.AreEqual(0, Field<int[]>("_itemRows")[5], "stays once seen");
        }

        // ---------- Counts and notices 计数与提示 ----------

        private string Count(string field) => Field<Label>(field).text;

        [Test]
        public void Counts_FollowTheFilters_NotTheLevelSwitches_AndTheNoticeSaysWhatIsHidden()
        {
            Open();
            Add(1);
            Add(1, LogType.Warning);
            Add(1, LogType.Error, message: "needle");
            Add(2);
            Add(2, LogType.Error);
            Add(2, LogType.Error);
            Call("ForceRefresh");
            VisualElement notice = Field<VisualElement>("_filterNotice");
            Assert.IsFalse(Shown(notice));

            Call("SetMemberVisible", 2, false);
            Field<LogFilterCriteria>("_criteria").ShowWarning = false;
            Call("OnCriteriaChanged");
            Assert.AreEqual("1/1/1", $"{Count("_logCount")}/{Count("_warnCount")}/{Count("_errorCount")}");
            Assert.AreEqual(2, Store.Rows.Count);
            Assert.IsTrue(Shown(notice));
            Assert.AreEqual("3 hidden by filters, 2 errors", notice.Q<Label>().text);
            Assert.IsTrue(Shown(notice.Q("members-chip")));
            Assert.IsFalse(Shown(notice.Q("net-chip")));
            Assert.IsFalse(Shown(notice.Q("debugx-chip")));
            Assert.AreNotEqual(StyleKeyword.Null, Field<VisualElement>("_memberButton").style.color.keyword, "members is blue");

            Store.CollapseMode = LogCollapser.Mode.ByMemberAndMessage;
            Call("ForceRefresh");
            Assert.AreEqual("1", Count("_logCount"), "collapsing doesn't change the counts");

            Field<LogFilterCriteria>("_criteria").Search.Text = "needle";
            Call("OnCriteriaChanged");
            Assert.AreEqual("0/0/1", $"{Count("_logCount")}/{Count("_warnCount")}/{Count("_errorCount")}");

            // A held list: the counts follow, the rows stay. 停住的列表：计数照常变，行不动。
            int rows = Store.Rows.Count;
            Add(1, LogType.Error, message: "needle");
            Add(2, LogType.Error, message: "needle");
            Store.Recount();
            Call("UpdateCounts");
            Assert.AreEqual("2", Count("_errorCount"));
            Assert.AreEqual("4 hidden by filters, 3 errors", notice.Q<Label>().text);
            Assert.AreEqual(rows, Store.Rows.Count);

            Call("ClearFilters");
            Assert.IsFalse(Shown(notice));
            Assert.AreEqual("3", Count("_errorCount"), "needle is still searched for");
            Assert.IsFalse(Field<LogFilterCriteria>("_criteria").ShowWarning, "levels stay");
            Assert.AreEqual(StyleKeyword.Null, Field<VisualElement>("_memberButton").style.color.keyword);
        }

        [TestCase(false, false, false, "a", null)]
        [TestCase(true, true, true, null, null)]
        [TestCase(true, false, true, null, "Some logs are not being printed: Print logs is off.")]
        [TestCase(true, true, false, "Blur", "Some logs are not being printed: Print member logs is off, only Blur prints.")]
        public void PrintOffNotice_NamesWhatIsOff(bool playing, bool logs, bool members, string only, string expected)
        {
            Open();
            Assert.AreEqual(expected, Call("PrintOffText", playing, logs, members, only));
        }

        // ---------- Member filter 成员过滤 ----------

        [Test]
        public void HiddenMembers_SurviveReopening_AndNewMembersShow()
        {
            Open();
            Call("SetMemberVisible", 1, false);
            Open();
            CollectionAssert.AreEquivalent(new[] { 1 }, Field<LogFilterCriteria>("_criteria").HiddenMemberKeys);
            Add(1);
            Add(2);
            Add(12345); // a member added since. 之后新增的成员。
            Call("ForceRefresh");
            CollectionAssert.AreEquivalent(new[] { 2, 12345 }, Store.Rows.Select(r => r.Entry.MemberKey));

            Call("ShowOnlyMember", 2);
            CollectionAssert.AreEquivalent(new[] { 2 }, Store.Rows.Select(r => r.Entry.MemberKey));
            Call("HideAllMembers");
            Assert.IsEmpty(Store.Rows);
            Call("ShowAllMembers");
            Assert.AreEqual(3, Store.Rows.Count);

            Open();
            Assert.IsNull(Field<LogFilterCriteria>("_criteria").HiddenMemberKeys, "nothing hidden is kept as nothing");
        }

        [Test]
        public void MemberWindow_CheckBoxes_HideAndShow()
        {
            Open();
            var content = (VisualElement)Call("BuildMembersContent");
            Root.Add(content); // change events need a panel. 变化事件需要挂在面板上。
            Toggle box = content.Q("member-1").Q<Toggle>("visible");
            box.value = false;
            CollectionAssert.AreEquivalent(new[] { 1 }, Field<LogFilterCriteria>("_criteria").HiddenMemberKeys);
            Press(content.Q<Button>("members-none"));
            Assert.IsTrue(content.Query<Toggle>("visible").ToList().All(t => !t.value));
            Press(content.Q<Button>("members-all"));
            Assert.IsTrue(content.Query<Toggle>("visible").ToList().All(t => t.value));
            content.Q<Toggle>("debugx-only").value = true;
            Assert.IsTrue(Field<LogFilterCriteria>("_criteria").OnlyDebugx);
        }

        // Hiding them all hides Admin and Unregistered too, which had no row: they need one then.
        // 全部藏起时，原来没有列出的 Admin 与未登记也被藏起，这时要给它们补上一行。
        [UnityTest]
        public IEnumerator MemberWindow_None_ListsWhatItHidUnseen()
        {
            Open();
            // Loading them later would rebuild the open popup too, and hide a missing row. 晚一点才加载也会重建开着的弹窗，会掩盖少了一行。
            Assert.IsNotNull(DebugxProjectSettings.Instance);
            var popup = (ConsolePopup)Activator.CreateInstance(typeof(ConsolePopup), Any, null,
                new object[] { 320f, (Func<VisualElement>)(() => (VisualElement)Call("BuildMembersContent")) }, null);
            var host = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                host.Show();
                typeof(PopupWindowContent).GetProperty("editorWindow", Any).SetValue(popup, host);
                typeof(DebugxConsoleWindow).GetField("_popup", Any).SetValue(_window, popup);
                popup.OnOpen();
                string unregistered = "member-" + DebugxRawLog.UnregisteredKey;
                VisualElement root = host.rootVisualElement;
                Assert.IsNull(root.Q(unregistered));

                Press(root.Q<Button>("members-none"));
                for (double end = EditorApplication.timeSinceStartup + 5; root.Q(unregistered) == null && EditorApplication.timeSinceStartup < end;)
                    yield return null; // rebuilt a moment later. 稍后才重建。
                Assert.IsNotNull(root.Q(unregistered), "hidden, so it can be shown again");
                foreach (Toggle box in root.Query<Toggle>("visible").ToList()) box.value = true;
                Assert.IsNull(Field<LogFilterCriteria>("_criteria").HiddenMemberKeys, "every box ticked: nothing is hidden");
            }
            finally
            {
                typeof(DebugxConsoleWindow).GetField("_popup", Any).SetValue(_window, null);
                Close(host);
            }
        }

        // The controls are put into rows again when the counts get wider. 计数变宽时各控件会重新排进行里。
        [Test]
        public void SearchBox_KeepsTheFocus_WhenItMovesToAnotherRow()
        {
            Open();
            var search = Field<UnityEditor.UIElements.ToolbarSearchField>("_searchField");
            Root.style.width = 1200;
            Layout();
            Call("ArrangeToolbar", 1200f);
            VisualElement wide = search.parent.parent; // of the box with its options. 搜索框与选项合起来的上一层。
            search.Focus();
            var focused = Root.panel.focusController.focusedElement;
            Assert.IsNotNull(focused);
            Call("ArrangeToolbar", 400f);
            Assert.AreNotSame(wide, search.parent.parent, "moved to the second row");
            Assert.AreSame(focused, Root.panel.focusController.focusedElement);
        }

        // ---------- Capacity 容量 ----------

        [Test]
        public void ShrinkingTheCapacity_AsksFirst()
        {
            Open();
            for (int i = 0; i < 5; i++) Add(1);
            var content = (VisualElement)Call("BuildSettingsContent");
            Root.Add(content);
            IntegerField field = content.Q<IntegerField>("logs-to-keep");
            VisualElement warning = content.Q("shrink-warning");
            int before = Store.Capacity;

            field.value = 2;
            Assert.IsTrue(Shown(warning));
            StringAssert.Contains("3", warning.Q<Label>().text);
            Press(content.Q<Button>("shrink-cancel"));
            Assert.IsFalse(Shown(warning));
            Assert.AreEqual(before, Store.Capacity);
            Assert.AreEqual(5, Store.Buffer.Count, "nothing is lost");
            Assert.AreEqual(before, field.value);

            field.value = 100; // nothing to lose. 不会丢。
            Assert.IsFalse(Shown(warning));
            Assert.AreEqual(100, Store.Capacity);

            field.value = 2;
            Press(content.Q<Button>("shrink"));
            Assert.AreEqual(2, Store.Capacity);
            Assert.AreEqual(2, Store.Buffer.Count);
        }

        // ---------- Detail height 详情高度 ----------

        [Test]
        public void DetailHeight_ComesBack_AfterTheWindowWasShort()
        {
            string prefix = (string)typeof(DebugxConsoleWindow).GetField("PrefPrefix", Any).GetValue(null);
            EditorPrefs.SetFloat(prefix + "DetailHeight", 200f);
            Open();
            Root.style.width = 796; // the toolbar on one row, whatever size the window opened at. 不管窗口打开时多大，工具栏都排成一行。
            VisualElement pane = Root.Q("detail-pane");
            float Height(int window)
            {
                Root.style.height = window;
                Layout();
                return pane.layout.height;
            }

            Assert.AreEqual(200f, Height(498), 1f);
            Assert.Less(Height(250), 199f, "squeezed while there is no room");
            Assert.GreaterOrEqual(Root.Q("body").Q<ListView>().parent.layout.height,
                Math.Min(DebugxConsoleStyle.ListMinHeight, Root.Q("body").layout.height) - 1f, "the list keeps its rows");
            Assert.AreEqual(200f, Height(498), 1f);

            Call("SavePrefs");
            Assert.AreEqual(200f, EditorPrefs.GetFloat(prefix + "DetailHeight"), "a squeeze is not saved");

            // Dragging the divider up by 40. 把分隔线向上拖 40。
            VisualElement grip = Root.Q("detail-grip");
            Vector2 at = grip.worldBound.center;
            using (PointerDownEvent evt = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = at }))
                Send(grip, evt);
            var up = new Vector2(at.x, at.y - 40f);
            using (PointerMoveEvent evt = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseDrag, mousePosition = up }))
                Send(grip, evt);
            using (PointerUpEvent evt = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = up }))
                Send(grip, evt);
            Assert.AreEqual(240f, Height(498), 1f);
            Assert.AreEqual(240f, EditorPrefs.GetFloat(prefix + "DetailHeight"), 1f);
        }

        private static void Send(VisualElement target, EventBase evt)
        {
            evt.target = target;
            target.SendEvent(evt);
        }
    }
}

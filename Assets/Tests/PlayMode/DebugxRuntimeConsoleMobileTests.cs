using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebugxLog.Console;
using DebugxLog.Console.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace DebugxLog.Tests
{
    // P3-1: the in-game Console on a phone. Each test builds its own console on a copy of the shipped PanelSettings that
    // draws into a texture of the wanted size (1 panel unit = 1 pixel), with its own prefs keys, so neither the project's
    // asset nor the user's toolbar settings are touched.
    // P3-1：手机上的游戏内 Console。每个测试自建一个 Console：用随包 PanelSettings 的副本、画到指定尺寸的贴图上（1 面板单位 = 1 像素），
    // 偏好用自己的键前缀，工程里的资源和用户的工具栏设置都不会被碰到。
    public class DebugxRuntimeConsoleMobileTests
    {
        private const BindingFlags StaticFlags = BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags InstanceFlags = BindingFlags.NonPublic | BindingFlags.Instance;
        private const string TestPrefix = "Debugx.Tests.RuntimeConsole.";
        private const float RowHeight = 22f;

        private static readonly string[] PrefKeys =
        {
            "ShowLog", "ShowWarning", "ShowError", "OnlyDebugx", "SearchRegex", "SearchMatchCase", "SearchStack",
            "ShowTimestamp", "Maximized", "NetTagMode", "Collapse",
        };

        private object _prefix, _early;
        private PanelSettings _settings;
        private readonly List<Object> _made = new List<Object>();
        private GameObject _go;
        private DebugxRuntimeConsole _console;

        private static FieldInfo Field(string name, BindingFlags flags = InstanceFlags)
        {
            FieldInfo f = typeof(DebugxRuntimeConsole).GetField(name, flags);
            Assert.IsNotNull(f, $"DebugxRuntimeConsole.{name} not found; update this test after renaming it.");
            return f;
        }

        private T Get<T>(string name) => (T)Field(name).GetValue(_console);

        private object Call(string name, params object[] args)
        {
            MethodInfo m = typeof(DebugxRuntimeConsole).GetMethod(name, InstanceFlags);
            Assert.IsNotNull(m, $"DebugxRuntimeConsole.{name} not found; update this test after renaming it.");
            return m.Invoke(_console, args);
        }

        private static void DeletePrefs()
        {
            foreach (string key in PrefKeys) DebugxStaticData.PlayerPrefsDeleteKey(TestPrefix + key);
        }

        [SetUp]
        public void SetUp()
        {
            _prefix = Field("PrefPrefix", StaticFlags).GetValue(null);
            _early = Field("_earlyStore", StaticFlags).GetValue(null);
            Field("PrefPrefix", StaticFlags).SetValue(null, TestPrefix);
            Field("_earlyStore", StaticFlags).SetValue(null, null);
            DeletePrefs();

            PanelSettings shipped = Resources.Load<PanelSettings>("Debugx/Console");
            Assert.IsNotNull(shipped);
            _settings = Object.Instantiate(shipped);
            _settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Debugx/DebugxRuntimeTheme");
            _settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _settings.scale = 1f;
            _made.Add(_settings);
        }

        [TearDown]
        public void TearDown()
        {
            DestroyConsole();
            foreach (Object o in _made) Object.DestroyImmediate(o);
            _made.Clear();
            DeletePrefs();
            Field("PrefPrefix", StaticFlags).SetValue(null, _prefix);
            Field("_earlyStore", StaticFlags).SetValue(null, _early);
            LogAssert.ignoreFailingMessages = false;
        }

        private void SetSize(int width, int height)
        {
            var texture = new RenderTexture(width, height, 0);
            _made.Add(texture);
            _settings.targetTexture = texture;
        }

        // The way Bootstrap does it. 与 Bootstrap 的做法相同。
        private void CreateConsole(int width, int height)
        {
            SetSize(width, height);
            _go = new GameObject("MobileConsoleProbe");
            _go.SetActive(false);
            var document = _go.AddComponent<UIDocument>();
            document.panelSettings = _settings;
            _console = _go.AddComponent<DebugxRuntimeConsole>();
            Field("_document").SetValue(_console, document);
            _go.SetActive(true);
        }

        private void DestroyConsole()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        // Layout, geometry callbacks and the list's own scheduling each take a frame or so. 布局、几何回调与列表自身的调度各要一两帧。
        private static IEnumerator WaitForLayout()
        {
            for (int i = 0; i < 5; i++) yield return null;
        }

        private static IEnumerator Settle()
        {
            yield return WaitForLayout();
            yield return new WaitForSecondsRealtime(0.12f); // past the list's refresh interval, 0.1. 超过列表的刷新间隔 0.1 秒。
            yield return WaitForLayout();
        }

        private IEnumerator Open(int width, int height, bool maximized, int logs = 0)
        {
            CreateConsole(width, height);
            for (int i = 0; i < logs; i++) Debug.Log("mobile-row " + i);
            yield return Settle();
            if (Get<bool>("_maximized") != maximized) Call("ToggleMaximized");
            Call("SetPanelVisible", true);
            yield return Settle();
        }

        private VisualElement Root => _go.GetComponent<UIDocument>().rootVisualElement;
        private VisualElement Panel => Get<VisualElement>("_panelRoot");
        private ListView List => Get<ListView>("_listView");

        private static bool IsShown(VisualElement element)
        {
            for (VisualElement e = element; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private int ListRows() =>
            Mathf.FloorToInt(List.Q<ScrollView>().contentViewport.layout.height / RowHeight);

        private VisualElement Toolbar => Get<VisualElement>("_countGroup").parent;
        private VisualElement SearchRow => Get<TextField>("_searchField").parent;

        // The things a finger can press in the toolbar, the search row and the corner. 工具栏、搜索行与右上角里能点的东西。
        private List<VisualElement> Controls()
        {
            var controls = new List<VisualElement>();
            foreach (VisualElement child in Toolbar.Children())
            {
                if (child == Get<VisualElement>("_countGroup")) controls.AddRange(child.Children());
                else controls.Add(child);
            }
            controls.AddRange(SearchRow.Children());
            controls.AddRange(Get<VisualElement>("_maximizeIconBack").parent.parent.parent.Children());
            return controls.Where(IsShown).ToList();
        }

        private void AssertControlsFit(string where)
        {
            Rect panel = Panel.worldBound;
            List<VisualElement> controls = Controls();
            foreach (VisualElement a in controls)
            {
                Rect r = a.worldBound;
                string name = Describe(a);
                Assert.IsTrue(r.xMin >= panel.xMin - 0.5f && r.xMax <= panel.xMax + 0.5f && r.yMax <= panel.yMax + 0.5f,
                    $"{where}: {name} {r} sticks out of the panel {panel}");
                Assert.IsTrue(r.width >= 10f && r.height >= 12f, $"{where}: {name} is squashed to {r}");
                foreach (VisualElement b in controls)
                {
                    Rect o = b.worldBound;
                    float x = Mathf.Min(r.xMax, o.xMax) - Mathf.Max(r.xMin, o.xMin);
                    float y = Mathf.Min(r.yMax, o.yMax) - Mathf.Max(r.yMin, o.yMin);
                    Assert.IsFalse(a != b && x > 0.5f && y > 0.5f, $"{where}: {name} {r} overlaps {Describe(b)} {o}");
                }
            }
        }

        private static string Describe(VisualElement e) =>
            (e as Button)?.text ?? e.Q<Label>()?.text ?? (e as Label)?.text ?? e.GetType().Name;

        // Rows of controls in the toolbar and the search row. 工具栏与搜索行里控件占了几行。
        private int ControlRows()
        {
            var centres = Controls().Where(e => e.worldBound.yMin >= Toolbar.worldBound.yMin && e.parent != null
                                                && (e.parent == Toolbar || e.parent == SearchRow || e.parent.parent == Toolbar))
                .Select(e => e.worldBound.center.y).OrderBy(y => y).ToList();
            int rows = 0;
            float last = float.MinValue;
            foreach (float y in centres)
            {
                if (y - last > 8f) rows++;
                last = y;
            }
            return rows;
        }

        private bool ExtrasShown => Get<List<VisualElement>>("_extras").All(IsShown);
        private bool ExtrasHidden => Get<List<VisualElement>>("_extras").All(e => !IsShown(e));

        private void Report(string name) => TestContext.Out.WriteLine(
            $"{name}: control rows {ControlRows()}, toolbar {Toolbar.layout.height} + search {SearchRow.layout.height}, " +
            $"list {List.Q<ScrollView>().contentViewport.layout.height} = {ListRows()} rows, detail " +
            (IsShown(Get<VisualElement>("_detailPane")) ? Get<VisualElement>("_detailPane").layout.height : 0));

        [UnityTest]
        public IEnumerator Maximized_FollowsThePlatform_UntilTheUserChooses()
        {
            CreateConsole(1200, 800);
            yield return Settle();
            Call("SetPanelVisible", true);
            yield return Settle();

            bool mobile = UnityEngine.Device.Application.isMobilePlatform;
            Assert.AreEqual(mobile, Get<bool>("_maximized"));
            if (mobile) Call("ToggleMaximized");
            yield return Settle();
            Assert.AreEqual(792f, Panel.layout.width, 1f);
            Assert.AreEqual(528f, Panel.layout.height, 1f);

            Call("ToggleMaximized");
            yield return Settle();
            Assert.AreEqual(1200f, Panel.layout.width, 1f);
            Assert.AreEqual(800f, Panel.layout.height, 1f);

            DestroyConsole();
            CreateConsole(1200, 800);
            yield return Settle();
            Assert.IsTrue(Get<bool>("_maximized"), "the choice must be kept");
        }

        [UnityTest]
        public IEnumerator SafeArea_HoldsTheButtonAndThePanel_AndFollowsChanges()
        {
            var screen = new Vector2(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height);
            Assume.That(UnityEngine.Device.Screen.safeArea, Is.EqualTo(new Rect(0, 0, screen.x, screen.y)));

            yield return Open(400, 800, maximized: true);

            // Screen.safeArea's origin is at the bottom left: 5% off the bottom, 10% off the top.
            // Screen.safeArea 原点在左下：下边去掉 5%，上边 10%。
            Call("ApplySafeArea", new Rect(0, screen.y * 0.05f, screen.x, screen.y * 0.85f), screen);
            yield return Settle();
            Assert.AreEqual(80f, Panel.worldBound.yMin, 1f);
            Assert.AreEqual(760f, Panel.worldBound.yMax, 1f);
            Call("SetPanelVisible", false);
            yield return Settle();
            Assert.AreEqual(88f, Get<VisualElement>("_openButton").worldBound.yMin, 3f); // 8 and the theme's margin. 8 加主题的外边距。

            Call("SetPanelVisible", true);
            Call("ApplySafeArea", new Rect(screen.x * 0.1f, 0, screen.x * 0.8f, screen.y), screen);
            yield return Settle();
            Assert.AreEqual(40f, Panel.worldBound.xMin, 1f);
            Assert.AreEqual(360f, Panel.worldBound.xMax, 1f);
            Assert.AreEqual(0f, Panel.worldBound.yMin, 1f);

            // The frame-by-frame check puts the screen's own safe area back once it sees a difference.
            // 每帧的比较发现不一致后，换回屏幕自己的安全区。
            Field("_safeArea").SetValue(_console, default(Rect));
            yield return Settle();
            Assert.AreEqual(0f, Panel.worldBound.xMin, 1f);
            Assert.AreEqual(400f, Panel.worldBound.xMax, 1f);
        }

        [UnityTest]
        public IEnumerator Portrait_FoldsTheToolbarIntoMore()
        {
            yield return Open(247, 549, maximized: true, logs: 40);
            Report("portrait");

            Assert.IsTrue(IsShown(Get<Button>("_moreButton")));
            Assert.IsTrue(ExtrasHidden);
            Assert.LessOrEqual(ControlRows(), 3);
            Assert.GreaterOrEqual(ListRows(), 12);
            Assert.IsFalse(IsShown(Get<VisualElement>("_detailPane")));
            AssertControlsFit("portrait");

            // Full counts must not push anything out. 计数顶满也不能挤出去。
            foreach (string count in new[] { "_logCount", "_warnCount", "_errorCount" }) Get<Label>(count).text = "999+";
            yield return Settle();
            Assert.LessOrEqual(ControlRows(), 3);
            AssertControlsFit("portrait, full counts");

            List.SetSelection(List.itemsSource.Count - 1);
            yield return Settle();
            Report("portrait, selected");
            Assert.IsTrue(IsShown(Get<VisualElement>("_detailPane")));
            AssertControlsFit("portrait, selected");
            Call("ClearListSelection");

            Call("ToggleMore");
            yield return Settle();
            Report("portrait, More");
            Assert.IsTrue(ExtrasShown);
            AssertControlsFit("portrait, More");

            foreach (string popup in new[] { "Member", "Source" })
            {
                Call($"Set{popup}Popup", true);
                yield return Settle();
                Rect r = Get<VisualElement>($"_{popup.ToLowerInvariant()}Popup").worldBound, panel = Panel.worldBound;
                Assert.IsTrue(r.xMin >= panel.xMin && r.xMax <= panel.xMax + 0.5f && r.yMax <= panel.yMax + 0.5f,
                    $"the {popup} popup {r} must fit the panel {panel}");
                Assert.GreaterOrEqual(r.height, 60f);
            }

            Call("ToggleMore");
            yield return Settle();
            Assert.IsTrue(ExtrasHidden);
            Assert.AreEqual(DisplayStyle.None, Get<VisualElement>("_sourcePopup").resolvedStyle.display, "its button is gone");
        }

        // P3-R: folded into "More", a filter that hides logs would look like lost logs. P3-R：收进 “More” 的过滤藏了日志时，看上去像丢了日志。
        [UnityTest]
        public IEnumerator Narrow_MoreButton_ShowsThatAFilterItHoldsIsOn()
        {
            yield return Open(247, 549, maximized: true, logs: 3);
            VisualElement more = Get<Button>("_moreButton");
            Color off = more.resolvedStyle.backgroundColor;
            var criteria = Get<LogFilterCriteria>("_criteria");

            foreach (var (name, on, reset) in new (string, System.Action, System.Action)[]
            {
                ("Debugx Only", () => criteria.OnlyDebugx = true, () => criteria.OnlyDebugx = false),
                ("Net", () => criteria.NetTagMode = NetTagFilterMode.Server, () => criteria.NetTagMode = NetTagFilterMode.All),
                ("Members", () => Call("OnMemberToggle", -1, false), () => Call("OnMemberToggle", -1, true)),
            })
            {
                on();
                Call("OnCriteriaChanged");
                yield return WaitForLayout();
                Assert.AreNotEqual(off, more.resolvedStyle.backgroundColor, name);
                reset();
                Call("OnCriteriaChanged");
                yield return WaitForLayout();
                Assert.AreEqual(off, more.resolvedStyle.backgroundColor, name + " off again");
            }

            // Kept from the last session, too. 上次会话留下的过滤也一样。
            criteria.OnlyDebugx = true;
            DestroyConsole();
            yield return Open(247, 549, maximized: true);
            Assert.AreNotEqual(off, Get<Button>("_moreButton").resolvedStyle.backgroundColor, "a filter kept from the last session");
        }

        // P3-R: on a phone's restored panel the popup reaches the corner. P3-R：手机上还原后的面板里，弹层会伸到右上角。
        [UnityTest]
        public IEnumerator TinyPanel_PopupCloseButton_IsNotUnderThePanelsOwn()
        {
            yield return Open(549, 247, maximized: false);
            Call("ToggleMore");
            foreach (string popup in new[] { "Member", "Source" })
            {
                Call($"Set{popup}Popup", true);
                yield return Settle();
                VisualElement root = Get<VisualElement>($"_{popup.ToLowerInvariant()}Popup");
                VisualElement close = root.Query<Button>().Where(b => b.text == "X").First();
                VisualElement hit = root.panel.Pick(close.worldBound.center);
                Assert.IsTrue(hit == close || close.Contains(hit), $"{popup}: {Describe(hit)} is on top of the popup's close button");
            }
        }

        // P3-R: a filter that leaves more than a screenful, but less than the scroll position, puts the list at its end.
        // P3-R：过滤后剩下的仍超过一屏、但比滚动位置短时，列表就到了末尾。
        [UnityTest]
        public IEnumerator ScrolledUpList_ThatAFilterShortens_FollowsNewLogsAgain()
        {
            yield return Open(549, 600, maximized: true);
            for (int i = 0; i < 200; i++) Debug.Log(i % 4 == 0 ? "mobile-keep" : "mobile-drop");
            yield return Settle();
            ScrollView scroll = List.Q<ScrollView>();
            scroll.verticalScroller.value = scroll.verticalScroller.highValue * 0.8f;
            yield return Settle();
            Assert.IsFalse(Get<bool>("_stickToBottom"));

            Get<LogFilterCriteria>("_criteria").Search.Text = "mobile-keep";
            Call("OnCriteriaChanged");
            yield return Settle();
            Assert.Greater(scroll.verticalScroller.highValue, 100f, "still more than a screenful");
            Debug.Log("mobile-keep last");
            yield return Settle();
            Assert.AreEqual("mobile-keep last", ((CollapsedRow)List.itemsSource[List.itemsSource.Count - 1]).Entry.PlainText);
            Assert.IsFalse(IsShown(Root.Q<Button>("debugx-new-below")));
        }

        // P3-R: only the component is disabled, so the UIDocument keeps its root. P3-R：只停用组件，UIDocument 的根元素还在。
        [UnityTest]
        public IEnumerator DisabledComponent_TakesItsPanelAway_AndEnablingShowsOne()
        {
            yield return Open(549, 600, maximized: true);
            _console.enabled = false;
            Assert.AreEqual(0, Root.Query<ListView>().ToList().Count, "no panel while disabled");
            _console.enabled = true;
            yield return Settle();
            Assert.AreEqual(1, Root.Query<ListView>().ToList().Count);
            Assert.IsTrue(IsShown(List));
        }

        // P3-R: the default theme marks a selected row in light gray, under light text. P3-R：默认主题用浅灰标出选中行，而文字也是浅色。
        [UnityTest]
        public IEnumerator SelectedRow_KeepsItsTextReadable()
        {
            yield return Open(549, 600, maximized: true, logs: 5);
            List.SetSelection(1);
            foreach (bool focused in new[] { false, true })
            {
                if (focused) List.Focus();
                yield return WaitForLayout();
                VisualElement item = List.Query(className: "unity-collection-view__item--selected").First();
                Color back = item.resolvedStyle.backgroundColor, text = item.Q<Label>("msg").resolvedStyle.color;
                Assert.AreEqual(1f, back.a, 0.01f, "the row is marked");
                Assert.Greater(text.grayscale - back.grayscale, 0.4f, focused ? "with the focus" : "without the focus");
            }
        }

        // P3-6: the minimum level button of each member, on the narrowest panel. P3-6：最窄的面板上，每个成员的最低级别按钮。
        [UnityTest]
        public IEnumerator Portrait_SettingsPopup_FitsNameAndLevel_AndPressingChangesTheLevel()
        {
            const int longKey = 987662;
            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            DebugxMemberInfo[] members = settings.members;
            settings.members = new[] { new DebugxMemberInfo(-1, "Normal"), new DebugxMemberInfo(longKey, "A member with a very long name indeed") };
            Debugx.OnAwake();
            try
            {
                yield return Open(247, 549, maximized: true);
                Call("ToggleMore");
                Call("SetSourcePopup", true);
                yield return Settle();

                VisualElement view = Get<VisualElement>("_sourcePopup").Q<ScrollView>().contentViewport;
                foreach (int key in new[] { -1, longKey })
                {
                    var button = view.Q<Button>("min-level-" + key);
                    Rect name = button.parent[1].worldBound, level = button.worldBound;
                    Assert.LessOrEqual(level.xMax, view.worldBound.xMax + 0.5f, "the button must fit the popup");
                    Assert.LessOrEqual(name.xMax, level.xMin + 0.5f, "the name must not run under the button");
                    Assert.GreaterOrEqual(name.width, 100f, "enough of the name must stay");
                    Vector2 widest = button.MeasureTextSize("Warn+", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    Assert.LessOrEqual(widest.x, button.contentRect.width + 0.5f, "the level must not be cut off");
                }

                var longButton = view.Q<Button>("min-level-" + longKey);
                foreach (var expected in new[] { (DebugxLogLevel.Warning, "Warn+"), (DebugxLogLevel.Error, "Error"), (DebugxLogLevel.Log, "Log+") })
                {
                    using (var submit = NavigationSubmitEvent.GetPooled())
                    {
                        submit.target = longButton;
                        longButton.SendEvent(submit);
                    }
                    Assert.AreEqual(expected, (Debugx.MemberMinLevel(longKey), longButton.text));
                }
                Assert.AreEqual(DebugxLogLevel.Log, Debugx.MemberMinLevel(-1));
            }
            finally
            {
                settings.members = members;
                Debugx.OnAwake();
            }
        }

        [UnityTest]
        public IEnumerator Landscape_ShowsTheDetailOnlyForASelection()
        {
            yield return Open(549, 247, maximized: true, logs: 40);
            Report("landscape");
            VisualElement detail = Get<VisualElement>("_detailPane");

            Assert.LessOrEqual(ControlRows(), 2);
            Assert.GreaterOrEqual(ListRows(), 6);
            Assert.IsFalse(IsShown(detail));
            AssertControlsFit("landscape");

            // The bottom row in view, which the detail pane would cover. 视图最下面那行，详情出现后会盖住它。
            int index = List.itemsSource.Count - 1;
            List.ScrollToItem(0);
            yield return Settle();
            index = ListRows() - 1;
            List.SetSelection(index);
            yield return Settle();
            Report("landscape, selected");

            Assert.IsTrue(IsShown(detail));
            Assert.GreaterOrEqual(ListRows(), 3);
            // Three lines of text: the message, the first stack frame and room for one more.
            // 三行文字：消息、第一帧堆栈，下面还放得下一行。
            Assert.LessOrEqual(detail.Query<Label>().ToList()[1].worldBound.yMax + 18f, detail.worldBound.yMax);
            Rect view = List.Q<ScrollView>().contentViewport.worldBound;
            float rowBottom = view.yMin + (index + 1) * RowHeight
                              - List.Q<ScrollView>().scrollOffset.y;
            Assert.LessOrEqual(rowBottom, view.yMax + 1f, "the selected row must stay in view");

            Call("ClearListSelection"); // what the detail's close button does. 详情关闭按钮做的事。
            yield return Settle();
            Assert.IsFalse(IsShown(detail));
        }

        [UnityTest]
        public IEnumerator Desktop_LooksAsBefore_AndButtonsFitAtAnyWidth()
        {
            yield return Open(1200, 800, maximized: false, logs: 40);
            Report("desktop");

            Assert.IsFalse(IsShown(Get<Button>("_moreButton")));
            Assert.IsTrue(ExtrasShown);
            Assert.IsTrue(IsShown(Get<VisualElement>("_detailPane")), "a tall panel always has its detail pane");
            Assert.AreEqual(3, ControlRows(), "two toolbar rows, as before, and the search row");
            Assert.AreEqual(Toolbar.Children().First().worldBound.center.y, Get<Button>("_netButton").worldBound.center.y, 4f,
                "everything up to Net stays on the first row");
            Assert.AreSame(Get<VisualElement>("_countGroup"), Toolbar.Children().Last(), "the counts stay last");
            AssertControlsFit("desktop");

            // With full counts the wide toolbar is at its widest. 计数顶满时宽工具栏最宽。
            foreach (string count in new[] { "_logCount", "_warnCount", "_errorCount" }) Get<Label>(count).text = "999+";
            foreach (int width in new[] { 247, 300, 363, 419, 420, 480, 549, 639, 640, 745, 800, 900 })
            {
                SetSize(width, 600);
                if (!Get<bool>("_maximized")) Call("ToggleMaximized");
                yield return WaitForLayout();
                Assert.AreEqual(width, Panel.layout.width, 1f);
                AssertControlsFit(width + " wide");
                if (width >= 640) Assert.LessOrEqual(ControlRows(), 3, width + " wide: the full toolbar takes two rows at most");
                else
                {
                    Call("ToggleMore");
                    yield return WaitForLayout();
                    AssertControlsFit(width + " wide, More");
                    Call("ToggleMore");
                }
            }

            // Restored on a phone: two thirds of 247 x 549 and of 549 x 247. 手机上还原：247 × 549 与 549 × 247 的 66%。
            Call("ToggleMaximized");
            foreach (var size in new[] { new Vector2Int(247, 549), new Vector2Int(549, 247) })
            {
                SetSize(size.x, size.y);
                yield return WaitForLayout();
                Assert.AreEqual(size.x * 0.66f, Panel.layout.width, 1f);
                AssertControlsFit("restored " + size);
            }
        }

        [UnityTest]
        public IEnumerator OpenButton_CountsErrorsWhileThePanelIsClosed()
        {
            LogAssert.ignoreFailingMessages = true;
            // A startup error: captured before the console and its panel exist. 启动阶段的错误：此时 Console 和面板都还没有。
            var early = new DebugxLogStore(64);
            early.Start();
            Field("_earlyStore", StaticFlags).SetValue(null, early);
            Debug.LogError("mobile-early-error");

            CreateConsole(247, 549);
            Debug.LogAssertion("mobile-assert");
            Debug.LogException(new System.Exception("mobile-exception"));
            Debug.LogWarning("mobile-warning");
            yield return Settle();

            Label count = Root.Q<Label>("debugx-errors");
            VisualElement button = Get<VisualElement>("_openButton");
            Assert.AreEqual("3", count.text);
            Assert.IsTrue(IsShown(count));
            Assert.Greater(button.resolvedStyle.backgroundColor.r, 0.6f, "red");

            Call("SetPanelVisible", true);
            Debug.LogError("mobile-error-while-open");
            yield return Settle();
            Call("SetPanelVisible", false);
            yield return Settle();
            Assert.IsFalse(IsShown(count), "opening the panel clears the count");
            Assert.Less(button.resolvedStyle.backgroundColor.r, 0.3f, "no longer red");

            Debug.LogError("mobile-error-after");
            yield return Settle();
            Assert.AreEqual("1", count.text);
        }

        // Rotating, maximizing and "More" change the list's height; a list that was following must go on following.
        // 旋转、最大化与 “More” 都会改变列表高度；原本在追新的列表要继续追新。
        [UnityTest]
        public IEnumerator ResizedList_KeepsFollowingNewLogs()
        {
            yield return Open(247, 549, maximized: true, logs: 100);
            ScrollView scroll = List.Q<ScrollView>();
            var steps = new (string name, System.Action act)[]
            {
                ("landscape", () => SetSize(549, 247)), ("portrait", () => SetSize(247, 549)),
                ("restore", () => Call("ToggleMaximized")), ("maximize", () => Call("ToggleMaximized")),
                ("More", () => Call("ToggleMore")), ("less", () => Call("ToggleMore")),
            };
            foreach (var step in steps)
            {
                step.act();
                yield return Settle();
                Debug.Log("mobile-follow " + step.name);
                yield return Settle();
                Assert.AreEqual(scroll.verticalScroller.highValue, scroll.verticalScroller.value, 1f, step.name);
                Assert.IsFalse(IsShown(Root.Q<Button>("debugx-new-below")), step.name);
            }
        }

        [UnityTest]
        public IEnumerator NewBelowButton_CountsWhatArrivedSinceTheListLeftTheBottom()
        {
            yield return Open(549, 600, maximized: true, logs: 100);
            var button = Root.Q<Button>("debugx-new-below");
            ScrollView scroll = List.Q<ScrollView>();
            Assert.IsFalse(IsShown(button));

            scroll.verticalScroller.value = 0;
            yield return Settle();
            Assert.IsFalse(IsShown(button), "nothing new yet");
            int rows = List.itemsSource.Count;

            for (int i = 0; i < 5; i++) Debug.Log("mobile-new " + i);
            Debug.LogWarning("mobile-new warning");
            yield return Settle();
            Assert.IsTrue(IsShown(button));
            Assert.AreEqual("+6", button.text);
            Assert.GreaterOrEqual(button.layout.height, Get<Button>("_copyButton").layout.height - 0.5f, "no smaller than the toolbar's");
            Assert.AreEqual(rows, List.itemsSource.Count, "the list scrolled up must not be rebuilt");
            Rect r = button.worldBound, view = List.worldBound;
            Assert.AreEqual(view.center.x, r.center.x, 1f);
            Assert.IsTrue(r.yMax <= view.yMax && r.yMax > view.yMax - 12f, "at the bottom of the list");

            var criteria = Get<LogFilterCriteria>("_criteria");
            criteria.ShowWarning = false;
            Call("OnCriteriaChanged");
            yield return Settle();
            Assert.AreEqual("+5", button.text, "the warning is filtered out");

            criteria.Search.Text = "row";
            Call("OnCriteriaChanged");
            yield return Settle();
            Assert.IsFalse(IsShown(button), "none of the new ones match");
            criteria.Search.Text = string.Empty;
            Call("OnCriteriaChanged");
            yield return Settle();
            Assert.AreEqual("+5", button.text);

            Get<DebugxLogStore>("_store").CollapseMode = LogCollapser.Mode.ByMemberAndMessage;
            Call("ForceRefresh");
            Debug.Log("mobile-new 0"); // collapses into an existing row, and still counts. 并入已有的行，照样计数。
            yield return Settle();
            Assert.AreEqual("+6", button.text);

            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return Settle();
            Assert.IsFalse(IsShown(button));
            Assert.AreEqual(scroll.verticalScroller.highValue, scroll.verticalScroller.value, 1f, "back at the bottom");

            scroll.verticalScroller.value = 0;
            yield return Settle();
            Debug.Log("mobile-again");
            yield return Settle();
            Assert.AreEqual("+1", button.text, "counted from the last time it was at the bottom");

            Call("ClearConsole");
            yield return Settle();
            Assert.IsFalse(IsShown(button));
        }
    }
}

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
            "ShowTimestamp", "Maximized", "NetTagMode", "Collapse", "HiddenMembers", "DetailHeight", "PanelX", "PanelY", "PanelWidth", "PanelHeight",
        };

        private object _prefix, _early;
        private System.Action<string> _copy;
        private string _copied; // instead of the user's clipboard. 代替用户的剪贴板。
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
            _copy = ConsoleTextUtil.Copy;
            ConsoleTextUtil.Copy = text => _copied = text;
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
            ConsoleTextUtil.Copy = _copy;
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

        private VisualElement Toolbar => Get<VisualElement>("_toolbar");

        // The things a finger can press in the toolbar. 工具栏里能点的东西。
        private List<VisualElement> Controls()
        {
            var layoutOnly = new[] { "_spacer", "_toolbarBreak", "_searchBreak" }.Select(Get<VisualElement>).ToList();
            var controls = new List<VisualElement>();
            foreach (VisualElement child in Toolbar.Children())
            {
                if (child == Get<VisualElement>("_countGroup")) controls.AddRange(child.Children());
                else if (!layoutOnly.Contains(child)) controls.Add(child);
            }
            return controls.Where(IsShown).ToList();
        }

        private void AssertControlsFit(string where)
        {
            Rect panel = Panel.worldBound;
            float height = panel.width < 640f ? 36f : 26f; // fingers, mouse. 手指、鼠标。
            List<VisualElement> controls = Controls();
            foreach (VisualElement a in controls)
            {
                Rect r = a.worldBound;
                string name = Describe(a);
                Assert.IsTrue(r.xMin >= panel.xMin - 0.5f && r.xMax <= panel.xMax + 0.5f && r.yMax <= panel.yMax + 0.5f,
                    $"{where}: {name} {r} sticks out of the panel {panel}");
                Assert.IsTrue(r.width >= 20f && r.height >= height - 0.5f, $"{where}: {name} is squashed to {r}");
                foreach (VisualElement b in controls)
                {
                    Rect o = b.worldBound;
                    float x = Mathf.Min(r.xMax, o.xMax) - Mathf.Max(r.xMin, o.xMin);
                    float y = Mathf.Min(r.yMax, o.yMax) - Mathf.Max(r.yMin, o.yMin);
                    Assert.IsFalse(a != b && x > 0.5f && y > 0.5f, $"{where}: {name} {r} overlaps {Describe(b)} {o}");
                }
            }
            Assert.GreaterOrEqual(Get<TextField>("_searchField").layout.width, 69.5f, where + ": room to type");
        }

        private static string Describe(VisualElement e) =>
            (e as Button)?.text ?? e.Q<Label>()?.text ?? (e as Label)?.text ?? e.GetType().Name;

        // Rows of controls in the toolbar. 工具栏里控件占了几行。
        private int ControlRows() => Controls().Select(e => Mathf.RoundToInt(e.worldBound.center.y / 8f)).Distinct().Count();

        // What the toolbar shows itself on a wide panel and in "More" on others. 宽面板上直接在工具栏里、其他面板上收进 “More” 的控件。
        private static readonly string[] Folded = { "_collapseButton", "_regexButton", "_caseButton", "_stackButton" };
        private bool FoldedShown => Folded.All(name => IsShown(Get<VisualElement>(name)));
        private bool FoldedHidden => Folded.All(name => !IsShown(Get<VisualElement>(name)));

        private VisualElement Popup => Get<VisualElement>("_popup");

        private void OpenPopup(string kind) =>
            Call("OpenPopup", System.Enum.Parse(typeof(DebugxRuntimeConsole).GetNestedType("PopupKind", BindingFlags.NonPublic), kind));

        private static void Press(VisualElement button)
        {
            Assert.IsNotNull(button);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private static void Send<T>(VisualElement target, Vector2 position) where T : PointerEventBase<T>, new()
        {
            EventType type = typeof(T) == typeof(PointerDownEvent) ? EventType.MouseDown
                : typeof(T) == typeof(PointerUpEvent) ? EventType.MouseUp : EventType.MouseMove;
            using (T evt = PointerEventBase<T>.GetPooled(new Event { type = type, mousePosition = position, clickCount = 1 }))
            {
                evt.target = target;
                target.SendEvent(evt);
            }
        }

        private static void Drag(VisualElement target, Vector2 by)
        {
            Vector2 from = target.worldBound.center;
            Send<PointerDownEvent>(target, from);
            Assert.IsTrue(target.HasPointerCapture(PointerId.mousePointerId));
            Send<PointerMoveEvent>(target, from + by / 2f);
            Send<PointerMoveEvent>(target, from + by);
            Send<PointerUpEvent>(target, from + by);
            Assert.IsFalse(target.HasPointerCapture(PointerId.mousePointerId));
        }

        private const string Stack = "UnityEngine.Debug:Log (object)\nDebugxLog.Debugx:Creator (int)\n" +
                                     "Game.Loader:Finish () (at Assets/Game/Loader.cs:42)\nGame.Loader:Update () (at Assets/Game/Loader.cs:18)";

        // As the DLL writes it. 与 DLL 的写法一样。
        private void AddLog(int key, string name, string message, LogType type = LogType.Log, NetTag net = NetTag.None, string stack = Stack)
        {
            LogRingBuffer buffer = Get<DebugxLogStore>("_store").Buffer;
            long id = 1000000 + buffer.Count;
            string tag = net == NetTag.None ? "" : net + ": ";
            buffer.Add(new DebugxLogEntry(type, $"[Debugx]{tag}[Sig: {name}] <color=#C8F0FF>{message}</color>", message, stack, key, name,
                "C8F0FF", null, net, true, LogEntryCategory.Member, new System.DateTime(2026, 1, 1, 10, 24, 31), id, 0, 7));
        }

        private VisualElement Row(string text)
        {
            VisualElement row = List.Query("debugx-row").ToList().FirstOrDefault(r => IsShown(r) && r.Q<Label>("msg").text.Contains(text));
            Assert.IsNotNull(row, "no row shows " + text);
            return row;
        }

        private void Report(string name) => TestContext.Out.WriteLine(
            $"{name}: control rows {ControlRows()}, toolbar {Toolbar.layout.height}, " +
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
            Assert.IsTrue(FoldedHidden);
            Assert.AreEqual(2, ControlRows());
            Assert.GreaterOrEqual(ListRows(), 20);
            Assert.IsFalse(IsShown(Get<VisualElement>("_detailPane")));
            Assert.IsFalse(IsShown(Row("mobile-row").Q("time")), "the detail pane has the time");
            AssertControlsFit("portrait");

            // Full counts must not push anything out. 计数顶满也不能挤出去。
            foreach (string count in new[] { "_logCount", "_warnCount", "_errorCount" }) Get<Label>(count).text = "999+";
            yield return Settle();
            Assert.LessOrEqual(ControlRows(), 3);
            AssertControlsFit("portrait, full counts");

            List.SetSelection(List.itemsSource.Count - 1);
            yield return Settle();
            Report("portrait, selected");
            VisualElement detail = Get<VisualElement>("_detailPane");
            Assert.IsTrue(IsShown(detail));
            Assert.AreEqual(549f * 0.4f, detail.layout.height, 2f);
            AssertControlsFit("portrait, selected");
            Press(detail.Q<Button>("debugx-detail-hide"));
            yield return WaitForLayout();
            Assert.IsFalse(IsShown(detail));

            float list = List.worldBound.yMin;
            foreach (string kind in new[] { "Members", "More", "Settings" })
            {
                OpenPopup(kind);
                yield return Settle();
                Rect r = Popup.worldBound, panel = Panel.worldBound;
                Assert.AreEqual(panel.xMin + 4f, r.xMin, 1f, kind);
                Assert.AreEqual(panel.xMax - 4f, r.xMax, 1f, kind);
                Assert.LessOrEqual(r.yMax, panel.yMax + 0.5f, kind);
                Assert.GreaterOrEqual(r.height, 60f, kind);
                Assert.AreEqual(list, List.worldBound.yMin, 0.5f, "the toolbar doesn't grow");
                foreach (VisualElement content in Popup.Query<Button>().ToList().Where(IsShown))
                    Assert.IsTrue(content.worldBound.xMin >= r.xMin && content.worldBound.xMax <= r.xMax, $"{kind}: {Describe(content)} sticks out");
                Call("ClosePopup");
            }
        }

        // A filter that hides logs must not look like lost logs. 过滤藏了日志时，不能让人以为日志丢了。
        [UnityTest]
        public IEnumerator FilterThatHidesLogs_ShowsOnItsButton_AndInTheNotice_WhoseChipDropsIt()
        {
            yield return Open(247, 549, maximized: true, logs: 3);
            var criteria = Get<LogFilterCriteria>("_criteria");
            Color off = Get<Button>("_moreButton").resolvedStyle.backgroundColor;
            Color BackOf(string button) => Get<Button>(button).resolvedStyle.backgroundColor;
            var notice = Get<VisualElement>("_filterNotice");
            Assert.IsFalse(IsShown(notice));

            foreach (var (name, on, button, chip) in new (string, System.Action, string, string)[]
            {
                ("Debugx only", () => Call("SetDebugxOnly", true), "_memberButton", "_debugxChip"),
                ("Net", () => Call("SetNetTag", NetTagFilterMode.Server), "_moreButton", "_netChip"),
                ("Members", () => Call("SetMemberVisible", DebugxLogEntry.UncategorizedKey, false), "_memberButton", "_membersChip"),
            })
            {
                on();
                yield return WaitForLayout();
                Assert.AreNotEqual(off, BackOf(button), name);
                Assert.IsTrue(IsShown(notice), name);
                StringAssert.StartsWith("3 hidden", Get<Label>("_hiddenLabel").text);
                Assert.AreEqual(1, notice.Query<Button>().ToList().Count(IsShown), name + ": only its own chip");
                Press(Get<Button>(chip));
                yield return WaitForLayout();
                Assert.AreEqual(off, BackOf(button), name + " off again");
                Assert.IsFalse(IsShown(notice), name);
            }

            // A search option is in "More" here. 搜索选项在这里收在 “More” 里。
            Get<TextField>("_searchField").value = "("; // as typed, so nothing is hidden by a filter. 直接输入，没有过滤在藏日志。
            criteria.Search.UseRegex = true;
            Call("OnCriteriaChanged");
            yield return WaitForLayout();
            Assert.AreNotEqual(off, BackOf("_moreButton"));
            Assert.IsTrue(IsShown(Get<Label>("_searchHint")));
            Get<TextField>("_searchField").value = "";

            // Kept from the last session, too. 上次会话留下的过滤也一样。
            Call("SetMemberVisible", DebugxLogEntry.UncategorizedKey, false);
            DestroyConsole();
            yield return Open(247, 549, maximized: true, logs: 2);
            Assert.AreNotEqual(off, BackOf("_memberButton"), "a filter kept from the last session");
            CollectionAssert.AreEquivalent(new[] { DebugxLogEntry.UncategorizedKey }, Get<LogFilterCriteria>("_criteria").HiddenMemberKeys);
            StringAssert.StartsWith("2 hidden", Get<Label>("_hiddenLabel").text);
        }

        [UnityTest]
        public IEnumerator MembersPopup_ShowsAllNoneOrOne_AndListsWhatCanBeShownAgain()
        {
            yield return Open(900, 600, maximized: true, logs: 2);
            AddLog(4711, "Probe", "mobile-member");
            Call("ForceRefresh");
            OpenPopup("Members");
            yield return WaitForLayout();
            const int plain = DebugxLogEntry.UncategorizedKey;
            VisualElement probe = Popup.Q("debugx-member-4711"), rest = Popup.Q("debugx-member-" + plain);

            Press(probe.Q<Button>("debugx-only"));
            Assert.AreEqual(1, List.itemsSource.Count);
            Assert.IsTrue(probe.Q<Toggle>().value);
            Assert.IsFalse(rest.Q<Toggle>().value);
            StringAssert.StartsWith("Only ", Get<Button>("_membersChip").text);
            rest.Q<Toggle>().value = true;
            Assert.AreEqual(3, List.itemsSource.Count);
            Press(Popup.Q<Button>("debugx-members-none"));
            Assert.AreEqual(0, List.itemsSource.Count);
            Assert.IsFalse(probe.Q<Toggle>().value);

            // Without logs a hidden key is still listed. 没有日志时，被藏起的 key 仍列出来。
            Call("ClosePopup");
            Call("ClearConsole");
            OpenPopup("Members");
            Assert.IsNotNull(Popup.Q("debugx-member-" + DebugxProjectSettings.Instance.AdminInfo.key));
            Press(Popup.Q<Button>("debugx-members-all"));
            Assert.IsNull(Get<LogFilterCriteria>("_criteria").HiddenMemberKeys);
        }

        private static void Touch(VisualElement target, Vector2 position, TouchPhase phase)
        {
            var touch = new Touch { fingerId = 0, position = position, phase = phase };
            EventBase evt = phase == TouchPhase.Began ? PointerDownEvent.GetPooled(touch)
                : phase == TouchPhase.Ended ? PointerUpEvent.GetPooled(touch) : (EventBase)PointerMoveEvent.GetPooled(touch);
            using (evt)
            {
                evt.target = target;
                target.SendEvent(evt);
            }
        }

        // Whole rows are check boxes: a finger that starts a scroll on one must not switch it. 整行都是勾选框：手指从上面开始滚动时不能切换它。
        [UnityTest]
        public IEnumerator Popup_ScrolledWithAFinger_SwitchesNothing()
        {
            yield return Open(549, 247, maximized: true, logs: 3);
            OpenPopup("Settings");
            yield return Settle();
            var scroll = Popup.Q<ScrollView>();
            Toggle print = scroll.Query<Toggle>().First();
            bool before = Debugx.enableLog;
            Vector2 at = print.worldBound.center;
            Touch(print, at, TouchPhase.Began);
            for (int i = 1; i <= 4; i++)
            {
                Touch(print, at + new Vector2(0, -15 * i), TouchPhase.Moved);
                yield return null;
            }
            Touch(print, at + new Vector2(0, -60), TouchPhase.Ended);
            yield return WaitForLayout();
            Assert.Greater(scroll.scrollOffset.y, 20f, "scrolled");
            Assert.AreEqual(before, Debugx.enableLog);

            // The bar stays inside. 滚动条不超出弹层。
            foreach (VisualElement part in scroll.verticalScroller.Query().ToList().Where(IsShown))
                Assert.LessOrEqual(part.worldBound.xMax, Popup.worldBound.xMax, string.Join(" ", part.GetClasses()));
        }

        // The press outside belongs to the popup alone: not to the row under it, nor to the game.
        // 点外面的那一下只归弹层：不会点到下面的行，也不会漏给游戏。
        [UnityTest]
        public IEnumerator Popup_ClosesOnDone_OrOnAPressAnywhereOutside_WhichReachesNothingElse()
        {
            foreach (var size in new[] { new Vector2Int(549, 247), new Vector2Int(1200, 800) })
            {
                yield return Open(size.x, size.y, maximized: false, logs: 40);
                foreach (string kind in new[] { "Members", "More", "Settings" })
                {
                    OpenPopup(kind);
                    yield return Settle();
                    Assert.IsTrue(IsShown(Popup));
                    Assert.IsFalse(Popup.Query<Button>().ToList().Any(b => b.text == "\u00d7"), "a × closes the whole panel only");
                    VisualElement scrim = Get<VisualElement>("_popupScrim");
                    Vector2 row = new Vector2(Panel.worldBound.xMin + 20f, List.worldBound.yMax - 11f);
                    List<Vector2> outside = new[] { row, Get<Button>("_closeButton").worldBound.center, new Vector2(size.x - 2f, size.y - 2f) }
                        .Where(point => !Popup.worldBound.Contains(point)).ToList();
                    foreach (Vector2 point in outside)
                    {
                        Assert.AreSame(scrim, scrim.panel.Pick(point), $"{size}, {kind}: something is over the layer at {point}");
                    }
                    Rect done = Popup.Q<Button>("debugx-popup-done").worldBound;
                    Assert.IsTrue(Popup.worldBound.Contains(done.center));

                    Send<PointerDownEvent>(scrim, outside[0]);
                    Assert.IsTrue(IsShown(Popup), "closes on release, so that the release has nowhere to go");
                    Send<PointerUpEvent>(scrim, outside[0]);
                    yield return WaitForLayout();
                    Assert.IsFalse(IsShown(Popup));
                    Assert.IsFalse(IsShown(scrim));
                    Assert.AreEqual(-1, List.selectedIndex);
                    Assert.IsTrue(Get<bool>("_visible"));

                    OpenPopup(kind);
                    yield return WaitForLayout();
                    Press(Popup.Q<Button>("debugx-popup-done"));
                    yield return WaitForLayout();
                    Assert.IsFalse(IsShown(Popup));
                }

                // It is outside the panel, so hiding that must take it away too. 它在面板之外，关面板时也要一起消失。
                OpenPopup("More");
                Call("SetPanelVisible", false);
                yield return WaitForLayout();
                Assert.IsFalse(IsShown(Get<VisualElement>("_popupScrim")));
                DestroyConsole();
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
            int only = Debugx.logThisKeyMemberOnly;
            try
            {
                yield return Open(247, 549, maximized: true);
                OpenPopup("Settings");
                yield return Settle();

                VisualElement view = Popup.Q<ScrollView>().contentViewport;
                foreach (int key in new[] { -1, longKey })
                {
                    var button = view.Q<Button>("min-level-" + key);
                    Rect name = button.parent.Q<Toggle>().Q<Label>().worldBound, level = button.worldBound;
                    Assert.LessOrEqual(level.xMax, view.worldBound.xMax + 0.5f, "the button must fit the popup");
                    Assert.LessOrEqual(name.xMax, level.xMin + 0.5f, "the name must not run under the button");
                    Assert.GreaterOrEqual(name.width, 90f, "enough of the name must stay");
                    foreach (VisualElement icon in button.Children())
                        Assert.IsTrue(level.xMin <= icon.worldBound.xMin && icon.worldBound.xMax <= level.xMax, "the icons must fit the button");
                }

                // The bright icons print. 亮着的图标才打印。
                var longButton = view.Q<Button>("min-level-" + longKey);
                string Bright() => string.Concat(longButton.Children().Select(icon => icon.style.opacity.value > 0.9f ? "1" : "0"));
                Assert.AreEqual("111", Bright());
                foreach (var expected in new[] { (DebugxLogLevel.Warning, "011"), (DebugxLogLevel.Error, "001"), (DebugxLogLevel.Log, "111") })
                {
                    Press(longButton);
                    Assert.AreEqual(expected, (Debugx.MemberMinLevel(longKey), Bright()));
                }
                Assert.AreEqual(DebugxLogLevel.Log, Debugx.MemberMinLevel(-1));

                // A press anywhere on a row counts, not only on its box. 点整行都算，不只是勾选框。
                Toggle print = longButton.parent.Q<Toggle>();
                Send<PointerDownEvent>(print, print.worldBound.center);
                Send<PointerUpEvent>(print, print.worldBound.center);
                Assert.IsFalse(Debugx.MemberIsEnable(longKey));

                // Print only: the choices open under the button. “只打印”：选项在按钮下面展开。
                VisualElement choices = view.Q("print-only-list");
                Assert.IsFalse(IsShown(choices));
                Press(view.Q<Button>("print-only"));
                yield return WaitForLayout();
                Assert.IsTrue(IsShown(choices));
                Press(choices.Q<Button>("print-only-" + longKey));
                Assert.AreEqual(longKey, Debugx.logThisKeyMemberOnly);
                Press(choices.Q<Button>("print-only-0"));
                Assert.AreEqual(0, Debugx.logThisKeyMemberOnly);
            }
            finally
            {
                Debugx.logThisKeyMemberOnly = only;
                settings.members = members;
                Debugx.OnAwake();
            }
        }

        [UnityTest]
        public IEnumerator Landscape_ShowsTheDetailBesideTheList_OnlyForASelection()
        {
            yield return Open(549, 247, maximized: true, logs: 40);
            Report("landscape");
            VisualElement detail = Get<VisualElement>("_detailPane");

            Assert.AreEqual(1, ControlRows());
            int rows = ListRows();
            Assert.GreaterOrEqual(rows, 9);
            Assert.IsFalse(IsShown(detail));
            AssertControlsFit("landscape");

            List.ScrollToItem(0);
            yield return Settle();
            List.SetSelection(rows - 1);
            yield return Settle();
            Report("landscape, selected");

            Assert.IsTrue(IsShown(detail));
            Assert.AreEqual(rows, ListRows(), "the list keeps its height");
            Assert.AreEqual(List.worldBound.xMax, detail.worldBound.xMin, 1f);
            Assert.AreEqual(549f * 0.46f, detail.layout.width, 2f);
            Assert.AreEqual(Panel.worldBound.yMax, detail.worldBound.yMax, 1.5f);
            foreach (Button button in detail.Query<Button>().ToList().Where(IsShown))
                Assert.LessOrEqual(button.worldBound.xMax, detail.worldBound.xMax, button.text);

            Press(detail.Q<Button>("debugx-detail-hide"));
            yield return Settle();
            Assert.IsFalse(IsShown(detail));
        }

        [UnityTest]
        public IEnumerator Desktop_IsOneRowWithoutAnEmptyDetail_AndButtonsFitAtAnyWidth()
        {
            yield return Open(1200, 800, maximized: false, logs: 40);
            Report("desktop");

            Assert.IsTrue(FoldedShown);
            Assert.IsFalse(IsShown(Get<VisualElement>("_detailPane")), "no empty pane without a selection");
            Assert.AreEqual(1, ControlRows());
            Assert.IsTrue(IsShown(Row("mobile-row").Q("time")));
            AssertControlsFit("desktop");
            foreach (string name in Folded) Assert.AreEqual(26f, Get<VisualElement>(name).layout.height, 0.5f);

            // The bottom row in view, which the detail pane would cover. 视图最下面那行，详情出现后会盖住它。
            List.ScrollToItem(0);
            yield return Settle();
            int index = ListRows() - 1;
            List.SetSelection(index);
            yield return Settle();
            Rect view = List.Q<ScrollView>().contentViewport.worldBound;
            float rowBottom = view.yMin + (index + 1) * RowHeight - List.Q<ScrollView>().scrollOffset.y;
            Assert.LessOrEqual(rowBottom, view.yMax + 1f, "the selected row must stay in view");
            Call("ClearListSelection");

            // With full counts the toolbar is at its widest. 计数顶满时工具栏最宽。
            Call("ToggleMaximized");
            foreach (bool maximized in new[] { true, false })
            foreach (int width in new[] { 247, 300, 363, 419, 420, 480, 549, 639, 640, 700, 745, 800, 900 })
            {
                if (!maximized && width < 320) continue; // no smaller when restored. 还原时不会更小。
                SetSize(width, 600);
                if (Get<bool>("_maximized") != maximized) Call("ToggleMaximized");
                yield return WaitForLayout();
                if (!maximized) Call("PlacePanel", 0f, 0f, (float)width, 600f);
                yield return WaitForLayout();
                Assert.AreEqual(width, Panel.layout.width, 1f);
                foreach (string count in new[] { "0", "999+" })
                {
                    foreach (string label in new[] { "_logCount", "_warnCount", "_errorCount" }) Get<Label>(label).text = count;
                    yield return WaitForLayout();
                    AssertControlsFit($"{width} wide, maximized {maximized}, {count}");
                    Assert.LessOrEqual(ControlRows(), width < 420 || width < 520 && !maximized ? 3 : 2, width + " wide");
                }
            }
        }

        // The rows depend on the controls' widths, which must not depend on the rows. 分几行看控件的宽度，控件的宽度不能反过来看分几行。
        [UnityTest]
        public IEnumerator Toolbar_Settles_AtEveryWidth()
        {
            yield return Open(900, 600, maximized: false);
            foreach (string label in new[] { "_logCount", "_warnCount", "_errorCount" }) Get<Label>(label).text = "999+";
            for (int width = 400; width <= 480; width += 4)
            {
                Call("PlacePanel", 0f, 0f, (float)width, 600f);
                yield return WaitForLayout();
                int rows = ControlRows();
                for (int frame = 0; frame < 3; frame++)
                {
                    yield return null;
                    Assert.AreEqual(rows, ControlRows(), width + " wide");
                }
            }
        }

        // What is typed changes the counts, which can move the search box to another row: it must keep the focus, or the soft
        // keyboard closes. 输入的字会改变计数，搜索框可能因此换行：它不能丢掉焦点，否则软键盘会收起。
        [UnityTest]
        public IEnumerator SearchBox_KeepsTheFocus_WhenItMovesToAnotherRow()
        {
            yield return Open(247, 549, maximized: true, logs: 3);
            var field = Get<TextField>("_searchField");
            field.Focus();
            yield return WaitForLayout();
            var focused = field.panel.focusController.focusedElement as VisualElement;
            Assert.IsTrue(focused == field || field.Contains(focused));
            float row = field.worldBound.y;
            var button = Get<Button>("_memberButton");
            button.text = "Members of everything";
            yield return WaitForLayout();
            Assert.Greater(field.worldBound.y, row + 20f, "its own row");
            Assert.AreSame(focused, field.panel.focusController.focusedElement);
            button.text = "Members";
            yield return WaitForLayout();
            Assert.AreEqual(row, field.worldBound.y, 1f);
            Assert.AreSame(focused, field.panel.focusController.focusedElement);
        }

        [UnityTest]
        public IEnumerator Restored_IsNeverSmallerThanTheMinimum_UnlessTheScreenIs()
        {
            foreach (var (screen, panel) in new[]
            {
                (new Vector2(247, 549), new Vector2(247, 362)), (new Vector2(549, 247), new Vector2(362, 220)),
                (new Vector2(300, 200), new Vector2(300, 200)), (new Vector2(1200, 800), new Vector2(792, 528)),
            })
            {
                yield return Open((int)screen.x, (int)screen.y, maximized: false, logs: 3);
                Assert.AreEqual(panel.x, Panel.layout.width, 1f, screen.ToString());
                Assert.AreEqual(panel.y, Panel.layout.height, 1f, screen.ToString());
                Assert.IsTrue(Panel.worldBound.xMax <= screen.x + 0.5f && Panel.worldBound.yMax <= screen.y + 0.5f, "inside the screen");
                AssertControlsFit("restored on " + screen);
                DestroyConsole();
            }
        }

        [UnityTest]
        public IEnumerator PanelCanBeMovedAndResized_WhichIsKept_AndStaysOnTheScreen()
        {
            yield return Open(1200, 800, maximized: false, logs: 3);
            VisualElement handle = Get<VisualElement>("_handle"), corner = Get<VisualElement>("_resizeCorner");
            Assert.IsTrue(IsShown(handle) && IsShown(corner));

            Drag(handle, new Vector2(100, 60));
            yield return WaitForLayout();
            Assert.AreEqual(new Rect(108, 68, 792, 528), Rounded(Panel.layout));
            Drag(corner, new Vector2(-292, -128));
            yield return WaitForLayout();
            Assert.AreEqual(new Rect(108, 68, 500, 400), Rounded(Panel.layout));
            Drag(corner, new Vector2(-900, -900));
            yield return WaitForLayout();
            Assert.AreEqual(new Rect(108, 68, 320, 220), Rounded(Panel.layout), "the smallest");
            Assert.IsTrue(IsShown(handle), "still movable");
            Drag(corner, new Vector2(280, 180));
            Drag(handle, new Vector2(5000, 5000)); // far out of the panel. 拖出面板很远。
            yield return WaitForLayout();
            Assert.AreEqual(new Rect(600, 400, 600, 400), Rounded(Panel.layout), "held at the edge");

            Call("ToggleMaximized");
            yield return WaitForLayout();
            Assert.IsFalse(IsShown(handle) || IsShown(corner));
            Call("ToggleMaximized");

            // Another resolution, then a new session. 换分辨率，再重新打开。
            SetSize(500, 300);
            yield return WaitForLayout();
            Assert.AreEqual(new Rect(180, 80, 320, 220), Rounded(Panel.layout));
            DestroyConsole();
            yield return Open(1200, 800, maximized: false);
            Assert.AreEqual(new Rect(600, 400, 600, 400), Rounded(Panel.layout), "kept, as shares of the screen");
        }

        private static Rect Rounded(Rect r) => new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));

        [UnityTest]
        public IEnumerator ResizeCorner_LeavesTheScrollBarFree()
        {
            Assume.That(!UnityEngine.Device.Application.isMobilePlatform);
            yield return Open(1280, 720, maximized: false, logs: 100);
            Rect corner = Root.Q("debugx-resize").worldBound, bar = List.Q<ScrollView>().verticalScroller.worldBound;
            Assert.Greater(corner.height, 0f);
            Assert.Greater(bar.height, 0f);
            Assert.LessOrEqual(bar.yMax, corner.yMin + 1f);
        }

        // Disabled, or hidden by the shortcut, in the middle of a drag. 拖到一半时被停用，或用快捷键关掉。
        [UnityTest]
        public IEnumerator DragCutShort_DoesNotStick()
        {
            yield return Open(1200, 800, maximized: false);
            foreach (System.Action cut in new System.Action[]
            {
                () => { _go.SetActive(false); _go.SetActive(true); },
                () => { Call("SetPanelVisible", false); Call("SetPanelVisible", true); },
            })
            {
                Vector2 at = Get<VisualElement>("_handle").worldBound.center;
                Send<PointerDownEvent>(Get<VisualElement>("_handle"), at);
                Send<PointerMoveEvent>(Get<VisualElement>("_handle"), at + new Vector2(30, 0));
                cut();
                yield return Settle();
                float x = Panel.layout.x;
                Drag(Get<VisualElement>("_handle"), new Vector2(10, 0));
                yield return WaitForLayout();
                Assert.AreEqual(x + 10f, Panel.layout.x, 1f);
            }
        }

        [UnityTest]
        public IEnumerator DetailHeight_FollowsItsEdge_LeavesTheListRoom_AndIsKept()
        {
            yield return Open(900, 600, maximized: true, logs: 40);
            List.SetSelection(5);
            yield return Settle();
            VisualElement detail = Get<VisualElement>("_detailPane"), header = Get<VisualElement>("_detailHeader");
            Assert.AreEqual(600f * 0.34f, detail.layout.height, 2f);

            Drag(header, new Vector2(0, -60));
            yield return WaitForLayout();
            Assert.AreEqual(600f * 0.34f + 60f, detail.layout.height, 2f);
            DestroyConsole();
            yield return Open(900, 600, maximized: true, logs: 40);
            List.SetSelection(5);
            yield return Settle();
            detail = Get<VisualElement>("_detailPane");
            Assert.AreEqual(600f * 0.34f + 60f, detail.layout.height, 2f, "kept");

            Drag(Get<VisualElement>("_detailHeader"), new Vector2(0, -2000));
            yield return WaitForLayout();
            Assert.GreaterOrEqual(ListRows(), 3);
            Drag(Get<VisualElement>("_detailHeader"), new Vector2(0, 2000));
            yield return WaitForLayout();
            Assert.AreEqual(60f, detail.layout.height, 1f);
        }

        [UnityTest]
        public IEnumerator Rows_ShowTagsInsteadOfThePrefix_AndWhereTheSearchHit()
        {
            yield return Open(900, 600, maximized: true, logs: 1);
            AddLog(4711, "Probe", "scene loaded", net: NetTag.Server);
            Call("ForceRefresh");
            yield return WaitForLayout();

            VisualElement row = Row("scene loaded");
            StringAssert.DoesNotContain("[Debugx]", row.Q<Label>("msg").text);
            Assert.AreEqual("Probe", row.Q<Label>("member-tag").text);
            Assert.AreEqual("S", row.Q<Label>("net-tag").text);
            Assert.AreEqual(TextOverflow.Ellipsis, row.Q<Label>("msg").resolvedStyle.textOverflow);
            Assert.IsFalse(IsShown(Row("mobile-row").Q("member-tag")), "a plain log has no tag");
            Color border = row.Q("member-tag").resolvedStyle.borderTopColor;

            // Selected: white, whatever the member's color. 选中：白字，不论成员是什么颜色。
            StringAssert.Contains("<color", row.Q<Label>("msg").text);
            List.SetSelection(1);
            yield return WaitForLayout();
            StringAssert.DoesNotContain("<color", Row("scene loaded").Q<Label>("msg").text);
            Assert.AreEqual(Color.white, Row("scene loaded").Q<Label>("msg").resolvedStyle.color);
            Call("ClearListSelection");
            yield return WaitForLayout();
            StringAssert.Contains("<color", Row("scene loaded").Q<Label>("msg").text);

            var criteria = Get<LogFilterCriteria>("_criteria");
            criteria.Search.SearchStackTrace = true;
            foreach (var (text, marked, tag, stack) in new[] { ("scene", true, false, false), ("Probe", false, true, false), ("Loader", false, false, true) })
            {
                criteria.Search.Text = text;
                Call("OnCriteriaChanged");
                yield return WaitForLayout();
                row = Row("loaded");
                Assert.AreEqual(marked, row.Q<Label>("msg").text.Contains("<mark"), text);
                Assert.AreEqual(tag, row.Q("member-tag").resolvedStyle.borderTopColor != border, text);
                Assert.AreEqual(stack, IsShown(row.Q("in-stack")), text);
            }
        }

        // A mouse click on the tag shows only its member; a finger, which may be starting a scroll there, selects the row.
        // 鼠标单击标签只看该成员；手指可能正要从那里开始滚动，按选中该行算。
        [UnityTest]
        public IEnumerator Tag_ClickedWithTheMouse_ShowsOnlyItsMember_ButNotWithAFinger()
        {
            yield return Open(900, 600, maximized: true, logs: 1);
            AddLog(4711, "Probe", "scene loaded");
            Call("ForceRefresh");
            yield return WaitForLayout();
            VisualElement tag = Row("scene loaded").Q("member-tag");

            Touch(tag, tag.worldBound.center, TouchPhase.Began);
            Assert.AreEqual(2, List.itemsSource.Count);

            Send<PointerDownEvent>(tag, tag.worldBound.center);
            Assert.AreEqual(1, List.itemsSource.Count);
            Assert.AreEqual(-1, List.selectedIndex);
        }

        [UnityTest]
        public IEnumerator Detail_FoldsInternalCalls_UnlessNothingWouldBeLeft()
        {
            yield return Open(900, 600, maximized: true);
            AddLog(4711, "Probe", "with source");
            AddLog(4711, "Probe", "of a build", stack: "Game.Loader:Finish ()\nGame.Loader:Update ()");
            Call("ForceRefresh");
            var stack = Get<VisualElement>("_stackContainer");
            string Lines() => string.Join("|", stack.Query<Label>().ToList().Select(l => l.text.Split(' ')[0]));

            List.SetSelection(0);
            Assert.AreEqual("Game.Loader:Finish|Game.Loader:Update", Lines());
            var more = stack.Q<Button>("debugx-internal-calls");
            Assert.AreEqual("2 more internal calls", more.text);
            Press(more);
            Assert.AreEqual("UnityEngine.Debug:Log|DebugxLog.Debugx:Creator|Game.Loader:Finish|Game.Loader:Update", Lines());
            Assert.AreEqual("Hide internal calls", stack.Q<Button>("debugx-internal-calls").text);

            List.SetSelection(1);
            Assert.AreEqual("Game.Loader:Finish|Game.Loader:Update", Lines());
            Assert.IsNull(stack.Q<Button>("debugx-internal-calls"));
            List.SetSelection(0);
            Assert.AreEqual("2 more internal calls", stack.Q<Button>("debugx-internal-calls").text, "folded again for another log");
        }

        [UnityTest]
        public IEnumerator Clear_HintsWhilePressed_AndClearsOnlyAfterASecond()
        {
            yield return Open(247, 549, maximized: true, logs: 3);
            var clear = Get<Button>("_clearButton");
            Assert.AreEqual("Clear", clear.text);
            Send<PointerDownEvent>(clear, clear.worldBound.center);
            yield return WaitForLayout();
            Assert.AreEqual("Hold to clear", clear.text);
            AssertControlsFitWhileHolding();
            Send<PointerUpEvent>(clear, clear.worldBound.center);
            yield return WaitForLayout();
            Assert.AreEqual("Hold to clear", clear.text, "long enough to read");
            Assert.AreEqual(3, List.itemsSource.Count);

            Send<PointerDownEvent>(clear, clear.worldBound.center);
            for (float end = Time.realtimeSinceStartup + 5f; List.itemsSource.Count > 0 && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual(0, List.itemsSource.Count);
            Assert.AreEqual("Clear", clear.text);
        }

        private void AssertControlsFitWhileHolding()
        {
            Rect field = Get<TextField>("_searchField").worldBound, clear = Get<Button>("_clearButton").worldBound;
            Assert.LessOrEqual(clear.xMax, field.xMin + 0.5f);
            Assert.AreEqual(clear.y, field.y, 1f, "still the same row");
            Assert.GreaterOrEqual(field.width, 30f);
        }

        // A list held still while it is scrolled up must not show old counts. 上翻而停住的列表，计数不能停在旧值。
        [UnityTest]
        public IEnumerator Counts_FollowTheFilters_AndGoOnWhileTheListIsScrolledUp()
        {
            yield return Open(549, 600, maximized: true, logs: 100);
            List.Q<ScrollView>().verticalScroller.value = 0;
            yield return Settle();
            Debug.LogWarning("mobile-later");
            yield return Settle();
            Assert.AreEqual(100, List.itemsSource.Count, "held still");
            Assert.AreEqual("1", Get<Label>("_warnCount").text);

            Get<LogFilterCriteria>("_criteria").Search.Text = "row 1";
            Call("OnCriteriaChanged");
            Assert.AreEqual("11", Get<Label>("_logCount").text, "row 1, 10 to 19");
            Assert.AreEqual("0", Get<Label>("_warnCount").text);
            Get<LogFilterCriteria>("_criteria").ShowLog = false;
            Call("OnCriteriaChanged");
            Assert.AreEqual("11", Get<Label>("_logCount").text, "whatever the level switches say");
        }

        [UnityTest]
        public IEnumerator CopyButtons_SayCopied()
        {
            yield return Open(549, 600, maximized: true, logs: 3);
            List.SetSelection(1);
            yield return WaitForLayout();
            OpenPopup("More");
            foreach (Button button in new[] { Get<VisualElement>("_detailHeader").Q<Button>("debugx-detail-copy"), Popup.Q<Button>("debugx-copy-latest") })
            {
                string normal = button.text;
                Press(button);
                Press(button); // twice must not make "Copied" the normal text. 点两下不能把 “Copied” 当成平常的文字。
                StringAssert.StartsWith("Copied", button.text);
                for (float end = Time.realtimeSinceStartup + 5f; button.text != normal && Time.realtimeSinceStartup < end;) yield return null;
                Assert.AreEqual(normal, button.text);
            }
        }

        // The list doesn't follow while it is scrolled up; what is copied must. 列表上翻时不跟着更新，复制的内容却要是最新的。
        [UnityTest]
        public IEnumerator CopyLatest_WhileScrolledUp_TakesTheNewest()
        {
            yield return Open(549, 600, maximized: true, logs: 100);
            ScrollView scroll = List.Q<ScrollView>();
            scroll.verticalScroller.value = 0;
            yield return Settle();
            Debug.Log("mobile-later");
            yield return Settle();
            OpenPopup("More");
            Press(Popup.Q<Button>("debugx-copy-latest"));
            StringAssert.Contains("mobile-later", _copied);
            StringAssert.Contains("mobile-row 0", _copied);
            yield return Settle();
            Assert.AreEqual(100, List.itemsSource.Count, "the list being read stays");
            scroll.verticalScroller.value = scroll.verticalScroller.highValue;
            yield return Settle();
            Assert.AreEqual(101, List.itemsSource.Count, "and catches up at the bottom");
        }

        // None hides Admin and Unregistered too, which had no row. None 也会藏起原来没有列出的 Admin 与未登记。
        [UnityTest]
        public IEnumerator MembersNone_ListsWhatItHidUnseen()
        {
            yield return Open(549, 600, maximized: true, logs: 1);
            string unregistered = "debugx-member-" + DebugxRawLog.UnregisteredKey;
            OpenPopup("Members");
            Assert.IsNull(Popup.Q(unregistered));
            Press(Popup.Q<Button>("debugx-members-none"));
            yield return Settle();
            Assert.IsNotNull(Popup.Q(unregistered), "hidden, so it can be shown again");
        }

        // An inset that moves to the other side leaves the panel's size as it was. 挖孔换到另一侧时，面板大小不变。
        [UnityTest]
        public IEnumerator Popup_Closes_WhenTheSafeAreaMoves()
        {
            yield return Open(549, 247, maximized: true);
            var screen = new Vector2(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height);
            Call("ApplySafeArea", new Rect(screen.x * 0.1f, 0, screen.x * 0.9f, screen.y), screen);
            yield return WaitForLayout();
            OpenPopup("More");
            yield return WaitForLayout();
            Assert.IsTrue(IsShown(Popup));
            Call("ApplySafeArea", new Rect(0, 0, screen.x * 0.9f, screen.y), screen);
            yield return WaitForLayout();
            Assert.IsFalse(IsShown(Popup));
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

        // Dragging the corner with the details open, a bit per frame: shorter, then taller again.
        // 详情开着时拖右下角，每帧一点：先变矮，再变高。
        [UnityTest]
        public IEnumerator ResizedList_WithDetails_KeepsFollowingNewLogs()
        {
            yield return Open(1200, 800, maximized: false, logs: 300);
            List.SetSelection(295);
            yield return Settle();
            ScrollView scroll = List.Q<ScrollView>();
            scroll.verticalScroller.value = scroll.verticalScroller.highValue;
            yield return Settle();
            var seen = new List<string>();
            scroll.verticalScroller.valueChanged += v => seen.Add($"{Time.frameCount}: {v} of {scroll.verticalScroller.highValue}, view {scroll.contentViewport.layout.height}, follows {Get<bool>("_stickToBottom")}");

            VisualElement corner = Get<VisualElement>("_resizeCorner");
            foreach (float step in new[] { -10f, 17f })
            {
                for (int i = 0; i < 20; i++)
                {
                    Drag(corner, new Vector2(step, step));
                    yield return null;
                }
                yield return Settle();
                Debug.Log("mobile-follow " + step);
                yield return Settle();
                Assert.AreEqual(scroll.verticalScroller.highValue, scroll.verticalScroller.value, 1f, string.Join("\n", seen));
                Assert.IsFalse(IsShown(Root.Q<Button>("debugx-new-below")));
            }

            scroll.verticalScroller.value -= 60f;
            yield return Settle();
            Assert.IsFalse(Get<bool>("_stickToBottom"), "scrolling up still stops it");
        }

        [UnityTest]
        public IEnumerator PressingARowOrTheScrollBar_KeepsTheSelection_AndTheEmptyAreaClearsIt()
        {
            yield return Open(900, 600, maximized: true, logs: 40);
            List.SetSelection(new[] { 5, 6 });
            yield return Settle();
            Send<PointerDownEvent>(List, List.Q<ScrollView>().verticalScroller.worldBound.center);
            CollectionAssert.AreEquivalent(new[] { 5, 6 }, List.selectedIndices, "the scroll bar");
            Assert.IsTrue(Get<bool>("_hasDetail"));

            // The row's own pick is the ListView's work, on release or on the press by version; ours must not empty it first.
            // 选中哪行由 ListView 自己决定（按版本在按下或松开时）；我们不能先把选中清掉。
            Vector2 row = List.Query("debugx-row").ToList().First(r => IsShown(r) && List.worldBound.Contains(r.worldBound.center)).worldBound.center;
            using (var down = PointerEventBase<PointerDownEvent>.GetPooled(
                       new Event { type = EventType.MouseDown, mousePosition = row, clickCount = 1 }))
            {
                down.target = List;
                Call("OnListPointerDown", down);
            }
            CollectionAssert.AreEquivalent(new[] { 5, 6 }, List.selectedIndices, "a row");

            Get<LogFilterCriteria>("_criteria").Search.Text = "mobile-row 12"; // one row. 只剩一行。
            Call("OnCriteriaChanged");
            List.SetSelection(0);
            yield return Settle();
            Rect list = List.worldBound;
            Send<PointerDownEvent>(List, new Vector2(list.center.x, list.yMax - 10f));
            Assert.IsEmpty(List.selectedIndices, "the empty area");
        }

        // The default limit of 4000 logs. 默认上限的 4000 条日志。
        [UnityTest]
        public IEnumerator ScrollBar_CanBeGrabbed_AndClearLeavesNoPlaceholder()
        {
            yield return Open(1200, 800, maximized: false);
            for (int i = 0; i < 4000; i++) AddLog(1, "Blur", "mobile-many " + i);
            Call("ForceRefresh");
            yield return Settle();
            VisualElement dragger = List.Q<ScrollView>().verticalScroller.Q("unity-dragger");
            Assert.GreaterOrEqual(dragger.layout.height, 24f);
            Rect bar = List.Q<ScrollView>().verticalScroller.worldBound;
            Assert.LessOrEqual(dragger.worldBound.yMax, bar.yMax + 0.5f, "at the end, and inside the bar");

            Call("ClearConsole");
            yield return Settle();
            VisualElement empty = List.Q(className: "unity-collection-view__empty-label") ?? List.Q(className: "unity-list-view__empty-label");
            Assert.IsTrue(empty == null || !IsShown(empty), "List is empty");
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
            Assert.GreaterOrEqual(button.layout.height, Get<Button>("_memberButton").layout.height - 0.5f, "no smaller than the toolbar's");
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

            Call("ForceRefresh"); // now in the list, so reaching the bottom brings nothing new. 已在列表里，滚到底部时没有新内容。
            scroll.verticalScroller.value = scroll.verticalScroller.highValue;
            yield return Settle();
            scroll.verticalScroller.value = 0;
            yield return Settle();
            Assert.IsFalse(IsShown(button), "seen at the bottom");

            Call("ClearConsole");
            yield return Settle();
            Assert.IsFalse(IsShown(button));
        }
    }
}

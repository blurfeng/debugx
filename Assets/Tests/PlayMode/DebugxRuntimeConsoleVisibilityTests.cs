using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DebugxLog.Console;
using DebugxLog.Console.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // P3-2: SetVisible, IsVisible and VisibilityChanged. The consoles here are the real ones SetVisible creates, but with
    // their own prefs keys, so the user's toolbar settings are not touched.
    // P3-2：SetVisible、IsVisible 与 VisibilityChanged。这里的 Console 由 SetVisible 真正创建，但偏好用自己的键前缀，不碰用户的工具栏设置。
    public class DebugxRuntimeConsoleVisibilityTests
    {
        private const BindingFlags StaticFlags = BindingFlags.NonPublic | BindingFlags.Static;
        private const string TestPrefix = "Debugx.Tests.Visibility.";

        private static readonly string[] PrefKeys =
        {
            "ShowLog", "ShowWarning", "ShowError", "OnlyDebugx", "SearchRegex", "SearchMatchCase", "SearchStack",
            "ShowTimestamp", "Maximized", "NetTagMode", "Collapse", "HiddenMembers", "DetailHeight", "PanelX", "PanelY", "PanelWidth", "PanelHeight",
        };

        // Put back afterwards. "VisibilityChanged" is the event's own field. 测完放回。"VisibilityChanged" 是事件自己的字段。
        private static readonly string[] SavedFields =
        {
            "PrefPrefix", "PanelSettingsResource", "LegacyPanelSettingsResource", "_missingWarned", "_openRequested",
            "VisibilityChanged",
        };

        private readonly Dictionary<string, object> _saved = new Dictionary<string, object>();
        private readonly List<bool> _events = new List<bool>();

        private static FieldInfo Static(string name)
        {
            FieldInfo f = typeof(DebugxRuntimeConsole).GetField(name, StaticFlags);
            Assert.IsNotNull(f, $"DebugxRuntimeConsole.{name} not found; update this test after renaming it.");
            return f;
        }

        private static void CallStatic(string name)
        {
            MethodInfo m = typeof(DebugxRuntimeConsole).GetMethod(name, StaticFlags);
            Assert.IsNotNull(m, $"DebugxRuntimeConsole.{name} not found; update this test after renaming it.");
            m.Invoke(null, null);
        }

        private static DebugxRuntimeConsole Console => Static("_instance").GetValue(null) as DebugxRuntimeConsole;

        private static int ConsoleCount => Resources.FindObjectsOfTypeAll<DebugxRuntimeConsole>().Length;

        private static bool PanelShown()
        {
            var panel = (VisualElement)typeof(DebugxRuntimeConsole)
                .GetField("_panelRoot", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Console);
            return panel != null && panel.panel != null && panel.resolvedStyle.display == DisplayStyle.Flex;
        }

        private static void DeletePrefs()
        {
            foreach (string key in PrefKeys) DebugxStaticData.PlayerPrefsDeleteKey(TestPrefix + key);
        }

        // Creating the UI and laying it out each take a frame or so. 建界面与布局各要一两帧。
        private static IEnumerator WaitForLayout()
        {
            for (int i = 0; i < 5; i++) yield return null;
        }

        private void AssertEvents(params bool[] expected)
        {
            CollectionAssert.AreEqual(expected, _events);
            _events.Clear();
        }

        [SetUp]
        public void SetUp()
        {
            Assume.That(Console == null, "the runtime Console is switched on in this machine's EditorPrefs, so one already exists");
            foreach (string name in SavedFields) _saved[name] = Static(name).GetValue(null);
            Static("PrefPrefix").SetValue(null, TestPrefix);
            Static("VisibilityChanged").SetValue(null, null);
            DeletePrefs();
            _events.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            if (_saved.Count == 0) return; // SetUp stopped at the assumption. SetUp 停在了前提检查。
            Static("VisibilityChanged").SetValue(null, null);
            if (Console != null) Object.DestroyImmediate(Console.gameObject);
            DeletePrefs();
            foreach (KeyValuePair<string, object> field in _saved) Static(field.Key).SetValue(null, field.Value);
            _saved.Clear();
        }

        // P3-3: the rules that put plain logs under a member come from the settings asset, now and when it is applied again.
        // P3-3：把普通日志归入成员的规则取自设置资源，创建时与重新应用设置时都会读。
        [Test]
        public void MemberRules_ComeFromTheSettingsAsset()
        {
            DebugxProjectSettingsAsset userAsset = DebugxProjectSettingsAsset.Instance;
            var asset = ScriptableObject.CreateInstance<DebugxProjectSettingsAsset>();
            DebugxProjectSettingsAsset.Instance = asset;
            try
            {
                const int normal = DebugxProjectSettings.NormalInfoKey;
                asset.memberRules = new[] { new DebugxMemberRuleAsset { type = DebugxMemberRuleType.TextStart, match = "rule-a", memberKey = normal } };
                DebugxRuntimeConsole.SetVisible(true);
                var store = (DebugxLogStore)typeof(DebugxRuntimeConsole)
                    .GetField("_store", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Console);
                int KeyOf(string text)
                {
                    Debug.Log(text);
                    store.Pump();
                    return store.Buffer[store.Buffer.Count - 1].MemberKey;
                }
                Assert.AreEqual(normal, KeyOf("rule-a"));
                Assert.AreEqual(DebugxLogEntry.UncategorizedKey, KeyOf("rule-b"));

                asset.memberRules[0].match = "rule-b";
                ((Action)typeof(DebugxProjectSettingsAsset).GetField("OnApplyTo", StaticFlags).GetValue(null)).Invoke();
                Assert.AreEqual(DebugxLogEntry.UncategorizedKey, KeyOf("rule-a"));
                Assert.AreEqual(normal, KeyOf("rule-b"));
            }
            finally
            {
                DebugxProjectSettingsAsset.Instance = userAsset;
                Object.DestroyImmediate(asset);
            }
        }

        [UnityTest]
        public IEnumerator SetVisible_CreatesTheConsoleOnce_AndRaisesOnlyRealChanges()
        {
            bool enabledPref = DebugxStaticData.RuntimeConsoleEnabled;
            DebugxRuntimeConsole.VisibilityChanged += visible =>
            {
                Assert.AreEqual(visible, DebugxRuntimeConsole.IsVisible);
                _events.Add(visible);
            };

            DebugxRuntimeConsole.SetVisible(false);
            Assert.AreEqual(0, ConsoleCount, "SetVisible(false) must not create a console");
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
            AssertEvents();

            DebugxRuntimeConsole.SetVisible(true);
            Assert.IsTrue(DebugxRuntimeConsole.IsVisible);
            DebugxRuntimeConsole.SetVisible(true);
            AssertEvents(true);
            Assert.AreEqual(enabledPref, DebugxStaticData.RuntimeConsoleEnabled);

            // What runs later when the game calls SetVisible this early. 游戏很早就调用 SetVisible 时，这两个会在之后执行。
            CallStatic("EarlyCapture");
            CallStatic("Bootstrap");
            Assert.AreEqual(1, ConsoleCount);
            Assert.IsNull(Static("_earlyStore").GetValue(null));

            yield return WaitForLayout();
            Assert.IsTrue(PanelShown());

            DebugxRuntimeConsole.SetVisible(false);
            DebugxRuntimeConsole.SetVisible(false);
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
            AssertEvents(false);
            yield return WaitForLayout();
            Assert.IsFalse(PanelShown());
        }

        [UnityTest]
        public IEnumerator DisablingOrDestroying_CountsAsClosing_AndEnablingBringsThePanelBack()
        {
            DebugxRuntimeConsole.VisibilityChanged += _events.Add;
            DebugxRuntimeConsole.SetVisible(true);
            yield return WaitForLayout();
            AssertEvents(true);
            GameObject go = Console.gameObject;

            go.SetActive(false);
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
            AssertEvents(false);

            go.SetActive(true);
            Assert.IsTrue(DebugxRuntimeConsole.IsVisible);
            AssertEvents(true);
            yield return WaitForLayout();
            Assert.IsTrue(PanelShown());

            // Asked for while disabled: takes effect once enabled. 停用期间的要求，启用后才生效。
            DebugxRuntimeConsole.SetVisible(false);
            AssertEvents(false);
            go.SetActive(false);
            DebugxRuntimeConsole.SetVisible(true);
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
            AssertEvents();
            go.SetActive(true);
            Assert.IsTrue(DebugxRuntimeConsole.IsVisible);
            AssertEvents(true);

            Object.Destroy(go);
            yield return null;
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
            AssertEvents(false);

            DebugxRuntimeConsole.SetVisible(true);
            Assert.IsTrue(DebugxRuntimeConsole.IsVisible, "a destroyed console is created again");
            AssertEvents(true);
            yield return WaitForLayout();
            Assert.IsTrue(PanelShown());

            // Nothing to close: no event. 本来就关着：不触发。
            DebugxRuntimeConsole.SetVisible(false);
            AssertEvents(false);
            Object.DestroyImmediate(Console.gameObject);
            AssertEvents();
        }

        [Test]
        public void ThrowingSubscriber_IsLogged_AndTheOthersStillHear()
        {
            DebugxRuntimeConsole.VisibilityChanged += visible => throw new InvalidOperationException("probe " + visible);
            DebugxRuntimeConsole.VisibilityChanged += _events.Add;

            LogAssert.Expect(LogType.Exception, new Regex("probe True"));
            DebugxRuntimeConsole.SetVisible(true);
            LogAssert.Expect(LogType.Exception, new Regex("probe False"));
            DebugxRuntimeConsole.SetVisible(false);
            AssertEvents(true, false);
        }

        [Test]
        public void SubscriberCallingSetVisible_LeavesNobodyWithAnOldState()
        {
            Action<bool> closeAgain = visible => { if (visible) DebugxRuntimeConsole.SetVisible(false); };
            DebugxRuntimeConsole.VisibilityChanged += closeAgain;
            DebugxRuntimeConsole.VisibilityChanged += _events.Add;
            DebugxRuntimeConsole.SetVisible(true);
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
            AssertEvents(true, false);

            // Undoes every change: must end, with everyone told the final state. 每次都改回去：必须能结束，且所有人都收到最后的状态。
            DebugxRuntimeConsole.VisibilityChanged -= closeAgain;
            Action<bool> undo = visible => DebugxRuntimeConsole.SetVisible(!visible);
            DebugxRuntimeConsole.VisibilityChanged += undo;
            LogAssert.Expect(LogType.Warning, new Regex("SetVisible ignored"));
            DebugxRuntimeConsole.SetVisible(true);
            Assert.IsTrue(DebugxRuntimeConsole.IsVisible, "ends on what was asked for");
            AssertEvents(true, false, true, false, true);

            // And works as usual afterwards. 之后照常工作。
            DebugxRuntimeConsole.VisibilityChanged -= undo;
            DebugxRuntimeConsole.SetVisible(false);
            AssertEvents(false);
        }

        [Test]
        public void WithoutPanelSettings_StaysClosed_AndWarnsOnce()
        {
            Static("PanelSettingsResource").SetValue(null, "Debugx/NoSuchAsset");
            Static("LegacyPanelSettingsResource").SetValue(null, "NoSuchAsset");
            Static("_missingWarned").SetValue(null, false);
            DebugxRuntimeConsole.VisibilityChanged += _events.Add;
            var logs = new List<string>();
            Application.LogCallback collect = (message, stack, type) => logs.Add(message);
            Application.logMessageReceived += collect;
            try
            {
                for (int i = 0; i < 3; i++) DebugxRuntimeConsole.SetVisible(true);
            }
            finally
            {
                Application.logMessageReceived -= collect;
            }

            Assert.AreEqual(0, ConsoleCount);
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
            AssertEvents();
            Assert.AreEqual(1, logs.Count(message => message.Contains("PanelSettings")), string.Join("\n", logs));
        }

        // A 2022.3 player destroys a console created before BeforeSceneLoad when it loads the first scene.
        // 2022.3 的打包版加载首个场景时，会销毁早于 BeforeSceneLoad 创建的 Console。
        [Test]
        public void ConsoleLostBeforeTheFirstScene_IsOpenedAgain_UnlessClosedMeanwhile()
        {
            DebugxRuntimeConsole.SetVisible(true);
            Object.DestroyImmediate(Console.gameObject);
            CallStatic("EarlyCapture");
            Assert.IsTrue(DebugxRuntimeConsole.IsVisible);
            Assert.AreEqual(1, ConsoleCount);

            DebugxRuntimeConsole.SetVisible(false);
            Object.DestroyImmediate(Console.gameObject);
            CallStatic("EarlyCapture");
            Assert.IsFalse(DebugxRuntimeConsole.IsVisible);
        }

        // Without a domain reload the next Play starts with the last one's statics. 不重载域时，下一次 Play 会带着上一次的静态字段开始。
        [Test]
        public void NextPlay_StartsWithoutTheOldSubscribers()
        {
            DebugxRuntimeConsole.VisibilityChanged += _events.Add;
            CallStatic("ResetVisibilityState");
            DebugxRuntimeConsole.SetVisible(true);
            AssertEvents();
        }
    }
}

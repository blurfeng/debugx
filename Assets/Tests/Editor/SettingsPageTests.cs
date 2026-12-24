using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // P4-7: the two settings pages. They work on a settings asset made here, with Auto Save off (saving would write the
    // project's DebugxLogger.cs) and the preferences under a prefix of the test's own.
    // P4-7：两个设置页。用的是这里新建的设置资源，关着自动保存（保存会写工程的 DebugxLogger.cs），偏好存在测试自己的前缀下。
    public class SettingsPageTests : ConsoleWindowTestBase
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        private const string EnableDic = "DebugxStaticData.MemberEnableDefaultDic", LevelDic = "DebugxStaticData.MemberMinLevelDefaultDic";

        private static Type Editor(string name) => typeof(DebugxConsoleWindow).Assembly.GetType("DebugxLog.Editor." + name, true);
        private static readonly Type Project = Editor("DebugxProjectSettingsProvider");
        private static readonly Type Preferences = Editor("DebugxPreferencesProvider");
        private static readonly Type Switches = Editor("DebugxSwitches");
        private static readonly Type Generator = Editor("DebugxLoggerCodeGenerator");

        private static object Call(Type type, string method, params object[] args)
        {
            MethodInfo m = type.GetMethod(method, Any);
            Assert.IsNotNull(m, $"{type.Name}.{method} not found; update this test after renaming it.");
            return m.Invoke(null, args);
        }

        private static FieldInfo Field(Type type, string name)
        {
            FieldInfo f = type.GetField(name, Any);
            Assert.IsNotNull(f, $"{type.Name}.{name} not found; update this test after renaming it.");
            return f;
        }

        private static int Selected => (int)Field(Project, "_selected").GetValue(null);

        private DebugxProjectSettingsAsset _asset;
        private readonly List<Action> _restore = new List<Action>();
        private PageWindow _window;

        private void Swap(Type type, string field, object value)
        {
            FieldInfo f = Field(type, field);
            object before = f.GetValue(null);
            _restore.Add(() => f.SetValue(null, before));
            f.SetValue(null, value);
        }

        [SetUp]
        public void SetUp()
        {
            string prefix = PersistKey + ".";
            Swap(typeof(DebugxStaticData), "_editorKeyPrefix", prefix);
            // The built-in values, so nothing is looked up in the project's PlayerPrefs. 内置的值，这样就不会去读工程的 PlayerPrefs。
            var ints = (Dictionary<string, int>)Field(typeof(DebugxStaticData), "_editorIntCache").GetValue(null);
            var intsBefore = new Dictionary<string, int>(ints);
            ints.Clear();
            foreach ((string key, bool on) in new[]
                     {
                         ("EnableLogDefault", true), ("EnableLogMemberDefault", true), ("AllowUnregisteredMember", true), ("LogOutput", false),
                         ("EnableLogStackTrace", false), ("EnableWarningStackTrace", false), ("EnableErrorStackTrace", true),
                         ("RecordAllNonDebugxLogs", false),
                     }) ints["DebugxStaticData." + key] = on ? 1 : 2;
            ints["DebugxStaticData.LogThisKeyMemberOnlyDefault"] = 0;
            _restore.Add(() =>
            {
                foreach (string key in ints.Keys)
                    if (EditorPrefs.HasKey(prefix + key)) EditorPrefs.DeleteKey(prefix + key);
                ints.Clear();
                foreach (KeyValuePair<string, int> pair in intsBefore) ints[pair.Key] = pair.Value;
            });
            foreach (string key in new[] { EnableDic, LevelDic })
            {
                // Reverting also deletes an older version's copy in PlayerPrefs. 还原时还会删掉旧版本留在 PlayerPrefs 里的那份。
                string old = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
                _restore.Add(() =>
                {
                    if (EditorPrefs.HasKey(prefix + key)) EditorPrefs.DeleteKey(prefix + key);
                    if (old != null) PlayerPrefs.SetString(key, old);
                });
            }
            Swap(typeof(DebugxStaticData), "_memberEnableDefaultDicPrefs", new Dictionary<int, bool>());
            Swap(typeof(DebugxStaticData), "_memberMinLevelDefaultDicPrefs", new Dictionary<int, DebugxLogLevel>());

            Swap(Editor("DebugxStaticDataEditor"), "_autoSaveByte", (byte)2);
            Swap(Project, "_assetIsDirty", false);
            Swap(Project, "_selected", -1);
            Swap(Project, "_search", "");
            Swap(Project, "_focusName", false);
            Swap(Project, "_memberRules", null);
            Call(Project, "DebugxProjectSettingsProviderCreate");
            Call(Preferences, "DebugxPreferencesProviderCreate");

            DebugxProjectSettingsAsset before = DebugxProjectSettingsAsset.Instance;
            _asset = ScriptableObject.CreateInstance<DebugxProjectSettingsAsset>();
            _asset.hideFlags = HideFlags.DontSave;
            _asset.ResetMembers();
            _asset.customMemberAssets = new[] { Named(1, "A"), Named(2, "B"), Named(3, "C") };
            _asset.memberRules = new DebugxMemberRuleAsset[0];
            // Nulls in fresh strings would count as a change once the undo has serialized them. 新字符串里的 null 经撤销序列化后会变成空串。
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(_asset), _asset);
            EditorUtility.ClearDirty(_asset);
            DebugxProjectSettingsAsset.Instance = _asset;
            _restore.Insert(0, () => DebugxProjectSettingsAsset.Instance = before); // last, see TearDown. 最后执行，见 TearDown。
        }

        [TearDown]
        public void TearDown()
        {
            Close(_window);
            Undo.ClearUndo(_asset);
            for (int i = _restore.Count - 1; i >= 0; i--) _restore[i]();
            _restore.Clear();
            Object.DestroyImmediate(_asset);
            if (DebugxProjectSettingsAsset.Instance) DebugxProjectSettingsAsset.Instance.ApplyTo(DebugxProjectSettings.Instance);
        }

        private static DebugxMemberInfoAsset Named(int key, string name) =>
            new DebugxMemberInfoAsset(key) { signature = name, color = Color.HSVToRGB(key / 10f, 0.15f, 0.95f) };

        private string[] Names => _asset.customMemberAssets.Select(m => m.signature).ToArray();
        private int[] Keys => _asset.customMemberAssets.Select(m => m.key).ToArray();
        private string Code => (string)Call(Generator, "BuildClass", _asset);
        private string Json => EditorJsonUtility.ToJson(_asset);

        private void AssertUndone(string before)
        {
            Undo.FlushUndoRecordObjects();
            string after = Json;
            Assert.AreNotEqual(before, after);
            Undo.PerformUndo();
            Assert.AreEqual(before, Json, "undo");
            Undo.PerformRedo();
            Assert.AreEqual(after, Json, "redo");
        }

        private string Step()
        {
            Undo.IncrementCurrentGroup();
            return Json;
        }

        // ---------- The members 成员 ----------

        [Test]
        public void AddingAMember_SelectsIt_AndGivesItMethods()
        {
            string before = Step();
            Call(Project, "AddMember");
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, Keys);
            Assert.AreEqual(5, Selected);
            StringAssert.Contains("void LogMember4(", Code);
            Assert.IsTrue((bool)Field(Project, "_assetIsDirty").GetValue(null), "not saved yet");
            AssertUndone(before);
        }

        [Test]
        public void RenamingAMember_RenamesItsMethods_AndNeverRepeatsAName()
        {
            string before = Step();
            Call(Project, "RenameMember", 3, "Net Work");
            CollectionAssert.AreEqual(new[] { "A", "Net Work", "C" }, Names);
            StringAssert.Contains("void LogNetWork(", Code);
            StringAssert.DoesNotContain("void LogB(", Code);
            AssertUndone(before);
            Call(Project, "RenameMember", 4, "A");
            CollectionAssert.AreEqual(new[] { "A", "Net Work", "A1" }, Names);
        }

        [Test]
        public void ChangingAKey_TakesTheRulesAlong_AndNeverRepeatsAKey()
        {
            _asset.memberRules = new[] { new DebugxMemberRuleAsset { match = "x", memberKey = 2 }, new DebugxMemberRuleAsset { match = "y", memberKey = 1 } };
            string before = Step();
            Call(Project, "ChangeKey", 3, 20);
            CollectionAssert.AreEqual(new[] { 1, 20, 3 }, Keys);
            CollectionAssert.AreEqual(new[] { 20, 1 }, _asset.memberRules.Select(r => r.memberKey));
            StringAssert.Contains("Debugx.Log(20, message", Code);
            AssertUndone(before);
            Call(Project, "ChangeKey", 2, 3); // taken: a new one. 已被占用：换一个新的。
            CollectionAssert.AreEqual(new[] { 21, 20, 3 }, Keys);
            CollectionAssert.AreEqual(new[] { 20, 21 }, _asset.memberRules.Select(r => r.memberKey));

            _asset.customMemberAssets[2].key = 20; // as a merge can leave it. 合并分支后可能这样。
            Call(Project, "ChangeKey", 4, 30);
            CollectionAssert.AreEqual(new[] { 21, 20, 30 }, Keys);
            CollectionAssert.AreEqual(new[] { 20, 21 }, _asset.memberRules.Select(r => r.memberKey), "the rules may be the other one's");
        }

        // Every script reload brings DebugxLogger up to date, but not to members that were never saved.
        // 每次重载脚本都会更新 DebugxLogger，但不能按没保存的成员来。
        [Test]
        public void ScriptReload_LeavesUnsavedMembersOutOfTheCode()
        {
            string file = (string)Field(Generator, "DebugxClassPath").GetRawConstantValue(), before = System.IO.File.ReadAllText(file);
            EditorUtility.SetDirty(_asset);
            Call(Generator, "GenerateOnEditorLoad");
            Assert.AreEqual(before, System.IO.File.ReadAllText(file));
        }

        [Test]
        public void DeletingAMember_LetsGoOfTheSelection()
        {
            Call(Project, "Select", 3);
            string before = Step();
            Call(Project, "DeleteMember", 3);
            CollectionAssert.AreEqual(new[] { "A", "C" }, Names);
            Assert.AreEqual(-1, Selected, "the row below must not become the edited member");
            StringAssert.DoesNotContain("void LogB(", Code);
            AssertUndone(before);
        }

        [Test]
        public void MovingAMember_MovesTheSelectionAndTheCode()
        {
            string before = Step();
            Call(Project, "MoveMember", 0, 2);
            CollectionAssert.AreEqual(new[] { "B", "C", "A" }, Names);
            CollectionAssert.AreEqual(new[] { 2, 3, 1 }, Keys);
            Assert.AreEqual(4, Selected);
            Assert.Less(Code.IndexOf("void LogC(", StringComparison.Ordinal), Code.IndexOf("void LogA(", StringComparison.Ordinal));
            AssertUndone(before);
        }

        [Test]
        public void Moving_IsOnlyAskedAbout_WhenItRenamesMethods()
        {
            Assert.IsNull(Call(Project, "MethodChanges", 0, 2));
            // Both give LogNetWork; the later one gets _2. 两个都得到 LogNetWork，后面的加 _2。
            _asset.customMemberAssets = new[] { Named(1, "Net Work"), Named(2, "B"), Named(3, "Net-Work") };
            Assert.IsNull(Call(Project, "MethodChanges", 1, 0), "their order stays");
            string changes = (string)Call(Project, "MethodChanges", 0, 2);
            StringAssert.Contains("Net-Work: LogNetWork_2 → LogNetWork", changes);
            StringAssert.Contains("Net Work: LogNetWork → LogNetWork_2", changes);
            StringAssert.DoesNotContain("LogB", changes);
            Call(Project, "MoveMember", 0, 2);
            StringAssert.Contains("const int @NetWork = 3;", Code);
            StringAssert.Contains("const int @NetWork_2 = 1;", Code);
        }

        [Test]
        public void Selection_FollowsItsMember_ThroughUndo()
        {
            Step();
            Call(Project, "DeleteMember", 2);
            Undo.FlushUndoRecordObjects();
            Call(Project, "Select", 3); // C, now where B was. C，现在在 B 原来的位置。
            Undo.PerformUndo();
            Call(Project, "KeepSelection");
            Assert.AreEqual(4, Selected);
            Call(Project, "MoveMember", 2, 0);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Call(Project, "KeepSelection");
            Assert.AreEqual(4, Selected);
        }

        [Test]
        public void Resets_TouchWhatTheirMenuSays()
        {
            _asset.enableLogDefault = false;
            _asset.logThisKeyMemberOnlyDefault = 2;
            _asset.logOutput = true;
            _asset.customMemberAssets[0].enableDefault = false;
            _asset.customMemberAssets[0].minLevelDefault = DebugxLogLevel.Error;
            _asset.customMemberAssets[0].logSignature = false;
            string changed = Json;

            Call(Project, "ResetProjectSettingsMembers");
            Assert.IsTrue(_asset.customMemberAssets[0].enableDefault && _asset.customMemberAssets[0].logSignature);
            Assert.AreEqual(DebugxLogLevel.Log, _asset.customMemberAssets[0].minLevelDefault);
            Assert.IsTrue(_asset.logOutput, "only the members");

            EditorJsonUtility.FromJsonOverwrite(changed, _asset);
            Call(Project, "ResetProjectSettings");
            Assert.IsTrue(_asset.enableLogDefault && !_asset.logOutput && _asset.customMemberAssets[0].enableDefault);
            Assert.AreEqual(0, _asset.logThisKeyMemberOnlyDefault);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, Names);
        }

        [Test]
        public void Rules_AreCheckedOnceFilledIn()
        {
            foreach ((string match, int key, int type, bool broken) in new[]
                     {
                         ("", 1, 0, false), ("", 99, 0, false), // still being filled in. 还没填完。
                         ("x", 1, 0, false), ("x", 99, 0, true), (" ", 1, 0, false), (" ", 1, 1, true),
                     })
            {
                _asset.memberRules = new[] { new DebugxMemberRuleAsset { match = match, memberKey = key, type = (DebugxMemberRuleType)type } };
                SerializedProperty rule = new SerializedObject(_asset).FindProperty("memberRules").GetArrayElementAtIndex(0);
                Assert.AreEqual(broken, Call(Project, "RuleIsBroken", rule), $"\"{match}\" {key} {type}");
            }
        }

        // ---------- Preferences against the project 与项目比较 ----------

        private static int Differences => (int)Call(Preferences, "CountDifferences");

        [Test]
        public void Differences_CompareWithTheAsset()
        {
            Assert.AreEqual(0, Differences);
            _asset.logOutput = true; // the project changes, the user did nothing. 项目变了，用户没动过。
            Assert.AreEqual(1, Differences);
            DebugxStaticData.EnableWarningStackTracePrefs = DebugxStaticData.EnableLogStackTracePrefs = true; // one row. 同一行。
            Assert.AreEqual(2, Differences);
            Call(Preferences, "SetPrint", 1, true); // the same as the project. 与项目相同。
            Assert.AreEqual(2, Differences);
            Call(Preferences, "SetPrint", 1, false);
            Call(Preferences, "SetLevel", 1, DebugxLogLevel.Error); // one member. 同一个成员。
            Call(Preferences, "SetLevel", 2, DebugxLogLevel.Error);
            Assert.AreEqual(4, Differences);
            Assert.IsFalse(DebugxProjectSettings.Instance.members.Single(m => m.key == 1).enableDefault, "applied");
        }

        [Test]
        public void RevertingAMember_FollowsTheProjectAgain()
        {
            Call(Preferences, "SetPrint", 1, false);
            Call(Preferences, "SetPrint", 2, false);
            Call(Preferences, "SetLevel", 1, DebugxLogLevel.Error);
            Call(Preferences, "RevertMember", 1);
            Assert.IsFalse(DebugxStaticData.MemberEnableDefaultDicPrefs.ContainsKey(1) || DebugxStaticData.MemberMinLevelDefaultDicPrefs.ContainsKey(1));
            Assert.AreEqual(1, Differences, "the other member keeps its own");
            _asset.customMemberAssets[0].enableDefault = false;
            Call(Editor("DebugxMembers"), "Changed");
            Assert.AreEqual(1, Differences, "follows the project");
        }

        [Test]
        public void RevertingASwitch_TakesTheProjectsValue_AndLeavesTheOthers()
        {
            _asset.logThisKeyMemberOnlyDefault = 3;
            _asset.enableErrorStackTrace = false;
            object mine = Call(Switches, "Mine"), project = Call(Switches, "Of", _asset);
            Type row = Switches.GetNestedType("Row", Any);
            foreach (object value in Enum.GetValues(row))
            {
                bool differs = (bool)Switches.GetMethod("Differs", Any).Invoke(mine, new[] { value, project });
                Assert.AreEqual(value.ToString() == "OnlyKey" || value.ToString() == "StackTraces", differs, value.ToString());
                Switches.GetMethod("Take", Any).Invoke(mine, new[] { value, project });
                Assert.IsFalse((bool)Switches.GetMethod("Differs", Any).Invoke(mine, new[] { value, project }), value.ToString());
            }
        }

        [Test]
        public void RevertAll_LeavesNoDifference_AndNoMemberRecords()
        {
            _asset.enableLogDefault = false;
            _asset.logThisKeyMemberOnlyDefault = 2;
            DebugxStaticData.LogOutputPrefs = true;
            Call(Preferences, "SetPrintAll", false);
            Call(Preferences, "SetLevel", -1, DebugxLogLevel.Warning);
            Assert.AreEqual(8, Differences);
            Call(Preferences, "RevertAll");
            Assert.AreEqual(0, Differences);
            Assert.IsFalse(DebugxStaticData.EnableLogDefaultPrefs);
            Assert.AreEqual(2, DebugxStaticData.LogThisKeyMemberOnlyDefaultPrefs);
            Assert.IsEmpty(DebugxStaticData.MemberEnableDefaultDicPrefs);
            Assert.IsEmpty(DebugxStaticData.MemberMinLevelDefaultDicPrefs);
        }

        // ---------- The pages 页面 ----------

        private sealed class PageWindow : EditorWindow { }

        private IMGUIContainer _page;
        private Exception _thrown;

        private void Open(Type page, EventType first = EventType.KeyUp)
        {
            LogAssert.ignoreFailingMessages = true; // batch mode logs errors for shown windows. 批处理模式下显示窗口会报错。
            var draw = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), page.GetMethod("Draw", Any));
            var titleBar = (Action)Delegate.CreateDelegate(typeof(Action), page.GetMethod("DrawTitleBar", Any));
            _window = ScriptableObject.CreateInstance<PageWindow>();
            _window.Show();
            _page = new IMGUIContainer(() =>
            {
                try
                {
                    // One layout for both, as in the settings window. 与设置窗口一样，两者在同一次布局里。
                    GUILayout.BeginHorizontal();
                    titleBar();
                    GUILayout.EndHorizontal();
                    draw("");
                }
                catch (Exception e) when (!(e is ExitGUIException)) { _thrown = e; }
            });
            _window.rootVisualElement.Add(_page);
            Draw(first);
        }

        // Without a graphics device a window never calls OnGUI, so the page's container is handed an event: a key nobody
        // handles. Clicks don't work this way; Tools~/ui-shots checks those.
        // 没有图形设备时窗口不会调用 OnGUI，所以直接给页面的容器一个事件：一个没人处理的按键。点击不能这样测，由 Tools~/ui-shots 检查。
        private void Draw(EventType type = EventType.KeyUp)
        {
            MethodInfo handle = typeof(IMGUIContainer).GetMethod("HandleIMGUIEvent", Any, null, new[] { typeof(Event), typeof(bool) }, null);
            Assert.IsNotNull(handle, "IMGUIContainer.HandleIMGUIEvent not found in this Unity version.");
            handle.Invoke(_page, new object[] { new Event { type = type, keyCode = KeyCode.F15 }, true });
            Assert.IsNull(_thrown);
        }

        // The page's width is only known once the title bar has been drawn. Unity reports a mismatch only while repainting.
        // 页面宽度要等标题栏画完才知道。对不上时，Unity 只在重绘时报错。
        [Test]
        public void FirstDrawAfterAReload_IsTheSameInEveryPass()
        {
            foreach (Type page in new[] { Project, Preferences })
            {
                Swap(page, "_width", Activator.CreateInstance(Field(page, "_width").FieldType));
                Open(page, EventType.Repaint);
                Close(_window);
            }
        }

        // 3.0.0 wrote neither memberRules nor minLevelDefault. 3.0.0 的资源里没有 memberRules 与 minLevelDefault。
        [Test]
        public void OpeningThePages_LeavesAnOldAssetAsItIs()
        {
            _asset.memberRules = null;
            _asset.lastIssuedMemberKey = 7;
            string before = Json;
            EditorUtility.ClearDirty(_asset);
            Open(Project);
            Call(Project, "Select", 2);
            Draw();
            Close(_window);
            Open(Preferences);
            Assert.AreEqual(before.Replace("\"memberRules\":[]", ""), Json.Replace("\"memberRules\":[]", ""));
            Assert.IsFalse(EditorUtility.IsDirty(_asset));
            Assert.IsFalse((bool)Field(Project, "_assetIsDirty").GetValue(null));
        }

        // A name still being typed is committed at the end of the event, so nothing may select another member before that.
        // 还在输入的名称要到事件结束时才提交，所以在那之前不能换成别的成员。
        [UnityTest]
        public IEnumerator ButtonsAct_OnlyAfterTheEvent()
        {
            Call(Project, "Select", 2);
            Call(Project, "AfterCommit", (Action)(() => Call(Project, "Select", 4)));
            Assert.AreEqual(2, Selected);
            Assert.AreEqual(0, GUIUtility.keyboardControl, "the field lets go of the keyboard, which commits it");
            for (int i = 0; i < 100 && Selected != 4; i++) yield return null;
            Assert.AreEqual(4, Selected);
        }

        [UnityTest]
        public IEnumerator Dropping_MovesTheMember_AndSearchingTurnsDraggingOff()
        {
            Open(Project);
            var list = (ReorderableList)Field(Project, "_customList").GetValue(null);
            Assert.IsTrue(list.draggable);
            list.onReorderCallbackWithDetails(list, 0, 2);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, Names, "asks first if it has to");
            for (int i = 0; i < 100 && Names[0] == "A"; i++) yield return null;
            CollectionAssert.AreEqual(new[] { "B", "C", "A" }, Names);
            Assert.AreEqual(4, Selected);
            Draw();
            Assert.AreEqual(2, list.index, "the moved row stays highlighted");

            Field(Project, "_search").SetValue(null, "b");
            Draw();
            Assert.IsFalse(list.draggable);
            Assert.AreEqual(1, list.count);
        }

        [Test]
        public void SettingsSearch_FindsThePages()
        {
            foreach ((Type page, string text, bool found) in new[]
                     {
                         (Project, "member", true), (Project, "成员", true), (Project, "minLevelDefault", true), (Project, "logOutput", true),
                         (Preferences, "member", true), (Preferences, "日志文件", true), (Preferences, "gravity", false),
                     })
                Assert.AreEqual(found, ((SettingsProvider)Field(page, "_settingsProvider").GetValue(null)).HasSearchInterest(text), text);
        }
    }
}

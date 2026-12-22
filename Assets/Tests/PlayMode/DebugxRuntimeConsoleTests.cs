using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using DebugxLog.Console;
using DebugxLog.Console.Runtime;
using DebugxLog.Tools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // The in-game Console's static state: a copy added by hand (appendix A6) and Bootstrap when switched off (audit item 5).
    // The real console is created only when the runtime Console is enabled in the machine-wide EditorPrefs, so these tests
    // drive the private fields by reflection instead of relying on it.
    // 游戏内 Console 的静态状态：手动添加的副本（附录 A6）、关闭时的 Bootstrap（审查第 5 条）。真正的 Console 只在整台机器共用的
    // EditorPrefs 里开启了运行时 Console 时才创建，故这些测试经反射驱动私有字段，而不依赖它。
    public class DebugxRuntimeConsoleTests
    {
        private const BindingFlags StaticFlags = BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags InstanceFlags = BindingFlags.NonPublic | BindingFlags.Instance;

        private static FieldInfo Field(string name, BindingFlags flags)
        {
            FieldInfo f = typeof(DebugxRuntimeConsole).GetField(name, flags);
            Assert.IsNotNull(f, $"DebugxRuntimeConsole.{name} not found; update this test after renaming it.");
            return f;
        }

        [UnityTest]
        public IEnumerator HandAddedCopy_DisablesItself_AndLeavesTheAutoConsoleAlone()
        {
            FieldInfo instanceField = Field("_instance", StaticFlags);
            FieldInfo earlyField = Field("_earlyStore", StaticFlags);
            FieldInfo storeField = Field("_store", InstanceFlags);

            object autoConsole = instanceField.GetValue(null);
            object early = earlyField.GetValue(null);
            // Stand in for a pending early capture, so the test also shows the copy doesn't take it over. Never started.
            // 充当一份待交接的提前采集，以便同时验证副本不会接管它。不启动。
            bool placedProbe = early == null;
            if (placedProbe)
            {
                early = new DebugxLogStore(16);
                earlyField.SetValue(null, early);
            }

            var go = new GameObject("HandAddedRuntimeConsole");
            try
            {
                LogAssert.Expect(LogType.Warning, new Regex("DebugxRuntimeConsole is created automatically"));
                var copy = go.AddComponent<DebugxRuntimeConsole>();
                yield return null;

                Assert.IsFalse(copy.enabled, "the hand-added copy must switch itself off");
                Assert.IsNull(storeField.GetValue(copy), "the hand-added copy must not start collecting");
                Assert.AreSame(autoConsole, instanceField.GetValue(null), "the auto-created console must stay the instance");
                Assert.AreSame(early, earlyField.GetValue(null), "the copy must not take over the early-capture store");

                var auto = autoConsole as DebugxRuntimeConsole;
                if (auto != null)
                {
                    Assert.IsTrue(auto.enabled, "the auto-created console must stay enabled");
                    Assert.IsNotNull(storeField.GetValue(auto), "the auto-created console must keep its store");
                }
            }
            finally
            {
                Object.Destroy(go);
                if (placedProbe) earlyField.SetValue(null, null);
            }

            yield return null;
        }

        // Item 5: switched off after the early capture started, Bootstrap releases that capture.
        // 第 5 条：提前采集开始后被关掉时，Bootstrap 会释放这份采集。
        [Test]
        public void Bootstrap_SwitchedOff_ReleasesEarlyCapture()
        {
            Assume.That(!DebugxStaticData.RuntimeConsoleEnabled,
                "the runtime Console is switched on in this machine's EditorPrefs, so Bootstrap would create a console");
            FieldInfo instanceField = Field("_instance", StaticFlags);
            FieldInfo earlyField = Field("_earlyStore", StaticFlags);
            Assume.That(instanceField.GetValue(null), Is.Null, "a runtime console already exists");
            MethodInfo bootstrap = typeof(DebugxRuntimeConsole).GetMethod("Bootstrap", StaticFlags);
            Assert.IsNotNull(bootstrap, "DebugxRuntimeConsole.Bootstrap not found; update this test after renaming it.");

            var store = new DebugxLogStore(16);
            store.Start();
            earlyField.SetValue(null, store);
            try
            {
                bootstrap.Invoke(null, null);

                Assert.IsNull(earlyField.GetValue(null), "the early-capture store must be released");
                Debug.Log("probe-after-release");
                store.Pump();
                Assert.AreEqual(0, store.Buffer.Count, "the released store must no longer collect");
            }
            finally
            {
                store.Stop();
                earlyField.SetValue(null, null);
            }
        }

        // The settings popup shows the log folder and its copy button only while a log file is being written.
        // 设置弹层只在正在写日志文件时显示日志目录与复制按钮。
        [Test]
        public void SettingsPopup_ShowsTheLogFolder_OnlyWhileRecording()
        {
            Assume.That(!LogOutput.IsRecording, "file output is switched on in this machine's EditorPrefs, so a recording is running");
            MethodInfo rebuild = typeof(DebugxRuntimeConsole).GetMethod("RebuildSourceList", InstanceFlags);
            Assert.IsNotNull(rebuild, "DebugxRuntimeConsole.RebuildSourceList not found; update this test after renaming it.");

            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            bool logOutput = settings.logOutput;
            string previousDirectory = LogOutput.DirectoryPath;
            string directory = Path.Combine(Path.GetTempPath(), "DebugxRuntimeConsoleTests_" + Guid.NewGuid().ToString("N"));
            var go = new GameObject("SettingsPopupProbe");
            go.SetActive(false); // Awake must not run: only the list builder is needed. 不让 Awake 执行：只用到列表的构建方法。
            try
            {
                var console = go.AddComponent<DebugxRuntimeConsole>();
                var list = new VisualElement();
                Field("_sourceListContainer", InstanceFlags).SetValue(console, list);
                LogOutput.DirectoryPath = directory;

                rebuild.Invoke(console, null);
                StringAssert.DoesNotContain(Path.GetFileName(directory), list.Q<Label>("log-files-path").text);
                Assert.IsNull(list.Q<Button>("log-files-copy"));

                settings.logOutput = true;
                LogOutput.RecordStart();
                rebuild.Invoke(console, null);
                Assert.AreEqual(directory, list.Q<Label>("log-files-path").text);
                Assert.IsFalse(list.Q<Label>("log-files-path").parseEscapeSequences);
                Assert.IsNotNull(list.Q<Button>("log-files-copy"));
            }
            finally
            {
                LogOutput.RecordOver();
                settings.logOutput = logOutput;
                LogOutput.DirectoryPath = previousDirectory;
                Object.DestroyImmediate(go);
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        // Labels on 2022.3 show "\n" and "\t" in the text as line breaks and tabs unless told not to: a log may hold "C:\new\temp".
        // 2022.3 的 Label 默认把文本里的 "\n"、"\t" 显示成换行和制表符，须关掉：日志里可能有 "C:\new\temp"。
        [Test]
        public void LabelsWithLogText_ShowBackslashesAsTheyAre()
        {
            var go = new GameObject("BackslashProbe");
            go.SetActive(false); // Awake must not run: only the builders are needed. 不让 Awake 执行：只用到各部分的构建方法。
            try
            {
                var console = go.AddComponent<DebugxRuntimeConsole>();
                object Call(string name, params object[] args)
                {
                    MethodInfo m = typeof(DebugxRuntimeConsole).GetMethod(name, InstanceFlags);
                    Assert.IsNotNull(m, $"DebugxRuntimeConsole.{name} not found; update this test after renaming it.");
                    return m.Invoke(console, args);
                }

                Field("_store", InstanceFlags).SetValue(console, new DebugxLogStore(16));
                const string text = @"C:\new\temp";
                var detail = (VisualElement)Call("BuildDetailPane");
                Call("UpdateDetail", new DebugxLogEntry(LogType.Log, text, text, text, 1, null, null, null,
                    NetTag.None, true, LogEntryCategory.Member, DateTime.Now, 1));
                List<Label> labels = detail.Query<Label>().ToList();
                Assert.AreEqual(2, labels.Count, "the message and one stack line");
                foreach (Label label in labels) Assert.AreEqual(text, label.text);

                labels.Add(((VisualElement)Call("MakeRow")).Q<Label>("msg"));
                labels.Add((Label)Call("BuildSearchHint"));
                Call("BuildListPane");
                labels.Add((Label)Field("_noResultsLabel", InstanceFlags).GetValue(console));
                foreach (Label label in labels) Assert.IsFalse(label.parseEscapeSequences, label.name + " \"" + label.text + "\"");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // P2-6: hits of different lengths are marked, and the hint is shown only while the regex isn't in use.
        // P2-6：长短不一的命中都有标记；提示只在正则没有生效时显示。
        [Test]
        public void Search_MarksRegexHits_AndHintsWhenTheRegexIsNotUsed()
        {
            var go = new GameObject("SearchProbe");
            go.SetActive(false); // Awake must not run: only the search row is needed. 不让 Awake 执行：只用到搜索行。
            try
            {
                var console = go.AddComponent<DebugxRuntimeConsole>();
                object Call(string name, params object[] args)
                {
                    MethodInfo m = typeof(DebugxRuntimeConsole).GetMethod(name, InstanceFlags);
                    Assert.IsNotNull(m, $"DebugxRuntimeConsole.{name} not found; update this test after renaming it.");
                    return m.Invoke(console, args);
                }

                var store = new DebugxLogStore(16);
                Field("_store", InstanceFlags).SetValue(console, store);
                Call("BuildSearchRow");
                var hint = (Label)Call("BuildSearchHint");
                void Search(string text)
                {
                    store.SetFilterCriteria(new LogFilterCriteria { Search = new SearchQuery { Text = text, UseRegex = true } });
                    Call("UpdateSearchState");
                }

                Search(@"\d+");
                Assert.AreEqual(DisplayStyle.None, hint.style.display.value);
                string open = "<mark=#" + ConsoleListUtil.SearchHighlightHex + ">";
                Assert.AreEqual($"<b>hp {open}7</mark> of</b> {open}120</mark>", Call("ApplySearchHighlight", "<b>hp 7 of</b> 120"));

                Search("(");
                Assert.AreEqual(DisplayStyle.Flex, hint.style.display.value);
                StringAssert.Contains(store.Filter.InvalidRegexMessage, hint.text);

                Search("^(a+)+$");
                Assert.AreEqual(DisplayStyle.None, hint.style.display.value);
                Call("ApplySearchHighlight", new string('a', 60) + "!");
                Call("UpdateSearchState");
                Assert.AreEqual(DisplayStyle.Flex, hint.style.display.value);
                StringAssert.Contains("too slow", hint.text);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}

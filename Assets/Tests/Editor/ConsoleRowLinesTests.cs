using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace DebugxLog.Tests
{
    // P3-4: several lines per row and the frame number column.
    // P3-4：每行显示多行与帧号列。
    public class ConsoleRowLinesTests : ConsoleWindowTestBase
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

        private DebugxConsoleWindow _window;
        private DebugxLogCollector _collector;

        [TearDown]
        public void TearDown()
        {
            _collector?.Stop();
            _collector = null;
            Close(_window);
        }

        private static object Static(string name, params object[] args)
        {
            MethodInfo m = typeof(DebugxConsoleWindow).GetMethod(name, PrivateStatic);
            Assert.IsNotNull(m, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return m.Invoke(null, args);
        }

        private static string LineText(string text, int lines) => (string)Static("LineText", text, lines);

        [Test]
        public void LineText_OneLine_IsTheSharedRowText()
        {
            const string text = "a\r\nb <color=#fff>c\nd</color>\n";
            Assert.AreEqual(ConsoleListUtil.RowText(text), LineText(text, 1));
        }

        [TestCase("a\nb\nc\nd", 3, "a\nb\nc…")]
        [TestCase("a\nb", 3, "a\nb")]
        [TestCase("a\nb\nc\n\n", 3, "a\nb\nc")]
        [TestCase("a\r\nb\r\nc", 2, "a \nb …")]
        [TestCase("\n\nc", 2, "\n…")]
        [TestCase("<color=#fff>a\nb\nc</color>", 2, "<color=#fff>a\nb…</color>")]
        [TestCase("<color=#fff>a\nb</color>", 3, "<color=#fff>a\nb</color>")]
        [TestCase("", 3, "")]
        [TestCase(null, 3, "")]
        public void LineText_KeepsTheFirstLines(string text, int lines, string expected) =>
            Assert.AreEqual(expected, LineText(text, lines));

        [Test]
        public void LineText_ALongFirstLine_DoesNotHideTheNextOne() =>
            StringAssert.EndsWith("\nsecond", LineText(new string('x', ConsoleTextUtil.RowTextMaxLength) + "\nsecond", 2));

        [Test]
        public void SearchHits_AreCutAtLineBreaks()
        {
            const string visible = "ab\ncd\n\nab";
            var segments = new List<(int, int, int, int)>();
            // "ab", "b\ncd\n\na" and "b". 三处命中，中间一处跨行。
            Static("SplitHits", visible, new List<int> { 0, 1, 8 }, new List<int> { 2, 7, 1 }, segments);
            CollectionAssert.AreEqual(new[]
            {
                (0, 0, 0, 2), (0, 0, 1, 2), (1, 3, 3, 5), (3, 7, 7, 8), (3, 7, 8, 9),
            }, segments);

            Static("SplitHits", null, new List<int>(), new List<int>(), segments);
            Assert.IsEmpty(segments);
        }

        private List<DebugxLogEntry> Collect()
        {
            var entries = new List<DebugxLogEntry>();
            _collector = new DebugxLogCollector();
            _collector.EntryProduced += entries.Add;
            _collector.Start();
            return entries;
        }

        private DebugxLogEntry Only(List<DebugxLogEntry> entries, string token)
        {
            _collector.Pump();
            return entries.Find(e => e.RichText.Contains(token));
        }

        [Test]
        public void Frame_IsRecordedOnlyForLogsOfTheEditorsMainThread()
        {
            List<DebugxLogEntry> entries = Collect();
            string main = "frame-main " + Guid.NewGuid(), thread = "frame-thread " + Guid.NewGuid(),
                device = "frame-device " + Guid.NewGuid(), external = "frame-external " + Guid.NewGuid();
            int frame = Time.frameCount;
            Debug.Log(main);
            var worker = new Thread(() => Debug.Log(thread));
            worker.Start();
            worker.Join();
            Debug.Log("<i>AndroidPlayer \"Phone\"</i> " + device);
            _collector.InjectExternal(LogType.Log, external, "");

            Assert.AreEqual(frame, Only(entries, main).FrameCount);
            Assert.AreEqual(-1, Only(entries, thread).FrameCount);
            Assert.AreEqual(-1, Only(entries, device).FrameCount);
            Assert.AreEqual(-1, Only(entries, external).FrameCount);
        }

        private class LogsWhileConstructed : MonoBehaviour
        {
            public static string Message;
            private int _logged = Log();

            private static int Log()
            {
                if (Message != null) Debug.Log(Message);
                return 0;
            }
        }

        // Time.frameCount can't be read there. 那里不能读取 Time.frameCount。
        [Test]
        public void Frame_LogFromAFieldInitializer_IsKept_WithoutAFrame()
        {
            List<DebugxLogEntry> entries = Collect();
            LogsWhileConstructed.Message = "frame-constructed " + Guid.NewGuid();
            GameObject go = null;
            try
            {
                go = new GameObject("LogsWhileConstructed", typeof(LogsWhileConstructed));
                Assert.AreEqual(-1, Only(entries, LogsWhileConstructed.Message)?.FrameCount);
            }
            finally
            {
                LogsWhileConstructed.Message = null;
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Frame_IsKept_WhenARulePutsALogUnderAMember()
        {
            DebugxMemberInfo member = Array.Find(DebugxProjectSettings.Instance.members, m => m != null);
            List<DebugxLogEntry> entries = Collect();
            string token = "frame-rule " + Guid.NewGuid();
            _collector.SetMemberRules(new[] { new LogMemberRule(LogMemberRuleType.TextStart, token, member.key) });
            int frame = Time.frameCount;
            Debug.Log(token);

            DebugxLogEntry entry = Only(entries, token);
            Assert.AreEqual(member.key, entry.MemberKey);
            Assert.AreEqual(frame, entry.FrameCount);
        }

        [Test]
        public void Frame_SurvivesTheJson_AndOlderSavesReadAsUnknown([Values(-1, 0, 123456)] int frame)
        {
            object saved = Static("ToPersisted", new DebugxLogEntry(LogType.Log, "m", "m", "", 1, null, null, null,
                NetTag.None, true, LogEntryCategory.Member, DateTime.Now, 1, 0, frame));
            string json = JsonUtility.ToJson(saved);
            var loaded = (DebugxLogEntry)Static("FromPersisted", JsonUtility.FromJson(json, saved.GetType()));
            Assert.AreEqual(frame, loaded.FrameCount);

            string old = System.Text.RegularExpressions.Regex.Replace(json, ",\"frame\":-?\\d+", "");
            Assert.AreNotEqual(json, old);
            loaded = (DebugxLogEntry)Static("FromPersisted", JsonUtility.FromJson(old, saved.GetType()));
            Assert.AreEqual(-1, loaded.FrameCount);
            Assert.AreEqual("-", Static("FrameText", loaded));
        }

        private void Open()
        {
            LogAssert.ignoreFailingMessages = true; // batch mode without a graphics device logs errors for shown windows. 没有图形设备的批处理模式下显示窗口会报错。
            Close(_window);
            _window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            _window.Show();
            if (Field<ListView>("_listView") == null) _window.CreateGUI();
        }

        private T Field<T>(string name)
        {
            FieldInfo f = typeof(DebugxConsoleWindow).GetField(name, Private);
            Assert.IsNotNull(f, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            return (T)f.GetValue(_window);
        }

        private void Call(string name, params object[] args)
        {
            MethodInfo m = typeof(DebugxConsoleWindow).GetMethod(name, Private);
            Assert.IsNotNull(m, $"DebugxConsoleWindow.{name} not found; update this test after renaming it.");
            m.Invoke(_window, args);
        }

        [Test]
        public void RowLines_DefaultToOne_ChangeTheRowHeight_KeepTheSelection_AndSurviveReopening()
        {
            Open();
            ListView list = Field<ListView>("_listView");
            Assert.AreEqual(DebugxConsoleStyle.ListItemHeight, list.fixedItemHeight);
            Assert.IsFalse(Field<bool>("_showFrame"));

            DebugxLogStore store = Field<DebugxLogStore>("_store");
            store.Stop();
            store.Pump();
            store.Clear();
            for (int i = 1; i <= 3; i++)
                store.Buffer.Add(new DebugxLogEntry(LogType.Log, "a\nb " + i, "a\nb " + i, "", 1, null, null, null,
                    NetTag.None, true, LogEntryCategory.Member, DateTime.Now, i));
            Call("ForceRefresh");
            list.SetSelection(1);

            Call("SetRowLines", 3);
            Assert.AreEqual(DebugxConsoleStyle.ListItemHeight + 2 * DebugxConsoleStyle.ListExtraLineHeight, list.fixedItemHeight);
            Assert.AreEqual(1, list.selectedIndex);

            Call("SetRowLines", 9);
            Assert.AreEqual(DebugxConsoleStyle.ListMaxLines, Field<int>("_rowLines"));

            Open();
            Assert.AreEqual(DebugxConsoleStyle.ListMaxLines, Field<int>("_rowLines"));
            Assert.AreEqual(DebugxConsoleStyle.ListItemHeight
                + (DebugxConsoleStyle.ListMaxLines - 1) * DebugxConsoleStyle.ListExtraLineHeight,
                Field<ListView>("_listView").fixedItemHeight);
        }
    }
}

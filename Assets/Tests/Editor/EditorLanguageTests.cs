using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Tests
{
    // P4-2: the editor interfaces' one language setting, the text table and the member colours.
    // P4-2：编辑器界面统一的语言设置、文字表与成员颜色。
    public class EditorLanguageTests : ConsoleWindowTestBase
    {
        private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        private static Type EditorType(string name)
        {
            Type type = typeof(DebugxConsoleWindow).Assembly.GetType("DebugxLog.Editor." + name);
            Assert.IsNotNull(type, $"{name} not found; update this test after renaming it.");
            return type;
        }

        private static int Setting
        {
            get => (int)EditorType("DebugxEditorLanguage").GetProperty("Setting", Static).GetValue(null);
            set
            {
                PropertyInfo p = EditorType("DebugxEditorLanguage").GetProperty("Setting", Static);
                p.SetValue(null, Enum.ToObject(p.PropertyType, value));
            }
        }

        private static bool IsChinese => (bool)EditorType("DebugxEditorLanguage").GetProperty("IsChinese", Static).GetValue(null);

        private const int FollowSystem = 0, Chinese = 1, English = 2;

        [Test]
        public void EveryText_HasBothLanguages_WithTheSamePlaceholders()
        {
            FieldInfo[] fields = EditorType("EditorText").GetFields(Static);
            Assert.Greater(fields.Length, 100);
            foreach (FieldInfo field in fields)
            {
                object text = field.GetValue(null);
                string cn = (string)text.GetType().GetField("Cn").GetValue(text);
                string en = (string)text.GetType().GetField("En").GetValue(text);
                Assert.IsFalse(string.IsNullOrWhiteSpace(cn), field.Name + " has no Chinese");
                Assert.IsFalse(string.IsNullOrWhiteSpace(en), field.Name + " has no English");
                CollectionAssert.AreEquivalent(Placeholders(cn), Placeholders(en), field.Name);
            }
        }

        private static string[] Placeholders(string s) => Regex.Matches(s, @"\{\d\}").Cast<Match>().Select(m => m.Value).ToArray();

        // The old Console saved LangChinese for everyone, chosen or not. 旧版 Console 不管选没选过都会存 LangChinese。
        [TestCase(true, Chinese)]
        [TestCase(false, FollowSystem)]
        [TestCase(null, FollowSystem)]
        public void OldChoice_IsMovedOnce(bool? old, int expected)
        {
            EditorPrefs.DeleteKey(LanguagePrefix + "Language");
            if (old.HasValue) EditorPrefs.SetBool(LanguagePrefix + "Console.LangChinese", old.Value);

            Assert.AreEqual(expected, Setting);
            Assert.AreEqual(old.HasValue, EditorPrefs.HasKey(LanguagePrefix + "Console.LangChinese"), "the old key stays");

            EditorPrefs.SetBool(LanguagePrefix + "Console.LangChinese", !(old ?? false)); // an older version writes it again. 旧版本又写了它。
            Assert.AreEqual(expected, Setting, "moved only once");
        }

        [Test]
        public void FollowSystem_IsTheOldSettingsPagesRule()
        {
            Setting = FollowSystem;
            Assert.AreEqual(DebugxStaticData.IsChineseSimplified, IsChinese);
            Setting = Chinese;
            Assert.IsTrue(IsChinese);
            Setting = English;
            Assert.IsFalse(IsChinese);
        }

        [Test]
        public void Changing_RedrawsTheOpenWindow_AndClosedWindowsStopListening()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // batch mode logs errors for shown windows. 批处理模式下显示窗口会报错。
            var window = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
            try
            {
                window.Show();
                FieldInfo clear = typeof(DebugxConsoleWindow).GetField("_clearButton", BindingFlags.NonPublic | BindingFlags.Instance);
                if (clear.GetValue(window) == null) window.CreateGUI();
                var button = (UnityEditor.UIElements.ToolbarButton)clear.GetValue(window);
                Assert.AreEqual("Clear", button.text);
                Setting = Chinese;
                Assert.AreEqual("清空", button.text);
            }
            finally
            {
                Close(window);
            }

            var changed = (Delegate)EditorType("DebugxEditorLanguage").GetField("Changed", Static).GetValue(null);
            Assert.IsFalse(changed != null && changed.GetInvocationList().Any(d => ReferenceEquals(d.Target, window)));
        }

        // ---------- Member colours 成员颜色 ----------

        private static float Contrast(Color a, Color b)
        {
            float Luminance(Color c) => 0.2126f * c.linear.r + 0.7152f * c.linear.g + 0.0722f * c.linear.b;
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MemberColours_ReadOnEveryHue(bool dark)
        {
            Color window = dark ? (Color)new Color32(0x38, 0x38, 0x38, 0xFF) : new Color32(0xC8, 0xC8, 0xC8, 0xFF);
            var colors = (from h in Enumerable.Range(0, 360)
                from sv in new[] { (0.15f, 0.95f), (0.75f, 0.17f), (1f, 1f), (0.5f, 0.5f) }
                select Color.HSVToRGB(h / 360f, sv.Item1, sv.Item2))
                .Concat(new[] { Color.white, Color.black, Color.gray });

            foreach (Color member in colors)
            {
                ConsoleColorUtil.MemberTag(member, dark, out Color background, out Color text);
                Assert.GreaterOrEqual(Contrast(background, text), 5f, $"tag of {member}");
                Color body = ConsoleColorUtil.MemberText(member, dark);
                Assert.GreaterOrEqual(Contrast(body, window), 4.5f, $"text of {member}");
                if (Contrast(member, window) >= 4.6f) Assert.AreEqual(member, body, "a readable colour is kept");
            }
        }

        [Test]
        public void GrayMembers_StayGray()
        {
            foreach (bool dark in new[] { true, false })
            {
                ConsoleColorUtil.MemberTag(Color.white, dark, out Color background, out _);
                foreach (Color c in new[] { background, ConsoleColorUtil.MemberSwatch(Color.white, dark), ConsoleColorUtil.MemberText(Color.gray, dark) })
                    Assert.IsTrue(c.r == c.g && c.g == c.b, c.ToString());
            }
        }
    }
}

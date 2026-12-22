using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using DebugxLog.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DebugxLog.Tests
{
    // The name helpers are private and the public entry writes Assets/DebugxSettings/DebugxLogger.cs, so they are called
    // by reflection. If a helper is renamed, these tests fail with "not found" rather than a compile error.
    // 方法名工具是 private，公开入口会写 Assets/DebugxSettings/DebugxLogger.cs，故经反射调用。若工具方法改名，
    // 这些测试会报“找不到”而不是编译错误。
    public class LoggerCodeGeneratorTests
    {
        private static object Call(string method, params object[] args)
        {
            MethodInfo m = typeof(DebugxLoggerCodeGenerator).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(m, $"DebugxLoggerCodeGenerator.{method} not found; update this test after renaming it.");
            return m.Invoke(null, args);
        }

        private static string Sanitize(string signature) => (string)Call("SanitizeMethodName", signature);

        private static string Unique(string signature, HashSet<string> used) =>
            (string)Call("GetUniqueMethodSuffix", Sanitize(signature), signature, used);

        [Test]
        public void Sanitize_JoinsWordsAndDropsInvalidChars()
        {
            Assert.AreEqual("Blur", Sanitize("Blur"));
            Assert.AreEqual("netWorkSync", Sanitize("net-work.sync"));
            Assert.AreEqual("myMember", Sanitize("my member"));
            Assert.AreEqual("AiBot", Sanitize("Ai#Bot!"));
            Assert.AreEqual("中文成员", Sanitize("中文成员"));
        }

        [Test]
        public void Sanitize_LeadingDigitGetsUnderscore()
        {
            Assert.AreEqual("_3DAudio", Sanitize("3D Audio"));
        }

        [Test]
        public void Sanitize_NothingUsable_ReturnsNullWithWarning()
        {
            LogAssert.Expect(LogType.Warning, new Regex("invalid identifier"));
            Assert.IsNull(Sanitize("!!!"));
            Assert.IsNull(Sanitize(""));
        }

        [Test]
        public void Unique_SameNameGetsNumberedSuffix()
        {
            var used = new HashSet<string>();
            Assert.AreEqual("Foo", Unique("Foo", used));
            LogAssert.Expect(LogType.Warning, new Regex("Renamed to 'Foo_2'"));
            Assert.AreEqual("Foo_2", Unique("Foo", used));
            LogAssert.Expect(LogType.Warning, new Regex("Renamed to 'Foo_3'"));
            Assert.AreEqual("Foo_3", Unique("Foo", used));
            CollectionAssert.IsSupersetOf(used, new[] { "LogFoo", "LogWarningFoo_2", "LogErrorFoo_3" });
        }

        // "Foo" emits LogWarningFoo; "Warning Foo" -> suffix "WarningFoo" would emit LogWarningFoo too (CS0111).
        // "Foo" 生成 LogWarningFoo；"Warning Foo" 的后缀 "WarningFoo" 也会生成 LogWarningFoo（CS0111）。
        [Test]
        public void Unique_CrossFamilyCollisionIsAvoided_InEitherOrder()
        {
            var used = new HashSet<string>();
            Assert.AreEqual("Foo", Unique("Foo", used));
            LogAssert.Expect(LogType.Warning, new Regex("Renamed to 'WarningFoo_2'"));
            Assert.AreEqual("WarningFoo_2", Unique("Warning Foo", used));

            used = new HashSet<string>();
            Assert.AreEqual("WarningFoo", Unique("Warning Foo", used));
            LogAssert.Expect(LogType.Warning, new Regex("Renamed to 'Foo_2'"));
            Assert.AreEqual("Foo_2", Unique("Foo", used));
        }

        // The run on every editor load (GenerateOnEditorLoad) keeps the name warnings quiet; an explicit run still shows them.
        // 每次编辑器加载时的那次生成（GenerateOnEditorLoad）不输出名称警告；手动生成时照常输出。
        [Test]
        public void QuietWarnings_SilencesNameWarnings()
        {
            FieldInfo quiet = typeof(DebugxLoggerCodeGenerator).GetField("_quietWarnings", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(quiet, "DebugxLoggerCodeGenerator._quietWarnings not found; update this test after renaming it.");

            var warnings = new List<string>();
            Application.LogCallback collect = (m, s, t) => { if (t == LogType.Warning) warnings.Add(m); };
            Application.logMessageReceived += collect;
            quiet.SetValue(null, true);
            try
            {
                Assert.IsNull(Sanitize("!!!"));
                var used = new HashSet<string>();
                Assert.AreEqual("Foo", Unique("Foo", used));
                Assert.AreEqual("Foo_2", Unique("Foo", used));
            }
            finally
            {
                quiet.SetValue(null, false);
                Application.logMessageReceived -= collect;
            }

            CollectionAssert.IsEmpty(warnings);
        }

        // P2-5: a constant per member, named like its method suffix. A keyword needs "@"; "Keys" can't be a constant in Keys.
        // P2-5：每个成员一个常量，名字同方法后缀。关键字需要 "@"；"Keys" 不能作为 Keys 类里的常量名。
        [Test]
        public void GeneratedKeys_NormalKeywordKeysAndDuplicateSignatures()
        {
            var sb = new System.Text.StringBuilder();
            var used = new HashSet<string>();
            var keys = new List<(string, DebugxMemberInfoAsset)>();
            LogAssert.Expect(LogType.Warning, new Regex("Renamed to 'Blur_2'"));
            // A member already uses Keys_2, so the renamed "Keys" has to skip to Keys_3.
            // 已有成员用了 Keys_2，故改名后的 "Keys" 要跳到 Keys_3。
            string[] signatures = { "Blur", "class", "Keys", "Blur", "Keys_2" };
            for (int i = 0; i < signatures.Length; i++)
            {
                var member = new DebugxMemberInfoAsset(i + 1) { signature = signatures[i] };
                keys.Add(((string)Call("GenerateMemberMethods", sb, member, used), member));
            }

            sb.Length = 0;
            LogAssert.Expect(LogType.Warning, new Regex("Renamed to 'Keys_3'"));
            Call("GenerateKeys", sb, keys);
            string code = sb.ToString();

            StringAssert.Contains("public static class Keys", code);
            var constants = new List<string>();
            foreach (Match match in Regex.Matches(code, @"public const int (.+);")) constants.Add(match.Groups[1].Value);
            CollectionAssert.AreEqual(new[] { "@Blur = 1", "@class = 2", "@Keys_3 = 3", "@Blur_2 = 4", "@Keys_2 = 5" }, constants);
        }

        // Audit item 14: the generated methods default showNetTag to true, like Debugx.Log / LogWarning / LogError. P2-4: the same
        // goes for the overloads that take a context object.
        // 审查第 14 条：生成的方法 showNetTag 默认为 true，与 Debugx.Log / LogWarning / LogError 一致。P2-4：带 context 物体的重载也一样。
        [Test]
        public void GeneratedMethods_DefaultsMatchDebugx()
        {
            var sb = new System.Text.StringBuilder();
            var member = new DebugxMemberInfoAsset(5) { signature = "Probe" };
            Call("GenerateMemberMethods", sb, member, new HashSet<string>());
            string code = sb.ToString().Replace("\r\n", "\n");

            var plain = new[] { typeof(int), typeof(object), typeof(bool), typeof(bool) };
            var withContext = new[] { typeof(int), typeof(object), typeof(Object), typeof(bool), typeof(bool) };
            foreach (string name in new[] { "Log", "LogWarning", "LogError" })
            foreach (System.Type[] types in new[] { plain, withContext })
            {
                ParameterInfo p = typeof(Debugx).GetMethod(name, types).GetParameters()[types.Length - 1];
                Assert.AreEqual("showNetTag", p.Name);
                string declared = types == withContext ? "UnityEngine.Object context, " : "", passed = types == withContext ? "context, " : "";
                string expected = $"[Conditional(\"DEBUG_X\"), HideInCallstack]\n    public static void {name}Probe(object message, {declared}bool showTime = false, bool showNetTag = {p.DefaultValue.ToString().ToLowerInvariant()})\n" +
                                  $"    {{\n        Debugx.{name}(5, message, {passed}showTime, showNetTag);\n    }}\n";
                StringAssert.Contains(expected, code);
            }
        }
    }
}

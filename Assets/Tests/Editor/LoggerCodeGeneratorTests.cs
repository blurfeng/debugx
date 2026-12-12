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
    }
}

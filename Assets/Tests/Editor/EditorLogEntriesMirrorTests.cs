using System;
using System.Reflection;
using DebugxLog.Editor;
using NUnit.Framework;

namespace DebugxLog.Tests
{
    // The native mirror's row count: with the native Console's Collapse on, Unity counts collapsed groups, not rows, so
    // GetTotalCount reports "unknown" (-1) and the caller scans as usual. The class is internal, so it is reached by reflection.
    // 原生镜像的行数：原生 Console 开着 Collapse 时 Unity 数的是折叠后的组而不是行，故 GetTotalCount 报“未知”（-1），
    // 调用方照常扫描。该类是 internal，故经反射访问。
    public class EditorLogEntriesMirrorTests
    {
        private const int CollapseFlag = 1 << 0;

        [Test]
        public void NativeCollapseOn_TotalCountIsUnknown()
        {
            Type mirror = typeof(DebugxLoggerCodeGenerator).Assembly.GetType("DebugxLog.Console.Editor.EditorLogEntriesMirror");
            Assert.IsNotNull(mirror, "EditorLogEntriesMirror not found; update this test after renaming it.");
            MethodInfo getTotal = mirror.GetMethod("GetTotalCount", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(getTotal, "EditorLogEntriesMirror.GetTotalCount not found; update this test after renaming it.");
            PropertyInfo flags = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.LogEntries")
                ?.GetProperty("consoleFlags", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            Assume.That(flags, Is.Not.Null, "UnityEditor.LogEntries.consoleFlags is not available in this Unity version");

            int saved = (int)flags.GetValue(null);
            try
            {
                flags.SetValue(null, saved & ~CollapseFlag);
                Assert.GreaterOrEqual((int)getTotal.Invoke(null, null), 0, "Collapse off: the row count");

                flags.SetValue(null, saved | CollapseFlag);
                Assert.AreEqual(-1, (int)getTotal.Invoke(null, null), "Collapse on: unknown");
            }
            finally
            {
                flags.SetValue(null, saved); // the native flags are the user's. 原生标志属于用户。
            }
        }
    }
}

using DebugxLog.Console;
using NUnit.Framework;

namespace DebugxLog.Tests
{
    // Stack-trace formats the Console receives from Unity (Mono / IL2CPP / release builds).
    // Console 从 Unity 收到的各种堆栈格式（Mono / IL2CPP / 发布版）。
    public class StackTraceParserTests
    {
        [Test]
        public void FrameWithSource_ParsesSymbolPathAndLine()
        {
            var frames = StackTraceParser.Parse("Game.Player:Update () (at Assets/Scripts/Player.cs:42)");

            Assert.AreEqual(1, frames.Count);
            Assert.AreEqual("Game.Player:Update ()", frames[0].Symbol);
            Assert.AreEqual("Assets/Scripts/Player.cs", frames[0].FilePath);
            Assert.AreEqual(42, frames[0].Line);
            Assert.IsTrue(frames[0].HasSource);
            Assert.IsTrue(frames[0].IsInAssets);
        }

        [Test]
        public void FrameWithoutSource_HasNoFileAndNoLine()
        {
            var frames = StackTraceParser.Parse("UnityEngine.Debug:Log (object)");

            Assert.AreEqual("UnityEngine.Debug:Log (object)", frames[0].Symbol);
            Assert.IsNull(frames[0].FilePath);
            Assert.AreEqual(-1, frames[0].Line);
            Assert.IsFalse(frames[0].HasSource);
        }

        // IL2CPP prints no "(at ...)" at all; a Mono build without symbols prints "(at <mvid>:0)". Neither is navigable.
        // IL2CPP 完全不带 "(at ...)"；无符号的 Mono 发布版带 "(at <mvid>:0)"。两者都不可跳转。
        [Test]
        public void Il2CppAndNoSymbolFrames_AreNotNavigable()
        {
            string trace =
                "UnityEngine.Debug:Log(Object)\n" +
                "Game.Player:Update()\n" +
                "Game.Enemy:Tick () (at <8f3c2a1b9d4e4f6a8b7c6d5e4f3a2b1c>:0)\n";
            var frames = StackTraceParser.Parse(trace);

            Assert.AreEqual(3, frames.Count);
            Assert.AreEqual("Game.Player:Update()", frames[1].Symbol);
            Assert.AreEqual(0, frames[2].Line);
            Assert.IsFalse(frames[2].HasSource);
            Assert.IsFalse(StackTraceParser.TryGetNavigationTarget(frames, out _));
        }

        [Test]
        public void CrlfBlankLinesAndAbsoluteWindowsPath_AreHandled()
        {
            string trace = "A:B () (at C:/Work/Lib/Util.cs:7)\r\n\r\n   \r\nC:D () (at Assets/My Scripts/D.cs:3)\r\n";
            var frames = StackTraceParser.Parse(trace);

            Assert.AreEqual(2, frames.Count);
            Assert.AreEqual("C:/Work/Lib/Util.cs", frames[0].FilePath);
            Assert.AreEqual(7, frames[0].Line);
            Assert.IsFalse(frames[0].IsInAssets);
            Assert.AreEqual("Assets/My Scripts/D.cs", frames[1].FilePath);
        }

        [Test]
        public void NullOrEmpty_ReturnsEmptyList()
        {
            Assert.AreEqual(0, StackTraceParser.Parse(null).Count);
            Assert.AreEqual(0, StackTraceParser.Parse("").Count);
        }

        // Navigation skips the generated DebugxLogger forwarder and prefers an Assets/ frame over a package frame.
        // 跳转跳过生成的 DebugxLogger 转发帧，并优先 Assets/ 下的帧而非包内帧。
        [Test]
        public void NavigationTarget_SkipsDebugxLoggerAndPrefersAssets()
        {
            string trace =
                "DebugxLogger:LogNormal (object,bool,bool) (at Assets/DebugxSettings/DebugxLogger.cs:20)\n" +
                "Some.Package:Call () (at Packages/com.some.pkg/Call.cs:5)\n" +
                "Game.Player:Update () (at Assets/Scripts/Player.cs:42)";
            var frames = StackTraceParser.Parse(trace);

            Assert.IsTrue(frames[0].HideInCallstack);
            Assert.IsTrue(StackTraceParser.TryGetNavigationTarget(frames, out StackFrameInfo target));
            Assert.AreEqual("Assets/Scripts/Player.cs", target.FilePath);
            Assert.AreEqual(42, target.Line);
        }

        [Test]
        public void NavigationTarget_FallsBackToFirstSourceFrameOutsideAssets()
        {
            var frames = StackTraceParser.Parse(
                "A:B ()\nSome.Package:Call () (at Packages/com.some.pkg/Call.cs:5)\nX:Y () (at Library/Z.cs:9)");

            Assert.IsTrue(StackTraceParser.TryGetNavigationTarget(frames, out StackFrameInfo target));
            Assert.AreEqual("Packages/com.some.pkg/Call.cs", target.FilePath);
        }

        [Test]
        public void StripHiddenFrames_RemovesForwarderAndKeepsTextWhenNothingHidden()
        {
            string withForwarder =
                "DebugxLogger:LogNormal (object,bool,bool) (at Assets/DebugxSettings/DebugxLogger.cs:20)\n" +
                "Game.Player:Update () (at Assets/Scripts/Player.cs:42)";
            Assert.AreEqual("Game.Player:Update () (at Assets/Scripts/Player.cs:42)",
                StackTraceParser.StripHiddenFrames(withForwarder));

            string plain = "Game.Player:Update () (at Assets/Scripts/Player.cs:42)\r\n";
            Assert.AreSame(plain, StackTraceParser.StripHiddenFrames(plain));
        }
    }
}
